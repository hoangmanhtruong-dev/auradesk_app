use serde::{Deserialize, Serialize};
use std::fs::{create_dir_all, File};
use std::io::{Read, Write};
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Mutex, OnceLock};
use tauri::{
    AppHandle, Emitter, LogicalPosition, Manager, Position, WebviewUrl, WebviewWindow,
    WebviewWindowBuilder,
};
use windows::Win32::Foundation::HWND;
use windows::Win32::UI::WindowsAndMessaging::{
    SetWindowPos, ShowWindow, HWND_BOTTOM, SWP_NOACTIVATE, SWP_NOMOVE, SWP_NOSIZE, SW_HIDE, SW_SHOWNOACTIVATE,
};

use crate::{commands::mutation, state::AppStateHandle};
use aura_win32::coordinator::TransactionState;

const WIDGETS_LABEL: &str = "desktop-widgets";
const WIDGETS_WIDTH: f64 = 340.0;
const WIDGETS_HEIGHT: f64 = 540.0;
const ALLOWED_WIDGET_WINDOWS: &[&str] = &["main", WIDGETS_LABEL];
static TEMP_COUNTER: AtomicU64 = AtomicU64::new(0);
static WIDGETS_CONFIG_LOCK: OnceLock<Mutex<()>> = OnceLock::new();

fn config_lock() -> &'static Mutex<()> {
    WIDGETS_CONFIG_LOCK.get_or_init(|| Mutex::new(()))
}

#[derive(Debug, Clone, Serialize, Deserialize, PartialEq)]
pub struct BentoWidgetsConfig {
    pub is_enabled: bool,
    pub flipclock_enabled: bool,
    pub weather_enabled: bool,
    pub quick_note_enabled: bool,
    pub pomodoro_enabled: bool,
    pub quick_note_text: String,
    pub opacity: f32,
}

impl Default for BentoWidgetsConfig {
    fn default() -> Self {
        Self {
            is_enabled: false,
            flipclock_enabled: true,
            weather_enabled: true,
            quick_note_enabled: true,
            pomodoro_enabled: true,
            quick_note_text: "Ghi chú nhanh trên Desktop AuraDesk...".to_string(),
            opacity: 0.95,
        }
    }
}

fn sanitize_config(mut cfg: BentoWidgetsConfig) -> BentoWidgetsConfig {
    if !cfg.opacity.is_finite() {
        cfg.opacity = 0.95;
    } else {
        cfg.opacity = cfg.opacity.clamp(0.2, 1.0);
    }
    cfg
}

fn get_config_path() -> PathBuf {
    let local = std::env::var("LOCALAPPDATA").unwrap_or_else(|_| r"C:\ProgramData".to_string());
    PathBuf::from(local).join("AuraDesk").join("widgets_config.json")
}

fn load_config_from_path_unlocked(path: &Path) -> BentoWidgetsConfig {
    if path.exists() {
        if let Ok(mut file) = File::open(path) {
            let mut content = String::new();
            if file.read_to_string(&mut content).is_ok() {
                if let Ok(cfg) = serde_json::from_str::<BentoWidgetsConfig>(&content) {
                    return sanitize_config(cfg);
                }
            }
        }
    }
    BentoWidgetsConfig::default()
}

fn load_config_from_path(path: &Path) -> BentoWidgetsConfig {
    let _guard = config_lock().lock().unwrap_or_else(|e| e.into_inner());
    load_config_from_path_unlocked(path)
}

pub fn load_config() -> BentoWidgetsConfig {
    load_config_from_path(&get_config_path())
}

