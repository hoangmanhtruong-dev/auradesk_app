//! Lịch Sáng/Tối: tự đổi chế độ Windows theo giờ mặt trời mọc/lặn (tọa độ thành phố ở mục Thời tiết)
//! hoặc theo giờ cố định; tùy chọn áp dụng kèm một bộ phối riêng cho mỗi chế độ ("cặp theme").
//!
//! Nguyên tắc: chỉ đổi tại thời điểm chuyển (người dùng tự đổi tay giữa chừng sẽ được giữ nguyên
//! đến lần chuyển kế), hoãn khi đang chơi game/toàn màn hình, có thể tạm dừng một lần.

use aura_win32::theme::{get_app_theme, AppTheme};
use serde::{Deserialize, Serialize};
use std::time::{Duration, SystemTime};
use tauri::{AppHandle, Emitter, Manager};

use crate::commands::{automation::{self, ScheduleRule, Target}, settings, smart_context, sun, weather};
use crate::state::AppState;

pub const SCHEDULE_EVENT: &str = "auradesk://theme-schedule";
const TICK: Duration = Duration::from_secs(30);

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]
#[serde(rename_all = "lowercase")]
pub enum ScheduleMode {
    #[default]
    Off,
    Sun,
    Custom,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(default)]
pub struct ThemeSchedule {
    pub mode: ScheduleMode,
    /// "HH:MM" giờ địa phương (chế độ Custom).
    pub light_at: String,
    pub dark_at: String,
    /// Bộ phối áp dụng kèm khi chuyển sang Sáng / Tối (tùy chọn).
    pub light_collection: Option<String>,
    pub dark_collection: Option<String>,
    pub light_profile: Option<String>,
    pub dark_profile: Option<String>,
    /// Bỏ qua đúng một lần chuyển kế tiếp rồi tự tắt.
    pub pause_until_next: bool,
}

impl Default for ThemeSchedule {
    fn default() -> Self {
        Self {
            mode: ScheduleMode::Off,
            light_at: "06:30".into(),
            dark_at: "18:30".into(),
            light_collection: None,
            dark_collection: None,
            light_profile: None,
            dark_profile: None,
            pause_until_next: false,
        }
    }
}

pub fn parse_hhmm(value: &str) -> Option<u32> {
    let (h, m) = value.trim().split_once(':')?;
    let (h, m) = (h.parse::<u32>().ok()?, m.parse::<u32>().ok()?);
    (h < 24 && m < 60).then_some(h * 60 + m)
}

impl ThemeSchedule {
    pub fn validate(&self) -> Result<(), String> {
        if self.mode == ScheduleMode::Custom {
            let (light, dark) = (parse_hhmm(&self.light_at), parse_hhmm(&self.dark_at));
            match (light, dark) {
                (Some(l), Some(d)) if l != d => {}
                (Some(_), Some(_)) => return Err("Giờ chuyển Sáng và Tối phải khác nhau.".into()),
                _ => return Err("Giờ không hợp lệ (định dạng HH:MM).".into()),
            }
        }
        for id in [&self.light_collection, &self.dark_collection, &self.light_profile, &self.dark_profile].into_iter().flatten() {
            aura_win32::catalog::CatalogValidator::validate_safe_id(id, "Collection")
                .map_err(|e| e.to_string())?;
        }
        Ok(())
    }

    fn target_for(&self, theme: AppTheme) -> Target {
        let (profile, collection) = match theme {
            AppTheme::Light => (&self.light_profile, &self.light_collection),
            AppTheme::Dark => (&self.dark_profile, &self.dark_collection),
        };
        if let Some(id) = profile {
            Target::Profile(id.clone())
        } else if let Some(id) = collection {
            Target::Collection(id.clone())
        } else {
            Target::Mode
        }
    }
}

