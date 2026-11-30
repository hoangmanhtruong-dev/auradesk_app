use serde::{Deserialize, Serialize};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, RwLock};
use std::path::{Path, PathBuf};
use std::time::SystemTime;
use std::result::Result as StdResult;
use tauri::{AppHandle, Emitter, Manager, State, WebviewWindow};
use tokio::time::{sleep, Duration};
use tracing::{info, warn};

use aura_win32::theme::{set_app_theme, set_accent_color, rgb_to_abgr, AppTheme};
use aura_win32::wallpaper::set_wallpaper;
use aura_win32::cursor::{install_cursor_pack, CursorPack};
use crate::commands::catalog::{copy_to_active, parse_hex, resolve_library_dir};
use crate::commands::{mutation, sun, weather_met};
use crate::state::AppState;

/// Trạng thái thời tiết ánh xạ từ WMO code.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum WmoState {
    Morning,
    Day,
    Evening,
    Night,
    Rain,
}

/// Chỉ số chất lượng không khí (từ Open-Meteo Air Quality API).
#[derive(Debug, Clone, Serialize, Deserialize, Default)]
pub struct AirQualityInfo {
    pub us_aqi: Option<u32>,
    pub pm2_5: Option<f32>,
}

/// Cache kết quả thời tiết từ MET Norway / Open-Meteo.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherCache {
    pub temperature_c: f32,
    pub weather_code: u32,
    pub wmo_state: WmoState,
    pub is_day: bool,
    pub last_updated: String,
    pub sunrise: Option<String>,
    pub sunset: Option<String>,
    /// Tọa độ của lần lấy dữ liệu gần nhất (đổi thành phố → cache mất hiệu lực).
    pub coords: Option<(f64, f64)>,
    /// Chỉ số chi tiết hiện tại (độ ẩm, gió, áp suất, UV, cảm giác như...).
    #[serde(default)]
    pub details: Option<weather_met::WeatherDetails>,
    /// Dự báo các giờ tới (chỉ có với MET Norway).
    #[serde(default)]
    pub hourly: Vec<weather_met::HourlyPoint>,
    /// Dự báo tối đa 7 ngày tới.
    #[serde(default)]
    pub daily: Vec<weather_met::DailyPoint>,
    /// Chất lượng không khí (best-effort).
    #[serde(default)]
    pub aqi: Option<AirQualityInfo>,
}

/// Thông tin thời tiết gửi lên React UI.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherInfo {
    pub temperature_c: f32,
    pub wmo_state: WmoState,
    pub is_day: bool,
    pub last_updated: String,
}

/// Cấu hình Open-Meteo.
#[derive(Debug, Clone)]
pub struct OpenMeteoConfig {
    pub latitude: f64,
    pub longitude: f64,
    pub timezone: String,
}

impl Default for OpenMeteoConfig {
    fn default() -> Self {
        Self {
            latitude: 21.0285,
            longitude: 105.8542,
            timezone: "Asia/Ho_Chi_Minh".to_string(),
        }
    }
}

/// Cấu hình tự động đổi theme theo thời tiết lưu tại `%LOCALAPPDATA%\AuraDesk\weather_config.json`.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherThemeConfig {
    pub auto_apply: bool,
    pub check_interval_mins: u64,
    pub city_name: String,
    #[serde(default)]
    pub locality_name: Option<String>,
    pub latitude: f64,
    pub longitude: f64,
    pub timezone: String,
    pub apply_theme: bool,
    pub apply_accent: bool,
    pub apply_wallpaper: bool,
    pub apply_cursor: bool,
    pub last_applied_state: Option<String>,
}

impl Default for WeatherThemeConfig {
    fn default() -> Self {
        Self {
            auto_apply: false,
            check_interval_mins: 15,
            city_name: "Hà Nội".to_string(),
            locality_name: None,
            latitude: 21.0285,
            longitude: 105.8542,
            timezone: "Asia/Ho_Chi_Minh".to_string(),
            apply_theme: true,
            apply_accent: true,
            apply_wallpaper: true,
            apply_cursor: true,
            last_applied_state: None,
        }
    }
}

fn weather_config_path() -> PathBuf {
    let local = std::env::var("LOCALAPPDATA")
        .unwrap_or_else(|_| std::env::temp_dir().to_string_lossy().to_string());
    Path::new(&local).join("AuraDesk").join("weather_config.json")
}

pub fn load_weather_config() -> WeatherThemeConfig {
    let path = weather_config_path();
    if let Ok(content) = std::fs::read_to_string(&path) {
        if let Ok(cfg) = serde_json::from_str(&content) {
            return cfg;
        }
    }
    WeatherThemeConfig::default()
}

fn validate_coordinates(latitude: f64, longitude: f64) -> StdResult<(), String> {
    if !latitude.is_finite() || !(-90.0..=90.0).contains(&latitude) {
        return Err(format!("Vĩ độ không hợp lệ: {}", latitude));
    }
    if !longitude.is_finite() || !(-180.0..=180.0).contains(&longitude) {
        return Err(format!("Kinh độ không hợp lệ: {}", longitude));
    }
    Ok(())
}

