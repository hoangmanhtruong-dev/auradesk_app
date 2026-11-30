//! Nguồn thời tiết MET Norway (api.met.no) — miễn phí, cho phép dùng thương mại, dữ liệu CC BY 4.0.
//! Điều khoản: https://docs.api.met.no/doc/TermsOfService — bắt buộc User-Agent định danh + liên hệ,
//! tôn trọng `Expires` / `If-Modified-Since`, tọa độ tối đa 4 chữ số thập phân.

use serde::{Deserialize, Serialize};
use std::time::SystemTime;

const LOCATIONFORECAST_URL: &str = "https://api.met.no/weatherapi/locationforecast/2.0/complete";

/// Trang công khai định danh ứng dụng (MET yêu cầu thông tin liên hệ trong User-Agent).
pub const CONTACT_URL: &str = "https://apps.microsoft.com/detail/9PCPZ64KV1ZZ";

pub fn user_agent() -> String {
    format!("AuraDesk/{} (+{})", env!("CARGO_PKG_VERSION"), CONTACT_URL)
}

pub fn forecast_url(latitude: f64, longitude: f64) -> String {
    // MET từ chối/không cache tốt tọa độ quá 4 chữ số thập phân.
    format!("{LOCATIONFORECAST_URL}?lat={latitude:.4}&lon={longitude:.4}")
}

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize, Default)]
pub struct WeatherDetails {
    pub feels_like_c: f32,
    pub humidity: f32,
    pub wind_speed_ms: f32,
    pub wind_direction_deg: f32,
    pub pressure_hpa: f32,
    pub cloud_percent: f32,
    pub uv_index: f32,
    pub dew_point_c: f32,
    pub precipitation_mm: f32,
}

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct DailyPoint {
    pub date: String,
    pub temp_min: f32,
    pub temp_max: f32,
    pub symbol_code: String,
    pub rainy: bool,
    pub precipitation_mm: f32,
}

/// Kết quả đã chuẩn hóa từ một bản tin dự báo.
#[derive(Debug, Clone, PartialEq)]
pub struct MetReading {
    pub temperature_c: f32,
    pub symbol_code: String,
    pub rainy: bool,
    /// `Some` khi biểu tượng có hậu tố `_day` / `_night` / `_polartwilight`.
    pub is_day: Option<bool>,
    pub details: WeatherDetails,
    /// Dự báo các giờ tới (tối đa `HOURLY_POINTS`).
    pub hourly: Vec<HourlyPoint>,
    /// Dự báo tối đa 7 ngày tới.
    pub daily: Vec<DailyPoint>,
}

pub const HOURLY_POINTS: usize = 24;

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct HourlyPoint {
    /// Unix giây (UTC).
    pub time: i64,
    pub temperature_c: f32,
    pub symbol_code: String,
    pub rainy: bool,
    #[serde(default)]
    pub precipitation_mm: f32,
    #[serde(default)]
    pub wind_speed_ms: f32,
    #[serde(default)]
    pub humidity: f32,
}

/// Header cache HTTP của lần tải gần nhất.
#[derive(Debug, Clone, Default)]
pub struct MetValidators {
    pub expires: Option<SystemTime>,
    pub last_modified: Option<String>,
}

impl MetValidators {
    pub fn from_headers(headers: &reqwest::header::HeaderMap) -> Self {
        let read = |name: reqwest::header::HeaderName| {
            headers
                .get(name)
                .and_then(|v| v.to_str().ok())
                .map(|s| s.trim().to_string())
        };
        Self {
            expires: read(reqwest::header::EXPIRES).and_then(|s| httpdate::parse_http_date(&s).ok()),
            last_modified: read(reqwest::header::LAST_MODIFIED),
        }
    }

    pub fn is_unexpired(&self, now: SystemTime) -> bool {
        self.expires.is_some_and(|exp| now < exp)
    }
}

#[derive(Debug, Deserialize)]
struct Forecast {
    properties: Properties,
}

#[derive(Debug, Deserialize)]
struct Properties {
    timeseries: Vec<TimeStep>,
}

#[derive(Debug, Deserialize)]
struct TimeStep {
    time: String,
    data: StepData,
}

#[derive(Debug, Deserialize)]
struct StepData {
    instant: Instant,
    next_1_hours: Option<Period>,
    next_6_hours: Option<Period>,
}

#[derive(Debug, Deserialize)]
struct Instant {
    details: InstantDetails,
}

#[derive(Debug, Deserialize)]
struct InstantDetails {
    air_temperature: f32,
    air_pressure_at_sea_level: Option<f32>,
    cloud_area_fraction: Option<f32>,
    relative_humidity: Option<f32>,
    wind_from_direction: Option<f32>,
    wind_speed: Option<f32>,
    ultraviolet_index_clear_sky: Option<f32>,
    dew_point_temperature: Option<f32>,
}