fn now_unix() -> i64 {
    SystemTime::now()
        .duration_since(SystemTime::UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs() as i64
}

fn local_minutes_now() -> u32 {
    let t = unsafe { windows::Win32::System::SystemInformation::GetLocalTime() };
    u32::from(t.wHour) * 60 + u32::from(t.wMinute)
}

/// Chế độ mong muốn tại thời điểm hiện tại; `None` khi lịch tắt.
pub fn desired_mode(schedule: &ThemeSchedule, lat: f64, lon: f64, now: i64, local_minutes: u32) -> Option<AppTheme> {
    match schedule.mode {
        ScheduleMode::Off => None,
        ScheduleMode::Sun => Some(if sun::is_daylight(lat, lon, now) { AppTheme::Light } else { AppTheme::Dark }),
        ScheduleMode::Custom => {
            let light = parse_hhmm(&schedule.light_at)?;
            let dark = parse_hhmm(&schedule.dark_at)?;
            let is_light = if light < dark {
                local_minutes >= light && local_minutes < dark
            } else {
                local_minutes >= light || local_minutes < dark
            };
            Some(if is_light { AppTheme::Light } else { AppTheme::Dark })
        }
    }
}

/// Thời điểm (Unix giây) và chế độ của lần chuyển kế tiếp.
pub fn next_transition(schedule: &ThemeSchedule, lat: f64, lon: f64, now: i64, local_minutes: u32) -> Option<(i64, AppTheme)> {
    match schedule.mode {
        ScheduleMode::Off => None,
        ScheduleMode::Custom => {
            let light = parse_hhmm(&schedule.light_at)?;
            let dark = parse_hhmm(&schedule.dark_at)?;
            let until = |target: u32| i64::from((target + 1440 - local_minutes) % 1440).max(1);
            let (to_light, to_dark) = (until(light), until(dark));
            Some(if to_light < to_dark {
                (now + to_light * 60, AppTheme::Light)
            } else {
                (now + to_dark * 60, AppTheme::Dark)
            })
        }
        ScheduleMode::Sun => {
            // Xét hôm nay rồi các ngày kế tiếp (vùng cực có thể không có lần chuyển trong nhiều ngày).
            for day in 0..3 {
                if let sun::SunDay::Normal { sunrise, sunset } = sun::sun_day(lat, lon, now + day * 86_400) {
                    if sunrise > now {
                        return Some((sunrise, AppTheme::Light));
                    }
                    if sunset > now {
                        return Some((sunset, AppTheme::Dark));
                    }
                }
            }
            None
        }
    }
}

fn mode_name(theme: AppTheme) -> &'static str {
    match theme {
        AppTheme::Light => "Light",
        AppTheme::Dark => "Dark",
    }
}

#[derive(Debug, Clone, Serialize)]
struct ScheduleEvent {
    mode: &'static str,
}

/// Vòng lặp nền; gọi một lần trong `setup`.
pub fn start(app: AppHandle) {
    tauri::async_runtime::spawn(async move {
        let mut last_target = None;
        let state = app.state::<AppState>();
        loop {
            tick(&app, &mut last_target).await;
            tokio::select! {
                _ = tokio::time::sleep(TICK) => {},
                _ = state.schedule_changed.notified() => {},
            }
        }
    });
}

async fn tick(app: &AppHandle, last_target: &mut Option<ScheduleRule>) {
    let mut app_settings = settings::current_settings();
    let schedule = app_settings.theme_schedule.clone();
    let weather_cfg = weather::load_weather_config();
    let Some(desired) = desired_mode(&schedule, weather_cfg.latitude, weather_cfg.longitude, now_unix(), local_minutes_now()) else {
        if last_target.take().is_some() {
            automation::cancel_schedule(app).await;
        }
        return;
    };
    let rule = ScheduleRule { mode: desired, target: schedule.target_for(desired) };
    if last_target.as_ref() == Some(&rule) {
        return;
    }
    // Hoãn khi đang toàn màn hình; giữ `last_target` để thử lại ở nhịp sau.
    if smart_context::game_mode_active() {
        return;
    }

    let is_initial = last_target.is_none();
    let is_transition = last_target.as_ref().is_some_and(|previous| previous.mode != desired);
    *last_target = Some(rule.clone());

    if is_transition && schedule.pause_until_next {
        app_settings.theme_schedule.pause_until_next = false;
        if let Err(err) = settings::persist_settings(&app_settings) {
            tracing::warn!("Không lưu được trạng thái tạm dừng lịch: {err}");
        }
        tracing::info!("Lịch Sáng/Tối: bỏ qua lần chuyển sang {} (đang tạm dừng)", mode_name(desired));
        automation::cancel_schedule(app).await;
        let _ = app.emit(SCHEDULE_EVENT, ScheduleEvent { mode: "paused" });
        return;
    }

    // Lần đầu (mở app / vừa bật lịch): chỉ đổi khi Windows đang khác chế độ mong muốn.
    if is_initial && rule.target == Target::Mode {
        let current = tokio::task::spawn_blocking(get_app_theme).await.ok().and_then(Result::ok);
        if current == Some(desired) {
            return;
        }
    }

    automation::schedule_changed(app, rule).await;
    let _ = app.emit(SCHEDULE_EVENT, ScheduleEvent { mode: mode_name(desired) });
}

