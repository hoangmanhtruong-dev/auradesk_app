//! Tìm thành phố offline từ `library/geo/cities.json` (GeoNames cities15000, CC BY 4.0, đã rút gọn).
//! Không gọi mạng: người dùng gõ tên thành phố, kết quả lấy từ dữ liệu đóng gói sẵn.

use serde::{Deserialize, Serialize};
use std::path::Path;
use std::sync::OnceLock;
use tauri::AppHandle;

use crate::commands::catalog::resolve_library_dir;

const MAX_RESULTS: usize = 12;

#[derive(Debug, Deserialize)]
struct CitiesFile {
    countries: std::collections::HashMap<String, String>,
    /// [name, country, lat, lon, population, alt_names]
    cities: Vec<(String, String, f64, f64, u64, Vec<String>)>,
}

struct CityEntry {
    /// Tên hiển thị: tên tiếng Việt có dấu nếu có, nếu không là tên GeoNames.
    display: String,
    country: String,
    latitude: f64,
    longitude: f64,
    population: u64,
    /// Các khóa so khớp đã chuẩn hóa (bỏ dấu, chữ thường) và bản bỏ khoảng trắng.
    keys: Vec<String>,
}

struct CityIndex {
    countries: std::collections::HashMap<String, String>,
    entries: Vec<CityEntry>,
}

#[derive(Debug, Clone, Serialize)]
pub struct CitySuggestion {
    pub name: String,
    pub country_code: String,
    pub country: String,
    pub latitude: f64,
    pub longitude: f64,
    pub population: u64,
}

static INDEX: OnceLock<Result<CityIndex, String>> = OnceLock::new();

/// Bỏ dấu tiếng Việt và ký tự kết hợp, chuyển chữ thường. Đủ cho tên địa danh Latin.
pub fn normalize(value: &str) -> String {
    value
        .chars()
        .flat_map(fold_char)
        .collect::<String>()
        .to_lowercase()
        .split_whitespace()
        .collect::<Vec<_>>()
        .join(" ")
}

fn fold_char(ch: char) -> Vec<char> {
    const GROUPS: [(&str, char); 14] = [
        ("àáảãạăằắẳẵặâầấẩẫậäåā", 'a'),
        ("ÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÄÅĀ", 'A'),
        ("èéẻẽẹêềếểễệëē", 'e'),
        ("ÈÉẺẼẸÊỀẾỂỄỆËĒ", 'E'),
        ("ìíỉĩịïī", 'i'),
        ("ÌÍỈĨỊÏĪ", 'I'),
        ("òóỏõọôồốổỗộơờớởỡợöøō", 'o'),
        ("ÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÖØŌ", 'O'),
        ("ùúủũụưừứửữựüū", 'u'),
        ("ÙÚỦŨỤƯỪỨỬỮỰÜŪ", 'U'),
        ("ỳýỷỹỵÿ", 'y'),
        ("ỲÝỶỸỴ", 'Y'),
        ("đ", 'd'),
        ("Đ", 'D'),
    ];
    if ch.is_ascii() {
        return vec![if ch == '-' || ch == '\'' || ch == '.' { ' ' } else { ch }];
    }
    for (set, base) in GROUPS {
        if set.contains(ch) {
            return vec![base];
        }
    }
    match ch {
        'ç' | 'Ç' => vec!['c'],
        'ñ' | 'Ñ' => vec!['n'],
        'š' | 'Š' => vec!['s'],
        'ž' | 'Ž' => vec!['z'],
        'č' | 'Č' => vec!['c'],
        'ł' | 'Ł' => vec!['l'],
        // Dấu kết hợp (NFD) → bỏ
        '\u{0300}'..='\u{036f}' => vec![],
        _ => vec![ch],
    }
}

