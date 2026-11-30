//! Cài đặt chung của ứng dụng: hành vi nút đóng, khởi động cùng Windows (MSIX StartupTask),
//! mở thư mục dữ liệu/log, mở liên kết công khai (allow-list) và gỡ sạch dữ liệu người dùng.

use serde::{Deserialize, Serialize};
use std::path::{Path, PathBuf};
use std::sync::RwLock;
use std::time::Duration;
use tauri::menu::{Menu, MenuItem, PredefinedMenuItem};
use tauri::{AppHandle, Manager, WebviewWindow};
use windows::core::HSTRING;
use windows::ApplicationModel::{StartupTask, StartupTaskState};

use crate::commands::theme_schedule::ThemeSchedule;
use crate::commands::{app, mutation};
use crate::state::AppStateHandle;

/// Khớp `TaskId` trong `desktop:StartupTask` của AppxManifest (scripts/package-msix.ps1).
pub const STARTUP_TASK_ID: &str = "AuraDeskStartup";
const WIPE_CONFIRMATION: &str = "XOA_DU_LIEU";

// ===== Cài đặt chung =====

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(default)]
pub struct AppSettings {
    /// `true`: nút ✕ ẩn xuống khay hệ thống; `false`: thoát hẳn ứng dụng.
    pub close_to_tray: bool,
    /// Lịch Sáng/Tối + cặp theme.
    pub theme_schedule: ThemeSchedule,
    /// "system" | "vi" | "en" — dùng cho menu khay và hộp thoại native (giao diện web tự đọc từ localStorage).
    pub language: String,
}

impl Default for AppSettings {
    fn default() -> Self {
        Self { close_to_tray: true, theme_schedule: ThemeSchedule::default(), language: "system".into() }
    }
}

static SETTINGS: RwLock<Option<AppSettings>> = RwLock::new(None);

pub(super) fn data_dir() -> Option<PathBuf> {
    std::env::var("LOCALAPPDATA")
        .ok()
        .map(|local| PathBuf::from(local).join("AuraDesk"))
}

fn settings_path() -> Option<PathBuf> {
    data_dir().map(|d| d.join("app_settings.json"))
}

pub fn current_settings() -> AppSettings {
    if let Some(cached) = SETTINGS.read().unwrap_or_else(|e| e.into_inner()).clone() {
        return cached;
    }
    let loaded = settings_path()
        .and_then(|p| std::fs::read(p).ok())
        .and_then(|bytes| serde_json::from_slice::<AppSettings>(&bytes).ok())
        .unwrap_or_default();
    *SETTINGS.write().unwrap_or_else(|e| e.into_inner()) = Some(loaded.clone());
    loaded
}

pub fn persist_settings(settings: &AppSettings) -> Result<(), String> {
    let path = settings_path().ok_or("Không xác định được thư mục dữ liệu")?;
    if let Some(dir) = path.parent() {
        std::fs::create_dir_all(dir).map_err(|e| e.to_string())?;
    }
    let tmp = path.with_extension("json.tmp");
    let json = serde_json::to_vec_pretty(settings).map_err(|e| e.to_string())?;
    std::fs::write(&tmp, json).map_err(|e| e.to_string())?;
    std::fs::rename(&tmp, &path).map_err(|e| e.to_string())?;
    *SETTINGS.write().unwrap_or_else(|e| e.into_inner()) = Some(settings.clone());
    Ok(())
}

#[tauri::command]
pub fn settings_get() -> AppSettings {
    current_settings()
}