fn save_config_to_path_unlocked(path: &Path, cfg: &BentoWidgetsConfig) -> Result<(), String> {
    if let Some(parent) = path.parent() {
        create_dir_all(parent)
            .map_err(|e| format!("Không tạo được thư mục cấu hình widget: {:?}", e))?;
    }
    let sanitized = sanitize_config(cfg.clone());
    let json = serde_json::to_string_pretty(&sanitized)
        .map_err(|e| format!("Lỗi serialize cấu hình widget: {:?}", e))?;

    let file_name = path
        .file_name()
        .and_then(|n| n.to_str())
        .unwrap_or("widgets_config.json");
    let seq = TEMP_COUNTER.fetch_add(1, Ordering::Relaxed);
    let tmp_path = path.with_file_name(format!(
        "{}.{}.{}.tmp",
        file_name,
        std::process::id(),
        seq
    ));

    {
        let mut file = File::create(&tmp_path)
            .map_err(|e| format!("Không tạo được tệp tạm cấu hình widget: {:?}", e))?;
        if let Err(e) = file.write_all(json.as_bytes()).and_then(|_| file.sync_all()) {
            let _ = std::fs::remove_file(&tmp_path);
            return Err(format!("Không ghi được tệp tạm cấu hình widget: {:?}", e));
        }
    }

    // Trên Windows, std::fs::rename gọi MoveFileExW(MOVEFILE_REPLACE_EXISTING) thay thế nguyên tử
    // không cần xóa tệp đích trước; thử lại ngắn nếu AV/indexer khóa thoáng qua.
    let mut last_err = None;
    for attempt in 0..5 {
        match std::fs::rename(&tmp_path, path) {
            Ok(()) => return Ok(()),
            Err(e) => {
                last_err = Some(e);
                if attempt < 4 {
                    std::thread::sleep(std::time::Duration::from_millis(15));
                }
            }
        }
    }

    let _ = std::fs::remove_file(&tmp_path);
    Err(format!(
        "Không thay thế nguyên tử được tệp cấu hình widget: {:?}",
        last_err
    ))
}

fn save_config_to_path(path: &Path, cfg: &BentoWidgetsConfig) -> Result<(), String> {
    let _guard = config_lock().lock().unwrap_or_else(|e| e.into_inner());
    save_config_to_path_unlocked(path, cfg)
}

pub fn save_config_to_disk(cfg: &BentoWidgetsConfig) -> Result<(), String> {
    save_config_to_path(&get_config_path(), cfg)
}

/// Cập nhật cờ `is_enabled` trên đĩa trong cùng một critical section tránh race read-modify-write.
fn update_enabled_flag_on_disk(enable: bool) -> Result<BentoWidgetsConfig, String> {
    let _guard = config_lock().lock().unwrap_or_else(|e| e.into_inner());
    let path = get_config_path();
    let mut cfg = load_config_from_path_unlocked(&path);
    cfg.is_enabled = enable;
    save_config_to_path_unlocked(&path, &cfg)?;
    Ok(cfg)
}

/// Đồng bộ trạng thái khi cửa sổ `desktop-widgets` bị đóng từ bên ngoài (Alt+F4 / OS close).
pub fn handle_widgets_window_closed(app: &AppHandle) {
    let _ = app.emit(
        "auradesk://widgets-active-changed",
        serde_json::json!({ "active": false }),
    );
    let app_handle = app.clone();
    tauri::async_runtime::spawn(async move {
        if let Ok(Ok(updated)) =
            tokio::task::spawn_blocking(|| update_enabled_flag_on_disk(false)).await
        {
            let _ = app_handle.emit("auradesk://widgets-config-updated", &updated);
        }
    });
}

fn position_top_right(window: &tauri::WebviewWindow) {
    if let Ok(Some(monitor)) = window.primary_monitor() {
        let scale = monitor.scale_factor();
        let screen_w = (monitor.size().width as f64) / scale;
        let x = (screen_w - WIDGETS_WIDTH - 24.0).max(20.0);
        let y = 60.0;
        let _ = window.set_position(Position::Logical(LogicalPosition { x, y }));
    }
}

fn pin_window_to_desktop_bottom(window: &tauri::WebviewWindow) {
    if let Ok(hwnd) = window.hwnd() {
        unsafe {
            let _ = SetWindowPos(
                HWND(hwnd.0 as isize),
                HWND_BOTTOM,
                0,
                0,
                0,
                0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE,
            );
        }
    }
}