fn build_index(path: &Path) -> Result<CityIndex, String> {
    let bytes = std::fs::read(path).map_err(|e| format!("Không đọc được dữ liệu thành phố: {e}"))?;
    let file: CitiesFile =
        serde_json::from_slice(&bytes).map_err(|e| format!("Dữ liệu thành phố hỏng: {e}"))?;
    let entries = file
        .cities
        .into_iter()
        .map(|(name, country, latitude, longitude, population, alts)| {
            let display = alts.first().filter(|_| country == "VN").cloned().unwrap_or_else(|| name.clone());
            let mut keys: Vec<String> = Vec::new();
            for n in std::iter::once(&name).chain(alts.iter()) {
                let norm = normalize(n);
                let compact: String = norm.chars().filter(|c| !c.is_whitespace()).collect();
                for k in [norm, compact] {
                    if !k.is_empty() && !keys.contains(&k) {
                        keys.push(k);
                    }
                }
            }
            CityEntry { display, country, latitude, longitude, population, keys }
        })
        .collect();
    Ok(CityIndex { countries: file.countries, entries })
}

/// 0 = khớp chính xác, 1 = khớp đầu chuỗi, 2 = khớp đầu một từ, 3 = chứa; `None` = không khớp.
fn match_rank(entry: &CityEntry, query: &str, query_compact: &str) -> Option<u8> {
    let mut best: Option<u8> = None;
    for key in &entry.keys {
        let rank = if key == query || key == query_compact {
            0
        } else if key.starts_with(query) || key.starts_with(query_compact) {
            1
        } else if key.split(' ').any(|w| w.starts_with(query)) {
            2
        } else if query.len() >= 3 && key.contains(query) {
            3
        } else {
            continue;
        };
        best = Some(best.map_or(rank, |b| b.min(rank)));
    }
    best
}

fn search(index: &CityIndex, query: &str) -> Vec<CitySuggestion> {
    let query = normalize(query);
    if query.chars().count() < 2 {
        return Vec::new();
    }
    let compact: String = query.chars().filter(|c| !c.is_whitespace()).collect();
    let mut hits: Vec<(u8, &CityEntry)> = index
        .entries
        .iter()
        .filter_map(|e| match_rank(e, &query, &compact).map(|r| (r, e)))
        .collect();
    // Cùng hạng khớp: thành phố Việt Nam trước, rồi đến dân số lớn hơn.
    hits.sort_by(|(ra, a), (rb, b)| {
        ra.cmp(rb)
            .then_with(|| (b.country == "VN").cmp(&(a.country == "VN")))
            .then_with(|| b.population.cmp(&a.population))
    });
    hits.into_iter()
        .take(MAX_RESULTS)
        .map(|(_, e)| CitySuggestion {
            name: e.display.clone(),
            country_code: e.country.clone(),
            country: index.countries.get(&e.country).cloned().unwrap_or_else(|| e.country.clone()),
            latitude: e.latitude,
            longitude: e.longitude,
            population: e.population,
        })
        .collect()
}

#[derive(Debug, Clone, Serialize)]
pub struct PlaceSuggestion {
    pub name: String,
    pub display_name: String,
    pub country_code: String,
    pub country: String,
    pub admin_area: Option<String>,
    pub place_type: String,
    pub latitude: f64,
    pub longitude: f64,
    pub source: String,
}

#[derive(Debug, Deserialize)]
struct PhotonResponse {
    features: Vec<PhotonFeature>,
}

#[derive(Debug, Deserialize)]
struct PhotonFeature {
    geometry: PhotonGeometry,
    properties: PhotonProperties,
}

#[derive(Debug, Deserialize)]
struct PhotonGeometry {
    coordinates: [f64; 2], // [lon, lat]
}

#[derive(Debug, Deserialize)]
struct PhotonProperties {
    name: Option<String>,
    country: Option<String>,
    countrycode: Option<String>,
    state: Option<String>,
    county: Option<String>,
    city: Option<String>,
    district: Option<String>,
    locality: Option<String>,
    osm_value: Option<String>,
}

#[derive(Debug, Deserialize)]
struct NominatimPlace {
    lat: String,
    lon: String,
    name: Option<String>,
    display_name: String,
    #[serde(rename = "type")]
    osm_type: Option<String>,
    address: Option<NominatimAddress>,
}

#[derive(Debug, Deserialize)]
struct NominatimAddress {
    quarter: Option<String>,
    suburb: Option<String>,
    neighbourhood: Option<String>,
    village: Option<String>,
    town: Option<String>,
    city_district: Option<String>,
    county: Option<String>,
    city: Option<String>,
    state: Option<String>,
    province: Option<String>,
    country: Option<String>,
    country_code: Option<String>,
}