#[tauri::command]
pub async fn settings_save(
    window: WebviewWindow,
    app: AppHandle,
    settings: AppSettings,
) -> Result<AppSettings, String> {
    mutation::require_main_window(&window)?;
    settings.theme_schedule.validate()?;
    if !matches!(settings.language.as_str(), "system" | "vi" | "en") {
        return Err("Ngôn ngữ không hợp lệ".into());
    }
    let previous = current_settings();
    let language_changed = previous.language != settings.language;
    let schedule_changed = previous.theme_schedule != settings.theme_schedule;
    let saved = tokio::task::spawn_blocking(move || persist_settings(&settings).map(|_| settings))
        .await
        .map_err(|e| e.to_string())??;
    if language_changed {
        if let (Some(tray), Ok(menu)) = (app.tray_by_id(TRAY_ID), build_tray_menu(&app)) {
            let _ = tray.set_menu(Some(menu));
        }
    }
    if schedule_changed {
        use tauri::Manager;
        app.state::<crate::state::AppState>().schedule_changed.notify_one();
    }
    Ok(saved)
}

// ===== Ngôn ngữ cho phần native (menu khay, hộp thoại chọn file) =====

pub const TRAY_ID: &str = "main-tray";

/// Giao diện native dùng tiếng Anh? "system" → theo ngôn ngữ hiển thị của Windows (không phải tiếng Việt → Anh).
pub fn ui_is_english() -> bool {
    match current_settings().language.as_str() {
        "en" => true,
        "vi" => false,
        _ => {
            const LANG_VIETNAMESE: u16 = 0x2A;
            let lang_id = unsafe { windows::Win32::Globalization::GetUserDefaultUILanguage() };
            lang_id & 0x3FF != LANG_VIETNAMESE
        }
    }
}

/// Chọn chuỗi theo ngôn ngữ native hiện tại.
pub fn l(vi: &'static str, en: &'static str) -> &'static str {
    if ui_is_english() { en } else { vi }
}

pub fn build_tray_menu(app: &AppHandle) -> tauri::Result<Menu<tauri::Wry>> {
    let item = |id: &str, vi: &'static str, en: &'static str| MenuItem::with_id(app, id, l(vi, en), true, None::<&str>);
    Menu::with_items(app, &[
        &item("show", "Mở AuraDesk", "Open AuraDesk")?,
        &PredefinedMenuItem::separator(app)?,
        &item("light", "Giao diện Sáng (Light)", "Light mode")?,
        &item("dark", "Giao diện Tối (Dark)", "Dark mode")?,
        &item("undo", "Hoàn tác (Undo)", "Undo")?,
        &item("revert", "Khôi phục gốc (Panic Revert)", "Restore original (Panic Revert)")?,
        &PredefinedMenuItem::separator(app)?,
        &item("quit", "Thoát ứng dụng", "Quit")?,
    ])
}

// ===== Khởi động cùng Windows (MSIX StartupTask) =====

#[derive(Debug, Clone, Serialize)]
pub struct StartupStatus {
    /// `false` khi chạy ngoài MSIX (dev/unpackaged) — tính năng không khả dụng.
    pub supported: bool,
    pub enabled: bool,
    /// Người dùng hoặc chính sách đã tắt trong Windows Settings › Apps › Startup; app không được tự bật lại.
    pub locked_by_user: bool,
    pub locked_by_policy: bool,
}

impl StartupStatus {
    fn unsupported() -> Self {
        Self { supported: false, enabled: false, locked_by_user: false, locked_by_policy: false }
    }

    fn from_state(state: StartupTaskState) -> Self {
        Self {
            supported: true,
            enabled: state == StartupTaskState::Enabled || state == StartupTaskState::EnabledByPolicy,
            locked_by_user: state == StartupTaskState::DisabledByUser,
            locked_by_policy: state == StartupTaskState::DisabledByPolicy
                || state == StartupTaskState::EnabledByPolicy,
        }
    }
}

fn get_startup_task() -> windows::core::Result<StartupTask> {
    StartupTask::GetAsync(&HSTRING::from(STARTUP_TASK_ID))?.get()
}

#[tauri::command]
pub async fn startup_get_status() -> Result<StartupStatus, String> {
    tokio::task::spawn_blocking(|| match get_startup_task().and_then(|t| t.State()) {
        Ok(state) => StartupStatus::from_state(state),
        Err(_) => StartupStatus::unsupported(),
    })
    .await
    .map_err(|e| e.to_string())
}