#[derive(Debug, Deserialize)]
struct Period {
    summary: Summary,
    details: Option<PeriodDetails>,
}

#[derive(Debug, Deserialize)]
struct PeriodDetails {
    precipitation_amount: Option<f32>,
}

#[derive(Debug, Deserialize)]
struct Summary {
    symbol_code: String,
}

fn apparent_temperature(temp_c: f32, humidity_pct: f32, wind_ms: f32) -> f32 {
    let e = (humidity_pct / 100.0) * 6.105 * ((17.27 * temp_c) / (237.7 + temp_c)).exp();
    (temp_c + 0.33 * e - 0.70 * wind_ms - 4.00).clamp(temp_c - 15.0, temp_c + 15.0)
}

pub fn parse_forecast(body: &[u8]) -> Result<MetReading, String> {
    let forecast: Forecast =
        serde_json::from_slice(body).map_err(|e| format!("MET JSON không hợp lệ: {e}"))?;
    let all_steps = forecast.properties.timeseries;
    let first = all_steps.first().ok_or("MET không trả về dữ liệu dự báo")?;

    let symbol_of = |data: &StepData| {
        data.next_1_hours
            .as_ref()
            .or(data.next_6_hours.as_ref())
            .map(|p| p.summary.symbol_code.clone())
            .unwrap_or_default()
    };
    let precip_of = |data: &StepData| {
        data.next_1_hours
            .as_ref()
            .or(data.next_6_hours.as_ref())
            .and_then(|p| p.details.as_ref())
            .and_then(|d| d.precipitation_amount)
            .unwrap_or(0.0)
    };

    let symbol_code = symbol_of(&first.data);
    let inst = &first.data.instant.details;
    let humidity = inst.relative_humidity.unwrap_or(65.0);
    let wind_speed = inst.wind_speed.unwrap_or(0.0);
    let details = WeatherDetails {
        feels_like_c: apparent_temperature(inst.air_temperature, humidity, wind_speed),
        humidity,
        wind_speed_ms: wind_speed,
        wind_direction_deg: inst.wind_from_direction.unwrap_or(0.0),
        pressure_hpa: inst.air_pressure_at_sea_level.unwrap_or(1013.0),
        cloud_percent: inst.cloud_area_fraction.unwrap_or(0.0),
        uv_index: inst.ultraviolet_index_clear_sky.unwrap_or(0.0),
        dew_point_c: inst.dew_point_temperature.unwrap_or(inst.air_temperature - 4.0),
        precipitation_mm: precip_of(&first.data),
    };

    let hourly: Vec<HourlyPoint> = all_steps
        .iter()
        .filter_map(|step| {
            let symbol = symbol_of(&step.data);
            Some(HourlyPoint {
                time: parse_utc_timestamp(&step.time)?,
                temperature_c: step.data.instant.details.air_temperature,
                rainy: is_rainy_symbol(&symbol),
                symbol_code: symbol,
                precipitation_mm: precip_of(&step.data),
                wind_speed_ms: step.data.instant.details.wind_speed.unwrap_or(0.0),
                humidity: step.data.instant.details.relative_humidity.unwrap_or(65.0),
            })
        })
        .take(HOURLY_POINTS)
        .collect();

    // Tổng hợp dự báo theo ngày (tối đa 7 ngày) giữ nguyên thứ tự thời gian.
    let mut daily_acc: Vec<(String, f32, f32, String, bool, f32)> = Vec::new();
    for step in &all_steps {
        let Some(date) = step.time.get(0..10) else { continue; };
        let temp = step.data.instant.details.air_temperature;
        let sym = symbol_of(&step.data);
        let rain = is_rainy_symbol(&sym);
        let precip = precip_of(&step.data);
        let is_midday = step.time.get(11..13).is_some_and(|h| matches!(h, "06" | "09" | "12"));

        if let Some(last) = daily_acc.last_mut().filter(|d| d.0 == date) {
            last.1 = last.1.min(temp);
            last.2 = last.2.max(temp);
            if !sym.is_empty() && (is_midday || last.3.is_empty()) {
                last.3 = sym;
            }
            last.4 = last.4 || rain;
            last.5 += precip;
        } else if daily_acc.len() < 7 {
            daily_acc.push((date.to_string(), temp, temp, sym, rain, precip));
        }
    }
    let daily = daily_acc
        .into_iter()
        .map(|(date, temp_min, temp_max, symbol_code, rainy, precipitation_mm)| DailyPoint {
            date,
            temp_min,
            temp_max,
            symbol_code,
            rainy,
            precipitation_mm,
        })
        .collect();

    Ok(MetReading {
        temperature_c: inst.air_temperature,
        rainy: is_rainy_symbol(&symbol_code),
        is_day: day_from_symbol(&symbol_code),
        symbol_code,
        details,
        hourly,
        daily,
    })
}

