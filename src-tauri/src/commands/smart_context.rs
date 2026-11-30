use aura_win32::registry::{open_hkcu_key, set_registry_dword};
use aura_win32::theme::send_setting_change;
use serde::{Deserialize, Serialize};
use std::fs::{create_dir_all, File};
use std::io::{Read, Write};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex, OnceLock};
use tauri::{AppHandle, Emitter, Manager};
use windows::Win32::Foundation::{CloseHandle, HMODULE, HWND, RECT};
use windows::Win32::Graphics::Gdi::{
    GetMonitorInfoW, MonitorFromWindow, MONITORINFO, MONITOR_DEFAULTTONEAREST,
};
use windows::Win32::System::SystemInformation::GetTickCount;
use windows::Win32::System::Threading::{
    OpenProcess, QueryFullProcessImageNameW, PROCESS_NAME_FORMAT, PROCESS_QUERY_LIMITED_INFORMATION,
};
use windows::Win32::UI::Accessibility::{SetWinEventHook, UnhookWinEvent, HWINEVENTHOOK};
use windows::Win32::UI::Input::KeyboardAndMouse::{GetLastInputInfo, LASTINPUTINFO};
use windows::Win32::UI::WindowsAndMessaging::{
    DispatchMessageW, GetClassNameW, GetMessageW, GetWindowRect, GetWindowThreadProcessId,
    IsWindow, IsWindowVisible, TranslateMessage, EVENT_SYSTEM_FOREGROUND, MSG,
    WINEVENT_OUTOFCONTEXT,
};