#[tauri::command]
pub async fn startup_set_enabled(window: WebviewWindow, enabled: bool) -> Result<StartupStatus, String> {
    mutation::require_main_window(&window)?;
    tokio::task::spawn_blocking(move || {
        let Ok(task) = get_startup_task() else {
            return Ok(StartupStatus::unsupported());
        };
        let state = if enabled {
            task.RequestEnableAsync()
                .and_then(|op| op.get())
                .map_err(|e| format!("Không bật được khởi động cùng Windows: {}", e.code().0))?
        } else {
            task.Disable()
                .map_err(|e| format!("Không tắt được khởi động cùng Windows: {}", e.code().0))?;
            task.State().unwrap_or(StartupTaskState::Disabled)
        };
        Ok(StartupStatus::from_state(state))
    })
    .await
    .map_err(|e| e.to_string())?
}

/// Ứng dụng được Windows mở qua StartupTask (đăng nhập) → nên khởi động ẩn dưới khay.
pub fn launched_by_startup_task() -> bool {
    windows::ApplicationModel::AppInstance::GetActivatedEventArgs()
        .and_then(|args| args.Kind())
        .map(|kind| kind == windows::ApplicationModel::Activation::ActivationKind::StartupTask)
        .unwrap_or(false)
}

// ===== Thư mục & liên kết =====

/// Đường dẫn thật mà Explorer nhìn thấy. Trong MSIX, `%LOCALAPPDATA%` của app bị ảo hóa vào
/// `…\Packages\<PFN>\LocalCache\Local`, nên mở đường dẫn thường sẽ ra thư mục trống/không tồn tại.
fn explorer_visible_data_dir() -> Option<PathBuf> {
    let packaged = windows::Storage::ApplicationData::Current()
        .and_then(|d| d.LocalCacheFolder())
        .and_then(|f| f.Path())
        .ok()
        .map(|p| PathBuf::from(p.to_string()).join("Local").join("AuraDesk"));
    packaged.filter(|p| p.exists()).or_else(data_dir)
}

fn assets_dir() -> Option<PathBuf> {
    std::env::var("USERPROFILE")
        .ok()
        .map(|home| PathBuf::from(home).join(".auradesk"))
}

#[tauri::command]
pub async fn settings_open_folder(window: WebviewWindow, kind: String) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let dir = match kind.as_str() {
        "data" => explorer_visible_data_dir(),
        "logs" => explorer_visible_data_dir().map(|d| d.join("logs")),
        "assets" => assets_dir(),
        _ => return Err("Thư mục không hợp lệ".into()),
    }
    .ok_or("Không xác định được thư mục")?;
    if !dir.exists() {
        return Err("Thư mục chưa được tạo (chưa có dữ liệu).".into());
    }
    std::process::Command::new("explorer")
        .arg(&dir)
        .spawn()
        .map_err(|e| format!("Không mở được Explorer: {}", e))?;
    Ok(())
}

/// Chỉ mở các liên kết công khai đã biết trước (không nhận URL tùy ý từ WebView).
#[tauri::command]
pub fn settings_open_link(window: WebviewWindow, target: String) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let url = match target.as_str() {
        "store" => crate::commands::weather_met::CONTACT_URL,
        "store_review" => "ms-windows-store://review/?ProductId=9PCPZ64KV1ZZ",
        "startup_settings" => "ms-settings:startupapps",
        "met_terms" => "https://docs.api.met.no/doc/TermsOfService",
        "cc_by" => "https://creativecommons.org/licenses/by/4.0/",
        _ => return Err("Liên kết không hợp lệ".into()),
    };
    std::process::Command::new("explorer")
        .arg(url)
        .spawn()
        .map_err(|e| format!("Không mở được liên kết: {}", e))?;
    Ok(())
}

// ===== Gỡ sạch dữ liệu =====

#[derive(Debug, Serialize)]
pub struct WipeReport {
    pub reverted: bool,
    pub removed: Vec<String>,
    pub failed: Vec<String>,
}