fn read_setting(name: &str, build_time: Option<&'static str>) -> Option<String> {
    std::env::var(name)
        .ok()
        .or_else(|| build_time.map(str::to_string))
        .map(|s| s.trim().to_string())
        .filter(|s| !s.is_empty())
}

/// Key Open-Meteo thương mại (biến môi trường lúc chạy, hoặc nhúng lúc build). Không có → dùng MET Norway.
fn commercial_api_key() -> Option<String> {
    read_setting("AURADESK_WEATHER_API_KEY", option_env!("AURADESK_WEATHER_API_KEY"))
}

fn unix_now() -> u64 {
    SystemTime::now()
        .duration_since(SystemTime::UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs()
}

/// Giờ địa phương của máy (MET trả thời gian UTC; người dùng thường chọn thành phố của chính mình).
fn local_hour_now() -> u32 {
    let time = unsafe { windows::Win32::System::SystemInformation::GetLocalTime() };
    u32::from(time.wHour)
}

fn build_weather_forecast_url(config: &OpenMeteoConfig) -> StdResult<String, String> {
    validate_coordinates(config.latitude, config.longitude)?;
    let tz_clean = config.timezone.trim();
    let tz = if tz_clean.is_empty() {
        "auto"
    } else {
        tz_clean
    };
    let encoded_tz = urlencoding::encode(tz);

    // Endpoint thương mại (Open-Meteo Commercial API / proxy riêng). Ưu tiên biến môi trường lúc chạy
    // (dev), sau đó giá trị nhúng lúc build — bản MSIX không nhận biến môi trường của người dùng.
    let api_key = commercial_api_key();
    let base_url = read_setting("AURADESK_WEATHER_API_BASE", option_env!("AURADESK_WEATHER_API_BASE"))
        .map(|s| s.trim_end_matches('/').to_string())
        .filter(|s| s.starts_with("https://"))
        .unwrap_or_else(|| {
            if api_key.is_some() {
                "https://customer-api.open-meteo.com/v1/forecast".to_string()
            } else {
                "https://api.open-meteo.com/v1/forecast".to_string()
            }
        });

    let mut url = format!(
        "{}?latitude={}&longitude={}&current_weather=true&timezone={}",
        base_url, config.latitude, config.longitude, encoded_tz
    );
    if let Some(key) = api_key {
        url.push_str("&apikey=");
        url.push_str(&urlencoding::encode(&key));
    }
    Ok(url)
}

pub fn save_weather_config(cfg: &WeatherThemeConfig) -> StdResult<(), String> {
    validate_coordinates(cfg.latitude, cfg.longitude)?;
    let path = weather_config_path();
    if let Some(parent) = path.parent() {
        let _ = std::fs::create_dir_all(parent);
    }
    let data = serde_json::to_string_pretty(cfg)
        .map_err(|e| format!("Lỗi serialize cấu hình thời tiết: {}", e))?;
    std::fs::write(&path, data)
        .map_err(|e| format!("Lỗi ghi file cấu hình thời tiết: {}", e))?;
    Ok(())
}

/// DTO mô tả 5 trạng thái động theo thời tiết.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherProfileDto {
    pub state: String,
    pub label: String,
    pub time_range: String,
    pub description: String,
    pub mode: String,
    pub accent: String,
    pub wallpaper_preview: String,
    pub wallpaper_file: String,
    pub cursor: String,
    pub is_current: bool,
    pub is_applied: bool,
}