pub(crate) fn set_visibility(window: &WebviewWindow, visible: bool) -> Result<(), String> {
    let hwnd = window.hwnd().map_err(|e| e.to_string())?;
    let command = if visible { SW_SHOWNOACTIVATE } else { SW_HIDE };
    unsafe { let _ = ShowWindow(HWND(hwnd.0 as isize), command); }
    Ok(())
}

#[tauri::command]
pub async fn widgets_toggle_desktop_layer(
    window: WebviewWindow,
    app: AppHandle,
    enable: bool,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_WIDGET_WINDOWS)?;
    let _guard = state.coordinator.acquire(TransactionState::Applying).map_err(|e| e.to_string())?;

    let updated_cfg = tokio::task::spawn_blocking(move || update_enabled_flag_on_disk(enable))
        .await
        .map_err(|e| format!("Lỗi luồng lưu trạng thái widget: {}", e))??;

    set_layer(&app, updated_cfg)
}

pub(crate) fn set_layer(app: &AppHandle, config: BentoWidgetsConfig) -> Result<bool, String> {
    let active = if config.is_enabled {
        let widget_window = if let Some(w) = app.get_webview_window(WIDGETS_LABEL) {
            w
        } else {
            let builder = WebviewWindowBuilder::new(
                app,
                WIDGETS_LABEL,
                WebviewUrl::App("index.html#desktop-widgets".into()),
            )
            .title("AuraDesk Desktop Bento")
            .transparent(true)
            .decorations(false)
            .always_on_bottom(true)
            .visible(false)
            .focused(false)
            .skip_taskbar(true)
            .resizable(false)
            .inner_size(WIDGETS_WIDTH, WIDGETS_HEIGHT);

            builder
                .build()
                .map_err(|e| format!("Không tạo được cửa sổ Desktop Widgets: {:?}", e))?
        };

        position_top_right(&widget_window);
        pin_window_to_desktop_bottom(&widget_window);
        set_visibility(&widget_window, true)?;
        true
    } else {
        if let Some(widget_window) = app.get_webview_window(WIDGETS_LABEL) {
            set_visibility(&widget_window, false)?;
        }
        false
    };

    let _ = app.emit("auradesk://widgets-config-updated", &config);
    let _ = app.emit(
        "auradesk://widgets-active-changed",
        serde_json::json!({ "active": active }),
    );
    Ok(active)
}

#[tauri::command]
pub async fn widgets_is_active(window: WebviewWindow, app: AppHandle) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_WIDGET_WINDOWS)?;
    if let Some(widget_window) = app.get_webview_window(WIDGETS_LABEL) {
        widget_window.is_visible().map_err(|e| e.to_string())
    } else {
        Ok(false)
    }
}

#[tauri::command]
pub async fn widgets_pin_to_bottom(window: WebviewWindow, app: AppHandle) -> Result<(), String> {
    mutation::require_window(&window, ALLOWED_WIDGET_WINDOWS)?;
    if let Some(widget_window) = app.get_webview_window(WIDGETS_LABEL) {
        pin_window_to_desktop_bottom(&widget_window);
    }
    Ok(())
}

#[tauri::command]
pub async fn widgets_get_config(window: WebviewWindow) -> Result<BentoWidgetsConfig, String> {
    mutation::require_window(&window, ALLOWED_WIDGET_WINDOWS)?;
    tokio::task::spawn_blocking(load_config)
        .await
        .map_err(|e| format!("Lỗi luồng đọc cấu hình widget: {}", e))
}