/// Xóa nội dung thư mục dữ liệu, giữ lại `logs/` (đang mở) và mốc dùng thử `*.trial`
/// (gỡ dữ liệu không được dùng để reset 7 ngày dùng thử).
fn wipe_data_dir(dir: &Path, report: &mut WipeReport) {
    let Ok(entries) = std::fs::read_dir(dir) else { return };
    for entry in entries.flatten() {
        let path = entry.path();
        let name = entry.file_name().to_string_lossy().to_string();
        if name.eq_ignore_ascii_case("logs") || name.ends_with(".trial") {
            continue;
        }
        let result = if path.is_dir() {
            std::fs::remove_dir_all(&path)
        } else {
            std::fs::remove_file(&path)
        };
        match result {
            Ok(()) => report.removed.push(name),
            Err(e) => report.failed.push(format!("{name}: {e}")),
        }
    }
}

#[tauri::command]
pub async fn settings_wipe_user_data(
    window: WebviewWindow,
    app: AppHandle,
    state: AppStateHandle<'_>,
    confirmation: String,
) -> Result<WipeReport, String> {
    mutation::require_main_window(&window)?;
    if confirmation != WIPE_CONFIRMATION {
        return Err("Chuỗi xác nhận không khớp.".into());
    }

    // 1. Đưa Windows về Baseline trước — nếu thất bại thì dừng, không xóa bản sao lưu.
    let revert = app::panic_revert_internal(state.inner()).await?;
    if !revert.success {
        return Err(format!(
            "Chưa khôi phục được Windows về ban đầu, nên chưa xóa dữ liệu: {}",
            revert.failed_items.join("; ")
        ));
    }

    let handle = app.clone();
    let report = tokio::task::spawn_blocking(move || {
        handle.state::<super::omni_widgets::OmniWidgets>().stop();
        let mut report = WipeReport { reverted: true, removed: Vec::new(), failed: Vec::new() };
        if let Some(dir) = assets_dir().filter(|d| d.exists()) {
            match std::fs::remove_dir_all(&dir) {
                Ok(()) => report.removed.push(".auradesk".into()),
                Err(e) => report.failed.push(format!(".auradesk: {e}")),
            }
        }
        if let Some(dir) = data_dir() {
            wipe_data_dir(&dir, &mut report);
        }
        *SETTINGS.write().unwrap_or_else(|e| e.into_inner()) = None;
        report
    })
    .await
    .map_err(|e| e.to_string())?;

    tracing::info!("Đã gỡ dữ liệu người dùng: {:?}", report.removed);
    // Trạng thái trong bộ nhớ (backup engine, cache) không còn khớp với đĩa → thoát sau khi trả kết quả.
    let handle = app.clone();
    tauri::async_runtime::spawn(async move {
        tokio::time::sleep(Duration::from_millis(1500)).await;
        handle.exit(0);
    });
    Ok(report)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn wipe_keeps_logs_and_trial_marker() {
        let dir = std::env::temp_dir().join(format!("auradesk_wipe_test_{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(dir.join("logs")).unwrap();
        std::fs::create_dir_all(dir.join("Cache")).unwrap();
        std::fs::write(dir.join("logs").join("auradesk.log"), "x").unwrap();
        std::fs::write(dir.join("license_cache.trial"), "x").unwrap();
        std::fs::write(dir.join("backup_state.json"), "{}").unwrap();
        std::fs::write(dir.join("Cache").join("a.bin"), "x").unwrap();

        let mut report = WipeReport { reverted: true, removed: Vec::new(), failed: Vec::new() };
        wipe_data_dir(&dir, &mut report);

        assert!(dir.join("logs").join("auradesk.log").exists());
        assert!(dir.join("license_cache.trial").exists());
        assert!(!dir.join("backup_state.json").exists());
        assert!(!dir.join("Cache").exists());
        assert!(report.failed.is_empty());
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn settings_default_closes_to_tray_and_tolerates_missing_fields() {
        assert!(AppSettings::default().close_to_tray);
        let parsed: AppSettings = serde_json::from_str("{}").unwrap();
        assert!(parsed.close_to_tray);
    }
}