pub fn get_weather_profiles(current_state: &str, applied_state: Option<&str>) -> Vec<WeatherProfileDto> {
    vec![
        WeatherProfileDto {
            state: "morning".to_string(),
            label: "Buổi sáng".to_string(),
            time_range: "05:00 - 11:59".to_string(),
            description: "Tông màu be sương mai ấm áp, dịu mắt và nhẹ nhàng khởi đầu ngày mới.".to_string(),
            mode: "dark".to_string(),
            accent: "#A88865".to_string(),
            wallpaper_preview: "previews/wallpaper-sandstone-2.jpg".to_string(),
            wallpaper_file: "wallpaper-sandstone-2.jpg".to_string(),
            cursor: "coral".to_string(),
            is_current: current_state == "morning",
            is_applied: applied_state == Some("morning"),
        },
        WeatherProfileDto {
            state: "day".to_string(),
            label: "Ban ngày".to_string(),
            time_range: "12:00 - 16:59".to_string(),
            description: "Xanh thép Bắc Âu êm dịu, loại bỏ hoàn toàn độ chói để làm việc tập trung sâu.".to_string(),
            mode: "dark".to_string(),
            accent: "#5B7B9A".to_string(),
            wallpaper_preview: "previews/wallpaper-ocean-2.jpg".to_string(),
            wallpaper_file: "wallpaper-ocean-2.jpg".to_string(),
            cursor: "ocean".to_string(),
            is_current: current_state == "day",
            is_applied: applied_state == Some("day"),
        },
        WeatherProfileDto {
            state: "evening".to_string(),
            label: "Hoàng hôn".to_string(),
            time_range: "17:00 - 20:59".to_string(),
            description: "Sắc cam đất gốm mờ trầm ấm, giảm tối đa ánh sáng xanh giúp thư giãn thị giác cuối ngày.".to_string(),
            mode: "dark".to_string(),
            accent: "#A06A5E".to_string(),
            wallpaper_preview: "previews/wallpaper-sunset-2.jpg".to_string(),
            wallpaper_file: "wallpaper-sunset-2.jpg".to_string(),
            cursor: "coral".to_string(),
            is_current: current_state == "evening",
            is_applied: applied_state == Some("evening"),
        },
        WeatherProfileDto {
            state: "night".to_string(),
            label: "Ban đêm".to_string(),
            time_range: "21:00 - 04:59".to_string(),
            description: "Đêm sâu tĩnh mịch, tông xám chàm êm dịu bảo vệ mắt tuyệt đối trong bóng tối.".to_string(),
            mode: "dark".to_string(),
            accent: "#4E5D78".to_string(),
            wallpaper_preview: "previews/wallpaper-midnight-1.jpg".to_string(),
            wallpaper_file: "wallpaper-midnight-1.jpg".to_string(),
            cursor: "graphite".to_string(),
            is_current: current_state == "night",
            is_applied: applied_state == Some("night"),
        },
        WeatherProfileDto {
            state: "rain".to_string(),
            label: "Trời mưa / Dông".to_string(),
            time_range: "Khi có mưa hoặc bão".to_string(),
            description: "Xanh rêu khói và tông xám sương mờ tĩnh lặng, êm đềm và thư thái tuyệt đối.".to_string(),
            mode: "dark".to_string(),
            accent: "#527873".to_string(),
            wallpaper_preview: "previews/wallpaper-monochrome-1.jpg".to_string(),
            wallpaper_file: "wallpaper-monochrome-1.jpg".to_string(),
            cursor: "graphite".to_string(),
            is_current: current_state == "rain",
            is_applied: applied_state == Some("rain"),
        },
    ]
}

/// Động cơ scheduler thời tiết chạy ngầm.
pub struct WeatherScheduler {
    app: AppHandle,
    cache: RwLock<WeatherCache>,
    met_validators: RwLock<weather_met::MetValidators>,
    /// Gom các lần làm mới đồng thời (main/island/widgets mở cùng lúc) thành một request mạng.
    refresh_lock: tokio::sync::Mutex<()>,
    running: AtomicBool,
}

impl WeatherScheduler {
    pub fn new(app: AppHandle) -> Self {
        Self {
            app,
            cache: RwLock::new(WeatherCache {
                temperature_c: 0.0,
                weather_code: 0,
                wmo_state: WmoState::Day,
                is_day: true,
                last_updated: String::new(),
                sunrise: None,
                sunset: None,
                coords: None,
                details: None,
                hourly: Vec::new(),
                daily: Vec::new(),
                aqi: None,
            }),
            met_validators: RwLock::new(weather_met::MetValidators::default()),
            refresh_lock: tokio::sync::Mutex::new(()),
            running: AtomicBool::new(true),
        }
    }

    /// Dừng vòng lặp nền. Scheduler sẽ thoát ở lần kiểm tra kế tiếp.
    pub fn stop(&self) {
        self.running.store(false, Ordering::SeqCst);
    }

    pub fn is_running(&self) -> bool {
        self.running.load(Ordering::SeqCst)
    }

    /// Vòng lặp cập nhật định kỳ.
    pub async fn run(self: Arc<Self>) {
        loop {
            if !self.is_running() {
                break;
            }
            let config = load_weather_config();
            let interval_secs = config.check_interval_mins.max(1).saturating_mul(60).max(30);
            sleep(Duration::from_secs(interval_secs)).await;

            if !self.is_running() {
                break;
            }

            let latest_config = load_weather_config();
            let open_meteo_config = OpenMeteoConfig {
                latitude: latest_config.latitude,
                longitude: latest_config.longitude,
                timezone: latest_config.timezone.clone(),
            };

            if let Err(e) = self.refresh_weather_with_config(&open_meteo_config).await {
                warn!("Weather background refresh failed: {}", e);
                continue;
            }

            let cache = self.cache.read().unwrap_or_else(|e| e.into_inner()).clone();
            let state_str = match cache.wmo_state {
                WmoState::Morning => "morning",
                WmoState::Day => "day",
                WmoState::Evening => "evening",
                WmoState::Night => "night",
                WmoState::Rain => "rain",
            };

            // Bắn sự kiện weather-updated cho React
            let _ = self.app.emit("weather-updated", WeatherResponse::from(&self.get_weather_info()));

            // Tự động áp dụng nếu auto_apply bật
            if latest_config.auto_apply {
                let should_apply = match &latest_config.last_applied_state {
                    Some(prev) => prev != state_str,
                    None => true,
                };

                if should_apply {
                    info!("Tự động đổi theme thời tiết: {}", state_str);
                    let app_state = self.app.state::<AppState>();
                    if let Err(e) = apply_weather_profile_impl(&self.app, &app_state, state_str, &latest_config).await {
                        warn!("Auto-apply weather theme error: {}", e);
                    }
                }
            }
        }
    }