fn push_unique_part(parts: &mut Vec<String>, candidate: Option<&str>) {
    let Some(val) = candidate.map(str::trim).filter(|s| !s.is_empty()) else {
        return;
    };
    let norm_val = normalize(val);
    if !parts.iter().any(|p| normalize(p) == norm_val) {
        parts.push(val.to_string());
    }
}

fn classify_place_type(raw: Option<&str>) -> String {
    match raw.unwrap_or("") {
        "suburb" | "quarter" | "neighbourhood" | "ward" => "ward".to_string(),
        "village" | "hamlet" | "commune" => "commune".to_string(),
        "town" | "district" | "city_district" | "county" => "district".to_string(),
        "city" | "municipality" | "administrative" => "city".to_string(),
        _ => "locality".to_string(),
    }
}

fn format_nominatim_suggestion(item: NominatimPlace) -> Option<PlaceSuggestion> {
    let latitude = item.lat.parse::<f64>().ok()?;
    let longitude = item.lon.parse::<f64>().ok()?;
    let addr = item.address.as_ref();
    let cc = addr
        .and_then(|a| a.country_code.as_deref())
        .unwrap_or("")
        .to_uppercase();
    let country = addr
        .and_then(|a| a.country.clone())
        .unwrap_or_else(|| cc.clone());

    let primary = addr
        .and_then(|a| {
            a.quarter
                .as_ref()
                .or(a.suburb.as_ref())
                .or(a.neighbourhood.as_ref())
                .or(a.village.as_ref())
                .or(a.town.as_ref())
                .or(a.city_district.as_ref())
                .or(a.city.as_ref())
                .or(a.state.as_ref())
        })
        .cloned()
        .or(item.name.clone())
        .unwrap_or_else(|| {
            item.display_name
                .split(',')
                .next()
                .unwrap_or("Unknown")
                .trim()
                .to_string()
        });

    let mut parts = vec![primary.clone()];
    if let Some(a) = addr {
        push_unique_part(&mut parts, a.city_district.as_deref().or(a.county.as_deref()));
        push_unique_part(&mut parts, a.city.as_deref().or(a.town.as_deref()));
        push_unique_part(&mut parts, a.state.as_deref().or(a.province.as_deref()));
        if cc != "VN" {
            push_unique_part(&mut parts, a.country.as_deref());
        }
    }

    let admin_area = parts.get(1..).map(|s| s.join(", ")).filter(|s| !s.is_empty());
    let display_name = parts.join(", ");

    Some(PlaceSuggestion {
        name: primary,
        display_name,
        country_code: cc,
        country,
        admin_area,
        place_type: classify_place_type(item.osm_type.as_deref()),
        latitude,
        longitude,
        source: "online".to_string(),
    })
}

async fn search_photon(client: &reqwest::Client, query: &str, lang: &str) -> Result<Vec<PlaceSuggestion>, String> {
    let photon_lang = if lang.starts_with("vi") { "default" } else { "en" };
    let url = format!(
        "https://photon.komoot.io/api/?q={}&limit=10&lang={}",
        urlencoding::encode(query),
        photon_lang
    );
    let resp = client.get(&url).send().await.map_err(|e| e.to_string())?;
    if !resp.status().is_success() {
        return Err(format!("Photon status {}", resp.status()));
    }
    let body: PhotonResponse = resp.json().await.map_err(|e| e.to_string())?;
    let mut out = Vec::new();
    for feat in body.features {
        let [lon, lat] = feat.geometry.coordinates;
        let p = feat.properties;
        let cc = p.countrycode.unwrap_or_default().to_uppercase();
        let country = p.country.unwrap_or_else(|| cc.clone());
        let primary = p
            .name
            .or(p.locality.clone())
            .or(p.district.clone())
            .or(p.city.clone())
            .unwrap_or_default();
        if primary.is_empty() {
            continue;
        }
        let mut parts = vec![primary.clone()];
        push_unique_part(&mut parts, p.locality.as_deref());
        push_unique_part(&mut parts, p.district.as_deref());
        push_unique_part(&mut parts, p.city.as_deref().or(p.county.as_deref()));
        push_unique_part(&mut parts, p.state.as_deref());
        if cc != "VN" {
            push_unique_part(&mut parts, Some(country.as_str()));
        }
        let admin_area = parts.get(1..).map(|s| s.join(", ")).filter(|s| !s.is_empty());
        out.push(PlaceSuggestion {
            name: primary,
            display_name: parts.join(", "),
            country_code: cc,
            country,
            admin_area,
            place_type: classify_place_type(p.osm_value.as_deref()),
            latitude: lat,
            longitude: lon,
            source: "online".to_string(),
        });
    }
    Ok(out)
}