#[tauri::command]
pub async fn widgets_save_config(
    window: WebviewWindow,
    app: AppHandle,
    config: BentoWidgetsConfig,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_window(&window, ALLOWED_WIDGET_WINDOWS)?;
    let _guard = state.coordinator.acquire(TransactionState::Applying).map_err(|e| e.to_string())?;
    let sanitized = sanitize_config(config);
    let to_save = sanitized.clone();
    tokio::task::spawn_blocking(move || save_config_to_disk(&to_save))
        .await
        .map_err(|e| format!("Lỗi luồng lưu cấu hình widget: {}", e))??;

    // Phát sự kiện đồng bộ thời gian thực tới cửa sổ `desktop-widgets` và `main`
    let _ = app.emit("auradesk://widgets-config-updated", &sanitized);
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_default_widgets_config() {
        let cfg = BentoWidgetsConfig::default();
        assert!(cfg.flipclock_enabled);
        assert!(cfg.weather_enabled);
        assert!(cfg.quick_note_enabled);
        assert_eq!(cfg.opacity, 0.95);
    }

    #[test]
    fn test_sanitize_config_clamps_opacity() {
        let mut cfg = BentoWidgetsConfig::default();
        cfg.opacity = f32::NAN;
        assert_eq!(sanitize_config(cfg.clone()).opacity, 0.95);

        cfg.opacity = f32::INFINITY;
        assert_eq!(sanitize_config(cfg.clone()).opacity, 0.95);

        cfg.opacity = 0.0;
        assert_eq!(sanitize_config(cfg.clone()).opacity, 0.2);

        cfg.opacity = 1.8;
        assert_eq!(sanitize_config(cfg).opacity, 1.0);
    }

    #[test]
    fn test_atomic_save_and_load_widgets_config() {
        let dir = std::env::temp_dir().join(format!(
            "auradesk_widgets_test_{}",
            std::process::id()
        ));
        let _ = std::fs::remove_dir_all(&dir);
        let path = dir.join("widgets_config.json");

        let mut cfg = BentoWidgetsConfig::default();
        cfg.flipclock_enabled = false;
        cfg.quick_note_text = "Ghi chú tiếng Việt kiểm thử".to_string();
        cfg.opacity = 0.8;

        save_config_to_path(&path, &cfg).expect("first atomic save should succeed");
        let loaded = load_config_from_path(&path);
        assert_eq!(loaded, cfg);

        // Overwrite atomically and ensure no leftover .tmp files
        cfg.weather_enabled = false;
        cfg.quick_note_text = "Cập nhật lần 2".to_string();
        save_config_to_path(&path, &cfg).expect("second atomic save should succeed");
        let loaded2 = load_config_from_path(&path);
        assert_eq!(loaded2, cfg);

        let leftover_tmps: Vec<_> = std::fs::read_dir(&dir)
            .unwrap()
            .filter_map(|e| e.ok())
            .filter(|e| e.file_name().to_string_lossy().ends_with(".tmp"))
            .collect();
        assert!(leftover_tmps.is_empty(), "No .tmp files should remain");

        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn test_concurrent_atomic_saves_never_corrupt_or_fail() {
        let dir = std::env::temp_dir().join(format!(
            "auradesk_widgets_concurrent_test_{}",
            std::process::id()
        ));
        let _ = std::fs::remove_dir_all(&dir);
        let path = dir.join("widgets_config.json");

        let handles: Vec<_> = (0..8)
            .map(|i| {
                let p = path.clone();
                std::thread::spawn(move || {
                    for j in 0..5 {
                        let mut cfg = BentoWidgetsConfig::default();
                        cfg.quick_note_text = format!("thread-{}-iter-{}", i, j);
                        cfg.opacity = 0.5 + ((i as f32) * 0.05);
                        save_config_to_path(&p, &cfg).expect("concurrent atomic save must succeed");
                        let read_back = load_config_from_path(&p);
                        assert!(read_back.quick_note_text.starts_with("thread-"));
                    }
                })
            })
            .collect();

        for h in handles {
            h.join().expect("worker thread panicked");
        }

        let leftover_tmps: Vec<_> = std::fs::read_dir(&dir)
            .unwrap()
            .filter_map(|e| e.ok())
            .filter(|e| e.file_name().to_string_lossy().ends_with(".tmp"))
            .collect();
        assert!(leftover_tmps.is_empty(), "No .tmp files should remain after concurrent saves");

        let _ = std::fs::remove_dir_all(&dir);
    }
}