    /// Làm mới dữ liệu (tự lấy khóa single-flight).
    pub async fn refresh_weather_with_config(&self, config: &OpenMeteoConfig) -> StdResult<(), String> {
        let _single_flight = self.refresh_lock.lock().await;
        self.refresh_locked(config).await
    }

    /// Làm mới khi đã giữ `refresh_lock`.
    async fn refresh_locked(&self, config: &OpenMeteoConfig) -> StdResult<(), String> {
        validate_coordinates(config.latitude, config.longitude)?;
        let client = reqwest::Client::builder()
            .timeout(Duration::from_secs(10))
            .user_agent(weather_met::user_agent())
            .build()
            .map_err(|e| format!("HTTP client init failed: {}", e))?;

        let (temperature_c, weather_code, wmo_state, is_day, details, hourly, daily) =
            if commercial_api_key().is_some() {
                let (t, c, st, d) = self.fetch_open_meteo(&client, config).await?;
                (t, c, st, d, None, Vec::new(), Vec::new())
            } else {
                match self.fetch_met(&client, config).await? {
                    Some(reading) => reading,
                    // 304 Not Modified / chưa hết hạn: giữ dữ liệu cũ, chỉ làm mới mốc thời gian.
                    None => {
                        let mut cache = self.cache.write().unwrap_or_else(|e| e.into_inner());
                        cache.last_updated = unix_now().to_string();
                        return Ok(());
                    }
                }
            };

        let aqi = fetch_air_quality_best_effort(&client, config.latitude, config.longitude).await;

        let updated = WeatherCache {
            temperature_c,
            weather_code,
            wmo_state,
            is_day,
            last_updated: unix_now().to_string(),
            sunrise: None,
            sunset: None,
            coords: Some((config.latitude, config.longitude)),
            details,
            hourly,
            daily,
            aqi,
        };
        *self.cache.write().unwrap_or_else(|e| e.into_inner()) = updated;

        info!(
            "Weather updated: {}°C, code={}, state={:?}, is_day={}",
            temperature_c, weather_code, wmo_state, is_day
        );
        Ok(())
    }

    /// Open-Meteo (chỉ khi có key thương mại).
    async fn fetch_open_meteo(
        &self,
        client: &reqwest::Client,
        config: &OpenMeteoConfig,
    ) -> StdResult<(f32, u32, WmoState, bool), String> {
        let url = build_weather_forecast_url(config)?;
        let resp = client
            .get(&url)
            .send()
            .await
            .map_err(|e| format!("HTTP request failed: {}", e))?;
        if !resp.status().is_success() {
            return Err(format!("Open-Meteo returned status {}", resp.status()));
        }
        let json: OpenMeteoResponse = resp.json().await.map_err(|e| format!("JSON parse failed: {}", e))?;
        let current = json.current_weather.ok_or("No current_weather in response")?;
        let is_day = current.is_day == 1;
        let state = map_wmo_code(current.weather_code, is_day, local_hour_from_iso(&current.time));
        Ok((current.temperature, current.weather_code, state, is_day))
    }