use crate::commands::{automation::{self, AppRule, Target}, mutation};
use windows::Win32::UI::WindowsAndMessaging::GetForegroundWindow;
use crate::state::AppStateHandle;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AppProfileRule {
    pub id: String,
    pub name: String,
    pub exe_patterns: Vec<String>,
    pub theme_id: String,
    #[serde(default)]
    pub profile_id: Option<String>,
    pub is_enabled: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SmartContextConfig {
    pub app_profiles_enabled: bool,
    pub game_mode_enabled: bool,
    pub oled_care_enabled: bool,
    pub oled_idle_minutes: u32,
    pub rules: Vec<AppProfileRule>,
}

impl Default for SmartContextConfig {
    fn default() -> Self {
        // Quyền riêng tư: mọi tính năng đọc ứng dụng foreground đều tắt cho đến khi người dùng tự bật.
        Self {
            app_profiles_enabled: false,
            game_mode_enabled: false,
            oled_care_enabled: false,
            oled_idle_minutes: 5,
            rules: vec![
                AppProfileRule {
                    id: "coding".into(),
                    name: "Lập trình & Terminal (Obsidian / Matrix)".into(),
                    exe_patterns: vec![
                        "code.exe".into(),
                        "cursor.exe".into(),
                        "windowsterminal.exe".into(),
                        "powershell.exe".into(),
                        "cmd.exe".into(),
                        "devenv.exe".into(),
                        "idea64.exe".into(),
                    ],
                    theme_id: "obsidian-moon".into(),
                    profile_id: None,
                    is_enabled: true,
                },
                AppProfileRule {
                    id: "office".into(),
                    name: "Văn phòng & Soạn thảo (Minimalist Paper)".into(),
                    exe_patterns: vec![
                        "winword.exe".into(),
                        "excel.exe".into(),
                        "powerpnt.exe".into(),
                        "notion.exe".into(),
                        "acrobat.exe".into(),
                        "foxitreader.exe".into(),
                    ],
                    theme_id: "minimalist-paper".into(),
                    profile_id: None,
                    is_enabled: true,
                },
                AppProfileRule {
                    id: "chill".into(),
                    name: "Thư giãn & Lo-Fi (Lo-Fi Sunset)".into(),
                    exe_patterns: vec![
                        "spotify.exe".into(),
                        "chrome.exe".into(),
                        "msedge.exe".into(),
                        "firefox.exe".into(),
                    ],
                    theme_id: "lofi-sunset".into(),
                    profile_id: None,
                    is_enabled: false,
                },
            ],
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SmartContextStatus {
    pub current_foreground_exe: String,
    pub active_profile_id: Option<String>,
    pub is_game_mode: bool,
    pub is_oled_hidden: bool,
    pub idle_seconds: u32,
}

#[allow(dead_code)]
pub struct SmartContextManager {
    pub config: SmartContextConfig,
    pub baseline_theme_id: Option<String>,
    pub active_profile_id: Option<String>,
    pub is_game_mode: bool,
    pub island_hidden_by_game_mode: bool,
    pub is_oled_hidden: bool,
    pub current_exe: String,
}

/// Xóa cờ tự khôi phục Floating Island khi người dùng chủ động bật/tắt Island thủ công.
pub fn clear_island_game_mode_restore() {
    if let Some(mgr) = MANAGER.get() {
        let mut m = mgr.lock().unwrap_or_else(|e| e.into_inner());
        m.island_hidden_by_game_mode = false;
    }
}

static MANAGER: OnceLock<Arc<Mutex<SmartContextManager>>> = OnceLock::new();

/// Đang ở chế độ toàn màn hình (game/video) — các tác vụ tự động nên hoãn để tránh giật hình.
pub fn game_mode_active() -> bool {
    MANAGER
        .get()
        .map(|m| m.lock().unwrap_or_else(|e| e.into_inner()).is_game_mode)
        .unwrap_or(false)
}
static EVENT_TX: OnceLock<tokio::sync::mpsc::UnboundedSender<HWND>> = OnceLock::new();

fn get_config_path() -> PathBuf {
    let local = std::env::var("LOCALAPPDATA").unwrap_or_else(|_| r"C:\ProgramData".to_string());
    PathBuf::from(local).join("AuraDesk").join("smart_context_config.json")
}

pub fn load_config() -> SmartContextConfig {
    let path = get_config_path();
    if path.exists() {
        if let Ok(mut file) = File::open(&path) {
            let mut content = String::new();
            if file.read_to_string(&mut content).is_ok() {
                if let Ok(cfg) = serde_json::from_str(&content) {
                    return cfg;
                }
            }
        }
    }
    SmartContextConfig::default()
}

pub fn save_config_to_disk(cfg: &SmartContextConfig) -> Result<(), String> {
    let path = get_config_path();
    if let Some(parent) = path.parent() {
        let _ = create_dir_all(parent);
    }
    let json = serde_json::to_string_pretty(cfg)
        .map_err(|e| format!("Lỗi serialize cấu hình: {:?}", e))?;
    let mut file = File::create(&path)
        .map_err(|e| format!("Không tạo được tệp cấu hình: {:?}", e))?;
    file.write_all(json.as_bytes())
        .map_err(|e| format!("Không ghi được tệp cấu hình: {:?}", e))?;
    Ok(())
}

/// Lấy tên file tiến trình thực thi từ HWND
pub fn get_process_name_from_hwnd(hwnd: HWND) -> Option<String> {
    unsafe {
        let mut pid = 0u32;
        GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == 0 {
            return None;
        }

        let process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid).ok()?;
        let mut buf = [0u16; 1024];
        let mut size = buf.len() as u32;
        let success = QueryFullProcessImageNameW(
            process,
            PROCESS_NAME_FORMAT(0),
            windows::core::PWSTR(buf.as_mut_ptr()),
            &mut size,
        );
        let _ = CloseHandle(process);

        if success.is_ok() && size > 0 {
            let full_path = String::from_utf16_lossy(&buf[..size as usize]);
            let exe = Path::new(&full_path)
                .file_name()
                .and_then(|n| n.to_str())
                .map(|s| s.to_lowercase())
                .unwrap_or(full_path);
            Some(exe)
        } else {
            None
        }
    }
}

/// Kiểm tra xem cửa sổ có đang ở chế độ Fullscreen (Chơi game / Xem phim) không
pub fn is_window_fullscreen(hwnd: HWND) -> bool {
    unsafe {
        if hwnd.0 == 0 || !IsWindow(hwnd).as_bool() || !IsWindowVisible(hwnd).as_bool() {
            return false;
        }

        // Bỏ qua nếu là Desktop hoặc Taskbar
        let mut class_name = [0u16; 256];
        let len = GetClassNameW(hwnd, &mut class_name);
        if len > 0 {
            let name = String::from_utf16_lossy(&class_name[..len as usize]);
            if name == "Progman" || name == "WorkerW" || name.starts_with("Shell_") {
                return false;
            }
        }

        let mut rect = RECT::default();
        if GetWindowRect(hwnd, &mut rect).is_err() {
            return false;
        }

        let monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        let mut mi = MONITORINFO {
            cbSize: std::mem::size_of::<MONITORINFO>() as u32,
            ..Default::default()
        };

        if GetMonitorInfoW(monitor, &mut mi).as_bool() {
            rect.left <= mi.rcMonitor.left
                && rect.top <= mi.rcMonitor.top
                && rect.right >= mi.rcMonitor.right
                && rect.bottom >= mi.rcMonitor.bottom
        } else {
            false
        }
    }
}

/// Lấy số giây người dùng không thao tác chuột/phím (dùng wrapping_sub tránh lỗi tràn 49.7 ngày của GetTickCount)
pub fn get_system_idle_seconds() -> u32 {
    unsafe {
        let mut lii = LASTINPUTINFO {
            cbSize: std::mem::size_of::<LASTINPUTINFO>() as u32,
            dwTime: 0,
        };
        if GetLastInputInfo(&mut lii).as_bool() {
            let now = GetTickCount();
            now.wrapping_sub(lii.dwTime) / 1000
        } else {
            0
        }
    }
}

/// Ẩn/hiện Desktop Icons thông qua Registry HKCU an toàn
pub fn set_desktop_icons_hidden(hidden: bool) -> Result<(), String> {
    let key = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
        true,
    )
    .map_err(|e| format!("Không mở được registry Explorer Advanced: {:?}", e))?;

    let val = if hidden { 1u32 } else { 0u32 };
    set_registry_dword(&key, "HideIcons", val)
        .map_err(|e| format!("Không ghi được HideIcons: {:?}", e))?;

    send_setting_change("ShellState");
    Ok(())
}

/// WinEvent hook callback nhận sự kiện chuyển cửa sổ
unsafe extern "system" fn win_event_callback(
    _h_hook: HWINEVENTHOOK,
    event: u32,
    hwnd: HWND,
    _id_object: i32,
    _id_child: i32,
    _id_event_thread: u32,
    _dwms_event_time: u32,
) {
    if event == EVENT_SYSTEM_FOREGROUND && hwnd.0 != 0 {
        if let Some(tx) = EVENT_TX.get() {
            let _ = tx.send(hwnd);
        }
    }
}

/// Khởi chạy luồng giám sát WinEventHook và Idle Timer
pub fn init_smart_context_subsystem(app: AppHandle) {
    let cfg = load_config();
    let mgr = Arc::new(Mutex::new(SmartContextManager {
        config: cfg,
        baseline_theme_id: None,
        active_profile_id: None,
        is_game_mode: false,
        island_hidden_by_game_mode: false,
        is_oled_hidden: false,
        current_exe: "explorer.exe".to_string(),
    }));

    let _ = MANAGER.set(mgr.clone());

    let (tx, mut rx) = tokio::sync::mpsc::unbounded_channel::<HWND>();
    let _ = EVENT_TX.set(tx.clone());
    let _ = tx.send(unsafe { GetForegroundWindow() });

    // Luồng 1: Chạy vòng lặp WinEventHook (0% CPU khi làm việc trong app)
    std::thread::spawn(move || unsafe {
        let hook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND,
            EVENT_SYSTEM_FOREGROUND,
            HMODULE::default(),
            Some(win_event_callback),
            0,
            0,
            WINEVENT_OUTOFCONTEXT,
        );

        if hook.is_invalid() {
            tracing::warn!("SetWinEventHook trả về handle không hợp lệ; tạm dừng giám sát cửa sổ nền");
            return;
        }

        let mut msg = MSG::default();
        // GetMessageW trả về -1 khi lỗi; kiểm tra `.0 > 0` để tránh vòng lặp vô hạn 100% CPU
        while GetMessageW(&mut msg, HWND::default(), 0, 0).0 > 0 {
            let _ = TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }

        let _ = UnhookWinEvent(hook);
    });

    // Luồng 2: Xử lý sự kiện chuyển ứng dụng & Game Mode
    let app_handle = app.clone();
    let mgr_for_events = mgr.clone();
    tauri::async_runtime::spawn(async move {
        while rx.recv().await.is_some() {
            // Theme changes and widget windows can produce extra foreground notifications.
            // Use the current foreground window after the burst rather than replaying stale HWNDs.
            tokio::time::sleep(tokio::time::Duration::from_millis(120)).await;
            while rx.try_recv().is_ok() {}
            let hwnd = unsafe { GetForegroundWindow() };
            let (game_mode_enabled, app_profiles_enabled, rules) = {
                let m = mgr_for_events.lock().unwrap_or_else(|e| e.into_inner());
                (
                    m.config.game_mode_enabled,
                    m.config.app_profiles_enabled,
                    m.config.rules.clone(),
                )
            };
            // Cả hai tính năng tắt → không mở tiến trình, không đọc tên ứng dụng.
            if !game_mode_enabled && !app_profiles_enabled {
                continue;
            }

            let exe_name = get_process_name_from_hwnd(hwnd).unwrap_or_default();
            if exe_name.is_empty()
                || exe_name == "auradesk-backend.exe"
                || exe_name == "auradesk.exe"
                || exe_name == "omniwidget.app.exe"
            {
                continue;
            }

            let is_fullscreen = is_window_fullscreen(hwnd);

            // 1. Kiểm tra Game Mode (Fullscreen Freeze)
            if game_mode_enabled {
                let transition = {
                    let mut m = mgr_for_events.lock().unwrap_or_else(|e| e.into_inner());
                    if is_fullscreen && !m.is_game_mode {
                        m.is_game_mode = true;
                        let was_visible = app_handle
                            .get_webview_window("island")
                            .and_then(|w| w.is_visible().ok())
                            .unwrap_or(false);
                        if was_visible {
                            m.island_hidden_by_game_mode = true;
                        }
                        Some((true, was_visible))
                    } else if !is_fullscreen && m.is_game_mode {
                        m.is_game_mode = false;
                        let should_restore = std::mem::take(&mut m.island_hidden_by_game_mode);
                        Some((false, should_restore))
                    } else {
                        None
                    }
                };

                if let Some((entering_game_mode, toggle_island)) = transition {
                    if entering_game_mode {
                        if toggle_island {
                            if let Some(w) = app_handle.get_webview_window("island") {
                                let _ = w.hide();
                            }
                        }
                    } else if toggle_island {
                        if let Some(w) = app_handle.get_webview_window("island") {
                            let _ = w.show();
                            let _ = w.unminimize();
                        }
                    }
                    let _ = app_handle.emit(
                        "auradesk://game-mode-changed",
                        serde_json::json!({
                            "is_fullscreen": entering_game_mode,
                            "process_name": exe_name
                        }),
                    );
                }
            }

            if app_profiles_enabled {
                let matched = rules.into_iter().find(|rule| rule.is_enabled && rule.exe_patterns.iter().any(|pattern| {
                    let pattern = pattern.trim().to_ascii_lowercase();
                    if rule.id.starts_with("custom_") {
                        exe_name == pattern
                    } else {
                        !pattern.is_empty() && exe_name.contains(&pattern)
                    }
                }));
                {
                    let mut manager = mgr_for_events.lock().unwrap_or_else(|e| e.into_inner());
                    manager.current_exe = exe_name;
                    manager.active_profile_id = matched.as_ref().map(|rule| rule.id.clone());
                }
                automation::app_changed(&app_handle, matched.map(|rule| AppRule {
                    id: rule.id,
                    name: rule.name,
                    target: rule.profile_id.map(Target::Profile).unwrap_or(Target::Collection(rule.theme_id)),
                })).await;
            }
        }
    });

    // Luồng 3: Smart OLED Care Timer (chu kỳ 2 giây, cực kỳ nhẹ)
    let app_handle_oled = app.clone();
    let mgr_for_oled = mgr;
    tauri::async_runtime::spawn(async move {
        loop {
            tokio::time::sleep(tokio::time::Duration::from_secs(2)).await;

            let (oled_enabled, idle_limit_seconds) = {
                let m = mgr_for_oled.lock().unwrap_or_else(|e| e.into_inner());
                (
                    m.config.oled_care_enabled,
                    m.config.oled_idle_minutes.max(1).saturating_mul(60),
                )
            };

            if !oled_enabled {
                continue;
            }

            let idle_seconds = get_system_idle_seconds();
            let transition: Option<bool> = {
                let mut m = mgr_for_oled.lock().unwrap_or_else(|e| e.into_inner());
                if idle_seconds >= idle_limit_seconds && !m.is_oled_hidden {
                    m.is_oled_hidden = true;
                    Some(true)
                } else if idle_seconds < 2 && m.is_oled_hidden {
                    m.is_oled_hidden = false;
                    Some(false)
                } else {
                    None
                }
            };

            // Nhả Mutex trước khi gọi Win32 blocking (SendMessageTimeoutW) trên blocking pool
            if let Some(hide_now) = transition {
                let res = tokio::task::spawn_blocking(move || set_desktop_icons_hidden(hide_now))
                    .await;
                if let Err(err) = res {
                    tracing::warn!("OLED Care spawn_blocking failed: {}", err);
                } else if let Ok(Err(err)) = res {
                    tracing::warn!("OLED Care set_desktop_icons_hidden failed: {}", err);
                }
                let _ = app_handle_oled.emit(
                    "auradesk://oled-care-state",
                    serde_json::json!({
                        "is_hidden": hide_now,
                        "idle_seconds": idle_seconds
                    }),
                );
            }
        }
    });
}

#[tauri::command]
pub async fn smart_context_get_config() -> Result<SmartContextConfig, String> {
    if let Some(mgr) = MANAGER.get() {
        let m = mgr.lock().unwrap_or_else(|e| e.into_inner());
        Ok(m.config.clone())
    } else {
        Ok(load_config())
    }
}

#[tauri::command]
pub async fn smart_context_save_config(
    window: tauri::WebviewWindow,
    app: AppHandle,
    config: SmartContextConfig,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    for id in config.rules.iter().filter_map(|rule| rule.profile_id.as_deref()) {
        aura_win32::catalog::CatalogValidator::validate_safe_id(id, "Profile").map_err(|e| e.to_string())?;
    }
    let enabled = config.app_profiles_enabled;
    let to_save = config.clone();
    tokio::task::spawn_blocking(move || save_config_to_disk(&to_save))
        .await
        .map_err(|e| format!("Lỗi luồng lưu cấu hình Smart Context: {}", e))??;

    let mut exited_game_mode = false;
    let mut should_restore_island = false;
    if let Some(mgr) = MANAGER.get() {
        let mut m = mgr.lock().unwrap_or_else(|e| e.into_inner());
        if !config.game_mode_enabled && m.is_game_mode {
            m.is_game_mode = false;
            exited_game_mode = true;
            should_restore_island = std::mem::take(&mut m.island_hidden_by_game_mode);
        }
        if !enabled { m.active_profile_id = None; }
        m.config = config;
    }

    if should_restore_island {
        if let Some(w) = app.get_webview_window("island") {
            let _ = w.show();
            let _ = w.unminimize();
        }
    }
    if exited_game_mode {
        let _ = app.emit(
            "auradesk://game-mode-changed",
            serde_json::json!({
                "is_fullscreen": false,
                "process_name": ""
            }),
        );
    }
    if enabled {
        if let Some(tx) = EVENT_TX.get() {
            let _ = tx.send(unsafe { GetForegroundWindow() });
        }
    } else {
        automation::app_changed(&app, None).await;
    }
    Ok(())
}

#[tauri::command]
pub async fn smart_context_get_status() -> Result<SmartContextStatus, String> {
    let idle_seconds = get_system_idle_seconds();
    if let Some(mgr) = MANAGER.get() {
        let m = mgr.lock().unwrap_or_else(|e| e.into_inner());
        Ok(SmartContextStatus {
            current_foreground_exe: m.current_exe.clone(),
            active_profile_id: m.active_profile_id.clone(),
            is_game_mode: m.is_game_mode,
            is_oled_hidden: m.is_oled_hidden,
            idle_seconds,
        })
    } else {
        Ok(SmartContextStatus {
            current_foreground_exe: "explorer.exe".to_string(),
            active_profile_id: None,
            is_game_mode: false,
            is_oled_hidden: false,
            idle_seconds,
        })
    }
}

#[tauri::command]
pub async fn smart_context_set_oled_icons_hidden(
    window: tauri::WebviewWindow,
    hidden: bool,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;
    let result = tokio::task::spawn_blocking(move || set_desktop_icons_hidden(hidden))
        .await
        .map_err(|e| format!("Lỗi luồng OLED Care: {}", e))?;
    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi ẩn/hiện Desktop Icons ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    if let Some(mgr) = MANAGER.get() {
        let mut m = mgr.lock().unwrap_or_else(|e| e.into_inner());
        m.is_oled_hidden = hidden;
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_default_config_validity() {
        let cfg = SmartContextConfig::default();
        assert!(!cfg.app_profiles_enabled, "privacy: off until the user opts in");
        assert!(!cfg.game_mode_enabled, "privacy: off until the user opts in");
        assert!(!cfg.oled_care_enabled);
        assert_eq!(cfg.rules.len(), 3);
        assert!(cfg.rules[0].exe_patterns.contains(&"code.exe".to_string()));
    }

    #[test]
    fn test_system_idle_seconds_runs() {
        let idle = get_system_idle_seconds();
        // Không panic và trả về số dương
        assert!(idle < 1_000_000);
    }
}