/// "2026-11-23T14:00:00Z" → Unix giây. MET luôn trả UTC dạng này.
pub fn parse_utc_timestamp(value: &str) -> Option<i64> {
    let value = value.strip_suffix('Z')?;
    let (date, time) = value.split_once('T')?;
    let mut d = date.split('-').map(|p| p.parse::<i64>());
    let (year, month, day) = (d.next()?.ok()?, d.next()?.ok()?, d.next()?.ok()?);
    let mut t = time.split(':').map(|p| p.parse::<i64>());
    let (hour, minute) = (t.next()?.ok()?, t.next()?.ok()?);
    let second = t.next().and_then(Result::ok).unwrap_or(0);
    if !(1..=12).contains(&month) || !(1..=31).contains(&day) || hour > 23 || minute > 59 {
        return None;
    }
    // Thuật toán days_from_civil (Howard Hinnant).
    let y = if month <= 2 { year - 1 } else { year };
    let era = y.div_euclid(400);
    let yoe = y - era * 400;
    let mp = (month + 9) % 12;
    let doy = (153 * mp + 2) / 5 + day - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    let days = era * 146_097 + doe - 719_468;
    Some(days * 86_400 + hour * 3600 + minute * 60 + second)
}

fn is_rainy_symbol(symbol: &str) -> bool {
    ["rain", "sleet", "drizzle", "thunder", "shower"]
        .iter()
        .any(|kw| symbol.contains(kw))
}

fn day_from_symbol(symbol: &str) -> Option<bool> {
    if symbol.ends_with("_day") {
        Some(true)
    } else if symbol.ends_with("_night") || symbol.ends_with("_polartwilight") {
        Some(false)
    } else {
        None
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    const SAMPLE: &str = r#"{"type":"Feature","properties":{"timeseries":[
        {"time":"2026-11-23T14:00:00Z","data":{
            "instant":{"details":{"air_temperature":23.4}},
            "next_1_hours":{"summary":{"symbol_code":"lightrainshowers_night"}}}},
        {"time":"2026-11-23T15:00:00Z","data":{
            "instant":{"details":{"air_temperature":22.0}}}}]}}"#;

    #[test]
    fn parses_first_timestep() {
        let r = parse_forecast(SAMPLE.as_bytes()).unwrap();
        assert_eq!(r.temperature_c, 23.4);
        assert_eq!(r.symbol_code, "lightrainshowers_night");
        assert!(r.rainy);
        assert_eq!(r.is_day, Some(false));
        assert_eq!(r.hourly.len(), 2);
        assert_eq!(r.hourly[0].time, 1_795_442_400);
        assert!(r.hourly[0].rainy);
        assert_eq!(r.hourly[1].symbol_code, "");
    }

    #[test]
    fn parses_utc_timestamps() {
        assert_eq!(parse_utc_timestamp("1970-01-01T00:00:00Z"), Some(0));
        assert_eq!(parse_utc_timestamp("2026-11-23T14:00:00Z"), Some(1_795_442_400));
        assert_eq!(parse_utc_timestamp("2024-02-29T12:30:00Z"), Some(1_709_209_800));
        assert_eq!(parse_utc_timestamp("2026-11-23 14:00"), None);
    }

    #[test]
    fn classifies_symbols() {
        assert!(!is_rainy_symbol("clearsky_day"));
        assert!(!is_rainy_symbol("partlycloudy_night"));
        assert!(is_rainy_symbol("heavyrainandthunder"));
        assert!(is_rainy_symbol("sleet"));
        assert_eq!(day_from_symbol("fair_day"), Some(true));
        assert_eq!(day_from_symbol("cloudy"), None);
        assert_eq!(day_from_symbol("clearsky_polartwilight"), Some(false));
    }

    #[test]
    fn url_rounds_to_four_decimals_and_ua_has_contact() {
        assert_eq!(
            forecast_url(21.028_511, 105.854_166),
            "https://api.met.no/weatherapi/locationforecast/2.0/complete?lat=21.0285&lon=105.8542"
        );
        assert!(user_agent().starts_with("AuraDesk/") && user_agent().contains(CONTACT_URL));
    }

    #[test]
    fn rejects_empty_timeseries() {
        assert!(parse_forecast(br#"{"properties":{"timeseries":[]}}"#).is_err());
    }
}