#[derive(Debug, Clone, Serialize)]
pub struct ScheduleStatus {
    pub desired: Option<&'static str>,
    pub next_change_at: Option<i64>,
    pub next_mode: Option<&'static str>,
    pub sunrise: Option<i64>,
    pub sunset: Option<i64>,
}

#[tauri::command]
pub fn theme_schedule_status() -> ScheduleStatus {
    let schedule = settings::current_settings().theme_schedule;
    let cfg = weather::load_weather_config();
    let (now, minutes) = (now_unix(), local_minutes_now());
    let next = next_transition(&schedule, cfg.latitude, cfg.longitude, now, minutes);
    let (sunrise, sunset) = match sun::sun_day(cfg.latitude, cfg.longitude, now) {
        sun::SunDay::Normal { sunrise, sunset } => (Some(sunrise), Some(sunset)),
        _ => (None, None),
    };
    ScheduleStatus {
        desired: desired_mode(&schedule, cfg.latitude, cfg.longitude, now, minutes).map(mode_name),
        next_change_at: next.map(|(t, _)| t),
        next_mode: next.map(|(_, m)| mode_name(m)),
        sunrise,
        sunset,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn custom(light: &str, dark: &str) -> ThemeSchedule {
        ThemeSchedule { mode: ScheduleMode::Custom, light_at: light.into(), dark_at: dark.into(), ..Default::default() }
    }

    #[test]
    fn custom_window_including_overnight() {
        let day = custom("07:00", "19:00");
        assert_eq!(desired_mode(&day, 0.0, 0.0, 0, 6 * 60 + 59), Some(AppTheme::Dark));
        assert_eq!(desired_mode(&day, 0.0, 0.0, 0, 7 * 60), Some(AppTheme::Light));
        assert_eq!(desired_mode(&day, 0.0, 0.0, 0, 19 * 60), Some(AppTheme::Dark));
        // Sáng từ 22:00 tới 06:00 (người làm ca đêm).
        let night_owl = custom("22:00", "06:00");
        assert_eq!(desired_mode(&night_owl, 0.0, 0.0, 0, 23 * 60), Some(AppTheme::Light));
        assert_eq!(desired_mode(&night_owl, 0.0, 0.0, 0, 12 * 60), Some(AppTheme::Dark));
    }

    #[test]
    fn next_custom_transition() {
        let s = custom("07:00", "19:00");
        assert_eq!(next_transition(&s, 0.0, 0.0, 1_000, 18 * 60), Some((1_000 + 3600, AppTheme::Dark)));
        assert_eq!(next_transition(&s, 0.0, 0.0, 1_000, 20 * 60), Some((1_000 + 11 * 3600, AppTheme::Light)));
    }

    #[test]
    fn sun_schedule_in_hanoi() {
        let s = ThemeSchedule { mode: ScheduleMode::Sun, ..Default::default() };
        let noon = 1_795_410_000; // 2026-11-23 12:00 giờ Hà Nội
        assert_eq!(desired_mode(&s, 21.0285, 105.8542, noon, 0), Some(AppTheme::Light));
        let (at, mode) = next_transition(&s, 21.0285, 105.8542, noon, 0).unwrap();
        assert_eq!(mode, AppTheme::Dark);
        assert!((4 * 3600..6 * 3600).contains(&(at - noon)), "sunset ~17:14");
    }

    #[test]
    fn validation() {
        assert!(custom("07:00", "19:00").validate().is_ok());
        assert!(custom("07:00", "07:00").validate().is_err());
        assert!(custom("25:00", "19:00").validate().is_err());
        let bad = ThemeSchedule { light_collection: Some("../x".into()), ..Default::default() };
        assert!(bad.validate().is_err());
        assert_eq!(serde_json::from_str::<ThemeSchedule>("{}").unwrap().mode, ScheduleMode::Off);
    }
}