async fn search_nominatim(client: &reqwest::Client, query: &str) -> Result<Vec<PlaceSuggestion>, String> {
    let url = format!(
        "https://nominatim.openstreetmap.org/search?format=jsonv2&addressdetails=1&limit=8&accept-language=vi,en&q={}",
        urlencoding::encode(query)
    );
    let resp = client.get(&url).send().await.map_err(|e| e.to_string())?;
    if !resp.status().is_success() {
        return Err(format!("Nominatim status {}", resp.status()));
    }
    let items: Vec<NominatimPlace> = resp.json().await.map_err(|e| e.to_string())?;
    Ok(items.into_iter().filter_map(format_nominatim_suggestion).collect())
}

/// Tìm địa điểm chi tiết tới Phường/Xã (VN) và địa phương nhỏ (quốc tế) qua Photon/Nominatim,
/// tự động fallback về dữ liệu thành phố offline khi không có mạng.
#[tauri::command]
pub async fn weather_search_places(
    app: AppHandle,
    query: String,
    lang: Option<String>,
) -> Result<Vec<PlaceSuggestion>, String> {
    let trimmed = query.trim();
    if trimmed.chars().count() < 2 || trimmed.len() > 100 {
        return Ok(Vec::new());
    }

    let client = reqwest::Client::builder()
        .timeout(std::time::Duration::from_secs(4))
        .user_agent(crate::commands::weather_met::user_agent())
        .build()
        .map_err(|e| e.to_string())?;

    let lang_str = lang.unwrap_or_else(|| "vi".to_string());
    if let Ok(results) = search_photon(&client, trimmed, &lang_str).await {
        if !results.is_empty() {
            return Ok(results);
        }
    }
    if let Ok(results) = search_nominatim(&client, trimmed).await {
        if !results.is_empty() {
            return Ok(results);
        }
    }

    // Fallback offline từ GeoNames cities.json
    let offline = weather_search_cities(app, trimmed.to_string()).await?;
    Ok(offline
        .into_iter()
        .map(|c| PlaceSuggestion {
            display_name: if c.country_code == "VN" {
                c.name.clone()
            } else {
                format!("{}, {}", c.name, c.country)
            },
            name: c.name,
            country_code: c.country_code,
            admin_area: Some(c.country.clone()),
            country: c.country,
            place_type: "city".to_string(),
            latitude: c.latitude,
            longitude: c.longitude,
            source: "offline".to_string(),
        })
        .collect())
}

fn try_windows_geolocation() -> Option<(f64, f64)> {
    use windows::Devices::Geolocation::{GeolocationAccessStatus, Geolocator};
    let status = Geolocator::RequestAccessAsync().ok()?.get().ok()?;
    if status != GeolocationAccessStatus::Allowed {
        return None;
    }
    let locator = Geolocator::new().ok()?;
    let pos = locator.GetGeopositionAsync().ok()?.get().ok()?;
    let coord = pos.Coordinate().ok()?;
    let point = coord.Point().ok()?;
    let basic = point.Position().ok()?;
    Some((basic.Latitude, basic.Longitude))
}

#[derive(Debug, Deserialize)]
struct GeoJsResponse {
    latitude: String,
    longitude: String,
    city: Option<String>,
    country: Option<String>,
    country_code: Option<String>,
}