    /// MET Norway. `Ok(None)` khi dữ liệu cũ vẫn còn hiệu lực (chưa hết `Expires` hoặc 304).
    async fn fetch_met(
        &self,
        client: &reqwest::Client,
        config: &OpenMeteoConfig,
    ) -> StdResult<
        Option<(
            f32,
            u32,
            WmoState,
            bool,
            Option<weather_met::WeatherDetails>,
            Vec<weather_met::HourlyPoint>,
            Vec<weather_met::DailyPoint>,
        )>,
        String,
    > {
        let same_place = {
            let cache = self.cache.read().unwrap_or_else(|e| e.into_inner());
            cache.coords.is_some_and(|(lat, lon)| {
                (lat - config.latitude).abs() < 1e-4 && (lon - config.longitude).abs() < 1e-4
            })
        };
        let validators = if same_place {
            self.met_validators.read().unwrap_or_else(|e| e.into_inner()).clone()
        } else {
            weather_met::MetValidators::default()
        };
        if same_place && validators.is_unexpired(SystemTime::now()) {
            return Ok(None);
        }

        let mut request = client.get(weather_met::forecast_url(config.latitude, config.longitude));
        if let Some(last_modified) = &validators.last_modified {
            request = request.header(reqwest::header::IF_MODIFIED_SINCE, last_modified);
        }
        let resp = request
            .send()
            .await
            .map_err(|e| format!("Không kết nối được MET Norway: {}", e))?;
        let status = resp.status();
        let fresh_validators = weather_met::MetValidators::from_headers(resp.headers());

        if status == reqwest::StatusCode::NOT_MODIFIED {
            *self.met_validators.write().unwrap_or_else(|e| e.into_inner()) = weather_met::MetValidators {
                last_modified: validators.last_modified,
                ..fresh_validators
            };
            return Ok(None);
        }
        if !status.is_success() {
            return Err(format!("MET Norway trả về mã {}", status));
        }

        let body = resp.bytes().await.map_err(|e| format!("Đọc dữ liệu MET thất bại: {}", e))?;
        let reading = weather_met::parse_forecast(&body)?;
        *self.met_validators.write().unwrap_or_else(|e| e.into_inner()) = fresh_validators;

        let hour = local_hour_now();
        let is_day = reading.is_day.unwrap_or((6..18).contains(&hour));
        // Mã giả WMO để giữ nguyên cách ánh xạ trạng thái (61 = mưa, 0 = trời quang).
        let pseudo_code = if reading.rainy { 61 } else { 0 };
        Ok(Some((
            reading.temperature_c,
            pseudo_code,
            map_wmo_code(pseudo_code, is_day, hour),
            is_day,
            Some(reading.details),
            reading.hourly,
            reading.daily,
        )))
    }

    /// Cache còn dùng được: cùng tọa độ và chưa quá `max_age_secs` kể từ lần lấy gần nhất.
    pub fn is_fresh(&self, config: &OpenMeteoConfig, max_age_secs: u64) -> bool {
        let cache = self.cache.read().unwrap_or_else(|e| e.into_inner());
        let same_place = cache.coords.is_some_and(|(lat, lon)| {
            (lat - config.latitude).abs() < 1e-4 && (lon - config.longitude).abs() < 1e-4
        });
        let Ok(fetched_at) = cache.last_updated.parse::<u64>() else {
            return false;
        };
        let now = SystemTime::now()
            .duration_since(SystemTime::UNIX_EPOCH)
            .unwrap_or_default()
            .as_secs();
        same_place && fetched_at <= now && now - fetched_at < max_age_secs
    }

    pub fn hourly(&self) -> Vec<weather_met::HourlyPoint> {
        self.cache.read().unwrap_or_else(|e| e.into_inner()).hourly.clone()
    }

    pub fn daily(&self) -> Vec<weather_met::DailyPoint> {
        self.cache.read().unwrap_or_else(|e| e.into_inner()).daily.clone()
    }

    pub fn details(&self) -> Option<weather_met::WeatherDetails> {
        self.cache.read().unwrap_or_else(|e| e.into_inner()).details.clone()
    }

    pub fn aqi(&self) -> Option<AirQualityInfo> {
        self.cache.read().unwrap_or_else(|e| e.into_inner()).aqi.clone()
    }

    pub fn get_weather_info(&self) -> WeatherInfo {
        let cache = self.cache.read().unwrap_or_else(|e| e.into_inner());
        WeatherInfo {
            temperature_c: cache.temperature_c,
            wmo_state: cache.wmo_state,
            is_day: cache.is_day,
            last_updated: cache.last_updated.clone(),
        }
    }
}

#[derive(Debug, Deserialize)]
struct OpenMeteoAqiResp {
    current: Option<OpenMeteoAqiCurrent>,
}

#[derive(Debug, Deserialize)]
struct OpenMeteoAqiCurrent {
    us_aqi: Option<u32>,
    pm2_5: Option<f32>,
}

async fn fetch_air_quality_best_effort(
    client: &reqwest::Client,
    latitude: f64,
    longitude: f64,
) -> Option<AirQualityInfo> {
    let url = format!(
        "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={latitude:.4}&longitude={longitude:.4}&current=us_aqi,pm2_5"
    );
    let resp = tokio::time::timeout(Duration::from_secs(3), client.get(&url).send())
        .await
        .ok()?
        .ok()?;
    if !resp.status().is_success() {
        return None;
    }
    let parsed: OpenMeteoAqiResp = resp.json().await.ok()?;
    let cur = parsed.current?;
    Some(AirQualityInfo {
        us_aqi: cur.us_aqi,
        pm2_5: cur.pm2_5,
    })
}

/// Lấy giờ địa phương từ chuỗi `current_weather.time`.
pub fn local_hour_from_iso(time: &str) -> u32 {
    time.split_once('T')
        .and_then(|(_, rest)| rest.get(0..2))
        .and_then(|hour| hour.parse().ok())
        .filter(|hour| *hour < 24)
        .unwrap_or(12)
}