/// Định vị vị trí hiện tại (ưu tiên Windows Geolocation GPS/Wi-Fi, fallback IP)
/// rồi reverse-geocode để lấy chính xác tới Phường/Xã hoặc địa phương.
#[tauri::command]
pub async fn weather_detect_current_location() -> Result<PlaceSuggestion, String> {
    let win_coords = tokio::time::timeout(
        std::time::Duration::from_secs(5),
        tokio::task::spawn_blocking(try_windows_geolocation),
    )
    .await
    .ok()
    .and_then(Result::ok)
    .flatten();

    let client = reqwest::Client::builder()
        .timeout(std::time::Duration::from_secs(5))
        .user_agent(crate::commands::weather_met::user_agent())
        .build()
        .map_err(|e| e.to_string())?;

    let (lat, lon, ip_fallback) = if let Some((la, lo)) = win_coords {
        (la, lo, None)
    } else {
        let resp = client
            .get("https://get.geojs.io/v1/ip/geo.json")
            .send()
            .await
            .map_err(|e| format!("Không xác định được vị trí: {e}"))?;
        let geo: GeoJsResponse = resp.json().await.map_err(|e| e.to_string())?;
        let la = geo.latitude.parse::<f64>().map_err(|e| e.to_string())?;
        let lo = geo.longitude.parse::<f64>().map_err(|e| e.to_string())?;
        (la, lo, Some(geo))
    };

    // Reverse geocode qua Nominatim zoom=16 (cấp Phường/Xã/Suburb)
    let rev_url = format!(
        "https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat={lat:.6}&lon={lon:.6}&zoom=16&addressdetails=1&accept-language=vi,en"
    );
    if let Ok(resp) = client.get(&rev_url).send().await {
        if resp.status().is_success() {
            if let Ok(place) = resp.json::<NominatimPlace>().await {
                if let Some(suggestion) = format_nominatim_suggestion(place) {
                    return Ok(suggestion);
                }
            }
        }
    }

    if let Some(geo) = ip_fallback {
        let city = geo.city.unwrap_or_else(|| "Hà Nội".to_string());
        let cc = geo.country_code.unwrap_or_else(|| "VN".to_string());
        let country = geo.country.unwrap_or_else(|| cc.clone());
        return Ok(PlaceSuggestion {
            name: city.clone(),
            display_name: if cc == "VN" { city } else { format!("{city}, {country}") },
            country_code: cc,
            country,
            admin_area: None,
            place_type: "city".to_string(),
            latitude: lat,
            longitude: lon,
            source: "online".to_string(),
        });
    }

    Err("Không phân giải được tên địa phương từ tọa độ hiện tại".to_string())
}

#[tauri::command]
pub async fn weather_search_cities(app: AppHandle, query: String) -> Result<Vec<CitySuggestion>, String> {
    if query.len() > 80 {
        return Ok(Vec::new());
    }
    let path = resolve_library_dir(&app).join("geo").join("cities.json");
    tokio::task::spawn_blocking(move || {
        let index = INDEX.get_or_init(|| build_index(&path));
        index.as_ref().map(|i| search(i, &query)).map_err(Clone::clone)
    })
    .await
    .map_err(|e| e.to_string())?
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::path::PathBuf;

    fn real_index() -> CityIndex {
        let path = PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .parent()
            .unwrap()
            .join("public/library/geo/cities.json");
        build_index(&path).expect("bundled cities.json must load")
    }

    #[test]
    fn normalizes_vietnamese() {
        assert_eq!(normalize("Hà Nội"), "ha noi");
        assert_eq!(normalize("  Đà   Nẵng "), "da nang");
        assert_eq!(normalize("Thành phố Hồ Chí Minh"), "thanh pho ho chi minh");
    }

    #[test]
    fn finds_vietnamese_cities_with_or_without_diacritics() {
        let index = real_index();
        for (query, expected) in [
            ("hà nội", "Hà Nội"),
            ("ha noi", "Hà Nội"),
            ("hanoi", "Hà Nội"),
            ("da nang", "Đà Nẵng"),
            ("can tho", "Cần Thơ"),
        ] {
            let results = search(&index, query);
            assert_eq!(results.first().map(|c| c.name.as_str()), Some(expected), "query {query}");
            assert_eq!(results[0].country, "Việt Nam");
        }
    }

    #[test]
    fn finds_world_cities_and_limits_results() {
        let index = real_index();
        let tokyo = search(&index, "tokyo");
        assert_eq!(tokyo.first().map(|c| c.country_code.as_str()), Some("JP"));
        assert!(search(&index, "san").len() <= MAX_RESULTS);
        assert!(search(&index, "x").is_empty());
    }
}