pub fn map_wmo_code(code: u32, is_day: bool, local_hour: u32) -> WmoState {
    match code {
        51 | 53 | 55 | 56 | 57 | 61 | 63 | 65 | 66 | 67 | 95 | 96 | 99 => return WmoState::Rain,
        _ => {}
    }

    let base = match local_hour {
        5..=11 => WmoState::Morning,
        12..=16 => WmoState::Day,
        17..=20 => WmoState::Evening,
        _ => WmoState::Night,
    };

    if !is_day && matches!(base, WmoState::Morning | WmoState::Day) {
        return WmoState::Night;
    }

    base
}

#[derive(Debug, Deserialize)]
struct OpenMeteoResponse {
    current_weather: Option<CurrentWeather>,
}

#[derive(Debug, Deserialize)]
struct CurrentWeather {
    temperature: f32,
    #[serde(rename = "weathercode")]
    weather_code: u32,
    is_day: u8,
    #[allow(dead_code)]
    time: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub enum WeatherState {
    Morning,
    Day,
    Evening,
    Night,
    Rain,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherResponse {
    pub temperature_c: f32,
    pub state: WeatherState,
    pub is_day: bool,
    pub last_updated: String,
    /// Dòng ghi nguồn bắt buộc theo giấy phép dữ liệu (CC BY 4.0) của nhà cung cấp đang dùng.
    pub attribution: String,
}

fn weather_attribution() -> String {
    if commercial_api_key().is_some() {
        "Open-Meteo.com · CC BY 4.0".to_string()
    } else {
        "MET Norway (met.no) · CC BY 4.0".to_string()
    }
}

impl From<&WeatherInfo> for WeatherResponse {
    fn from(info: &WeatherInfo) -> Self {
        Self {
            temperature_c: info.temperature_c,
            state: match info.wmo_state {
                WmoState::Morning => WeatherState::Morning,
                WmoState::Day => WeatherState::Day,
                WmoState::Evening => WeatherState::Evening,
                WmoState::Night => WeatherState::Night,
                WmoState::Rain => WeatherState::Rain,
            },
            is_day: info.is_day,
            last_updated: info.last_updated.clone(),
            attribution: weather_attribution(),
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ApplyWeatherResponse {
    pub success: bool,
    pub state: String,
    pub applied_items: Vec<String>,
}

/// Thực hiện áp dụng bộ theme thời tiết thật vào Windows Registry (HKCU).
pub async fn apply_weather_profile_impl(
    app: &AppHandle,
    state: &AppState,
    target_state: &str,
    config: &WeatherThemeConfig,
) -> StdResult<Vec<String>, String> {
    let current_profiles = get_weather_profiles(target_state, None);
    let profile = current_profiles.into_iter()
        .find(|p| p.state == target_state)
        .ok_or_else(|| format!("Không tìm thấy cấu hình cho trạng thái: {}", target_state))?;

    let _guard = mutation::begin_apply_on(state, None).await?;

    let lib_dir = resolve_library_dir(app);
    let config_clone = config.clone();

    let result = tokio::task::spawn_blocking(move || -> StdResult<Vec<String>, String> {
        let mut applied_items = Vec::new();
        // 1. Chế độ giao diện (Sáng / Tối)
        if config_clone.apply_theme {
            let app_theme = match profile.mode.as_str() {
                "light" => AppTheme::Light,
                _ => AppTheme::Dark,
            };
            set_app_theme(app_theme).map_err(|e| e.to_string())?;
            applied_items.push("theme".to_string());
        }

        // 2. Màu nhấn (Accent color) - Sử dụng color_prevalence = 0 để giữ Taskbar tối thanh lịch, không bị lóa
        if config_clone.apply_accent {
            if let Some((r, g, b)) = parse_hex(&profile.accent) {
                let abgr = rgb_to_abgr(r, g, b, 255);
                set_accent_color(abgr, 0).map_err(|e| e.to_string())?;
                applied_items.push("accent".to_string());
            }
        }

        // 3. Hình nền (Wallpaper)
        if config_clone.apply_wallpaper {
            let src = lib_dir.join("wallpapers").join(&profile.wallpaper_file);
            if src.exists() {
                let rel_dest = PathBuf::from("wallpapers").join(&profile.wallpaper_file);
                let dest = copy_to_active(&src, &rel_dest)?;
                set_wallpaper(&dest.to_string_lossy()).map_err(|e| e.to_string())?;
                applied_items.push("wallpaper".to_string());
            }
        }

        // 4. Con trỏ chuột (Cursor 15 roles)
        if config_clone.apply_cursor {
            let cursor_dir = lib_dir.join("cursors").join(&profile.cursor);
            if cursor_dir.exists() {
                let mut paths = Vec::new();
                for key in aura_win32::cursor::CURSOR_KEYS {
                    let cur_file = cursor_dir.join(format!("{}.cur", key));
                    if cur_file.exists() {
                        let rel_dest = PathBuf::from("cursors").join(&profile.cursor).join(format!("{}.cur", key));
                        let dest = copy_to_active(&cur_file, &rel_dest)?;
                        paths.push((key.to_string(), dest.to_string_lossy().to_string()));
                    }
                }
                if !paths.is_empty() {
                    install_cursor_pack(&CursorPack {
                        name: profile.cursor.clone(),
                        paths,
                    }).map_err(|e| e.to_string())?;
                    applied_items.push("cursor".to_string());
                }
            }
        }

        Ok(applied_items)
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng theme thời tiết: {}", e))?;

    let applied_items = match result {
        Ok(items) => items,
        Err(err) => {
            let rolled = mutation::rollback_last_on(state).await;
            return Err(format!(
                "Lỗi khi áp dụng theme thời tiết ({}): {}",
                mutation::rollback_status_suffix(rolled),
                err
            ));
        }
    };

    let mut updated_config = config.clone();
    updated_config.last_applied_state = Some(target_state.to_string());
    let _ = save_weather_config(&updated_config);

    // Bắn event báo cho React UI
    let _ = app.emit("weather-theme-applied", serde_json::json!({
        "state": target_state,
        "applied_items": applied_items.clone(),
    }));

    Ok(applied_items)
}

async fn get_or_init_scheduler(app: &AppHandle, state: &AppState) -> Arc<WeatherScheduler> {
    let mut weather_lock = state.weather.lock().await;
    if let Some(scheduler) = weather_lock.as_ref() {
        if scheduler.is_running() {
            return Arc::clone(scheduler);
        }
    }
    let scheduler = Arc::new(WeatherScheduler::new(app.clone()));
    tauri::async_runtime::spawn(Arc::clone(&scheduler).run());
    *weather_lock = Some(Arc::clone(&scheduler));
    scheduler
}

/// ===== Tauri Commands =====

/// Lấy thông tin thời tiết hiện tại. Mặc định trả cache (scheduler nền tự làm mới theo chu kỳ)
/// để các cửa sổ main/island/widgets không cùng gọi API; `force = true` khi người dùng bấm làm mới.
#[tauri::command]
pub async fn weather_get_current(
    app: AppHandle,
    state: State<'_, AppState>,
    force: Option<bool>,
) -> StdResult<WeatherResponse, String> {
    let scheduler = get_or_init_scheduler(&app, &state).await;
    let config = load_weather_config();
    let open_meteo_config = OpenMeteoConfig {
        latitude: config.latitude,
        longitude: config.longitude,
        timezone: config.timezone.clone(),
    };
    let max_age_secs = config.check_interval_mins.max(1).saturating_mul(60);
    let _single_flight = scheduler.refresh_lock.lock().await;
    // Kiểm tra lại sau khi chờ khóa: lần gọi trước có thể vừa làm mới xong.
    if force.unwrap_or(false) || !scheduler.is_fresh(&open_meteo_config, max_age_secs) {
        scheduler.refresh_locked(&open_meteo_config).await?;
    }
    Ok(WeatherResponse::from(&scheduler.get_weather_info()))
}

#[derive(Debug, Clone, Serialize)]
pub struct WeatherForecastResponse {
    pub city_name: String,
    pub locality_name: Option<String>,
    /// Các giờ tới (bỏ các mốc đã qua hơn 1 giờ).
    pub hourly: Vec<weather_met::HourlyPoint>,
    /// Dự báo tối đa 7 ngày tới.
    pub daily: Vec<weather_met::DailyPoint>,
    /// Chỉ số chi tiết hiện tại.
    pub details: Option<weather_met::WeatherDetails>,
    /// Chất lượng không khí (Open-Meteo).
    pub aqi: Option<AirQualityInfo>,
    /// Unix giây (UTC); `None` ở ngày/đêm vùng cực.
    pub sunrise: Option<i64>,
    pub sunset: Option<i64>,
    /// "day" | "night" khi ở vùng cực, ngược lại `None`.
    pub polar: Option<String>,
}

/// Dự báo theo giờ/ngày (từ cache, không gọi mạng thêm) + giờ mặt trời mọc/lặn tính cục bộ.
#[tauri::command]
pub async fn weather_get_forecast(
    app: AppHandle,
    state: State<'_, AppState>,
) -> StdResult<WeatherForecastResponse, String> {
    let scheduler = get_or_init_scheduler(&app, &state).await;
    let config = load_weather_config();
    let now = unix_now() as i64;
    let (sunrise, sunset, polar) = match sun::sun_day(config.latitude, config.longitude, now) {
        sun::SunDay::Normal { sunrise, sunset } => (Some(sunrise), Some(sunset), None),
        sun::SunDay::PolarDay => (None, None, Some("day".to_string())),
        sun::SunDay::PolarNight => (None, None, Some("night".to_string())),
    };
    Ok(WeatherForecastResponse {
        city_name: config.city_name.clone(),
        locality_name: config.locality_name.clone(),
        hourly: scheduler.hourly().into_iter().filter(|h| h.time >= now - 3600).collect(),
        daily: scheduler.daily(),
        details: scheduler.details(),
        aqi: scheduler.aqi(),
        sunrise,
        sunset,
        polar,
    })
}

/// Lấy cấu hình tự động theme thời tiết.
#[tauri::command]
pub async fn weather_get_config() -> StdResult<WeatherThemeConfig, String> {
    Ok(load_weather_config())
}

/// Lưu cấu hình tự động theme thời tiết.
#[tauri::command]
pub async fn weather_save_config(
    window: WebviewWindow,
    config: WeatherThemeConfig,
) -> StdResult<(), String> {
    mutation::require_main_window(&window)?;
    save_weather_config(&config)
}

/// Lấy danh sách 5 profile thời tiết (kèm trạng thái hiện tại & đã áp dụng).
#[tauri::command]
pub async fn weather_get_profiles(
    app: AppHandle,
    state: State<'_, AppState>,
) -> StdResult<Vec<WeatherProfileDto>, String> {
    let scheduler = get_or_init_scheduler(&app, &state).await;
    let weather_info = scheduler.get_weather_info();
    let current_state = match weather_info.wmo_state {
        WmoState::Morning => "morning",
        WmoState::Day => "day",
        WmoState::Evening => "evening",
        WmoState::Night => "night",
        WmoState::Rain => "rain",
    };
    let config = load_weather_config();
    Ok(get_weather_profiles(current_state, config.last_applied_state.as_deref()))
}

/// Áp dụng trực tiếp 1 profile thời tiết vào Windows (người dùng chọn thử nghiệm).
#[tauri::command]
pub async fn weather_apply_profile(
    window: WebviewWindow,
    state_id: String,
    app: AppHandle,
    state: State<'_, AppState>,
) -> StdResult<ApplyWeatherResponse, String> {
    mutation::require_main_window(&window)?;
    let config = load_weather_config();
    let applied_items = apply_weather_profile_impl(&app, &state, &state_id, &config).await?;
    Ok(ApplyWeatherResponse {
        success: true,
        state: state_id,
        applied_items,
    })
}

/// Đồng bộ ngay theo thời tiết thực tế tại thành phố đã cấu hình.
#[tauri::command]
pub async fn weather_sync_now(
    window: WebviewWindow,
    app: AppHandle,
    state: State<'_, AppState>,
) -> StdResult<ApplyWeatherResponse, String> {
    mutation::require_window(&window, &["main", "island"])?;
    let scheduler = get_or_init_scheduler(&app, &state).await;
    let config = load_weather_config();
    let open_meteo_config = OpenMeteoConfig {
        latitude: config.latitude,
        longitude: config.longitude,
        timezone: config.timezone.clone(),
    };
    scheduler.refresh_weather_with_config(&open_meteo_config).await?;
    let weather_info = scheduler.get_weather_info();
    let state_str = match weather_info.wmo_state {
        WmoState::Morning => "morning",
        WmoState::Day => "day",
        WmoState::Evening => "evening",
        WmoState::Night => "night",
        WmoState::Rain => "rain",
    };

    let applied_items = apply_weather_profile_impl(&app, &state, state_str, &config).await?;
    Ok(ApplyWeatherResponse {
        success: true,
        state: state_str.to_string(),
        applied_items,
    })
}

#[cfg(test)]
mod tests {
    use super::{local_hour_from_iso, map_wmo_code, WmoState};

    #[test]
    fn parses_open_meteo_local_time() {
        assert_eq!(local_hour_from_iso("2026-11-15T10:45"), 10);
        assert_eq!(local_hour_from_iso("2026-11-15T23:05"), 23);
        assert_eq!(local_hour_from_iso("bad"), 12);
        assert_eq!(local_hour_from_iso("2026-11-15T99:00"), 12);
    }

    #[test]
    fn rain_code_wins_over_daylight() {
        assert_eq!(map_wmo_code(61, true, 12), WmoState::Rain);
        assert_eq!(map_wmo_code(95, false, 22), WmoState::Rain);
    }

    #[test]
    fn daylight_suppresses_night_fallback() {
        assert_eq!(map_wmo_code(0, true, 8), WmoState::Morning);
        assert_eq!(map_wmo_code(0, true, 14), WmoState::Day);
        assert_eq!(map_wmo_code(0, true, 18), WmoState::Evening);
        assert_eq!(map_wmo_code(0, true, 1), WmoState::Night);
        assert_eq!(map_wmo_code(0, false, 8), WmoState::Night);
    }

    #[test]
    fn deserializes_open_meteo_payload() {
        let json = r#"{
            "current_weather": {
                "time": "2026-11-15T10:45",
                "temperature": 25.7,
                "weathercode": 1,
                "is_day": 1
            }
        }"#;
        let parsed: super::OpenMeteoResponse = serde_json::from_str(json).unwrap();
        let current = parsed.current_weather.unwrap();
        assert_eq!(current.temperature, 25.7);
        assert_eq!(current.weather_code, 1);
        assert_eq!(current.is_day, 1);
    }
}
