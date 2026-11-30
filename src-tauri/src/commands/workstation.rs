use aura_win32::registry::{open_hkcu_key, read_registry_dword, set_registry_dword};
use aura_win32::{normalize_canonical_local_path, reject_unc_and_ads};
use serde::{Deserialize, Serialize};
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use std::time::{SystemTime, UNIX_EPOCH};
use tauri::WebviewWindow;
use windows::core::PCWSTR;
use windows::Win32::Foundation::HWND;
use windows::Win32::System::Com::{
    CoInitializeEx, CoUninitialize, COINIT_APARTMENTTHREADED, COINIT_DISABLE_OLE1DDE,
};
use windows::Win32::UI::Input::KeyboardAndMouse::{keybd_event, KEYEVENTF_KEYUP};
use windows::Win32::UI::Shell::{
    ILCreateFromPathW, ILFree, SHOpenFolderAndSelectItems, ShellExecuteW,
};
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ClipboardHistoryItem {
    pub id: String,
    pub content: String,
    pub content_type: String, // "text" | "color" | "url" | "code"
    pub preview: String,
    pub timestamp: u64,
}

// In-memory clipboard storage: 100% in RAM, auto-wiped on app shutdown for privacy
static CLIPBOARD_HISTORY: Mutex<Option<Vec<ClipboardHistoryItem>>> = Mutex::new(None);
const MAX_CLIPBOARD_ITEMS: usize = 20;

static PREV_TOAST_ENABLED: Mutex<Option<u32>> = Mutex::new(None);
static PREV_SETTINGS_TOAST_ENABLED: Mutex<Option<u32>> = Mutex::new(None);

/// Danh sách phần mở rộng tài liệu/media an toàn được phép mở từ Drop Shelf.
/// Chặn hoàn toàn tệp thực thi, script, shortcut (.exe, .bat, .cmd, .ps1, .lnk, .vbs, .msi, .scr, .hta, ...).
const SAFE_OPEN_EXTENSIONS: &[&str] = &[
    "txt", "md", "markdown", "json", "yaml", "yml", "toml", "csv", "log", "xml",
    "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "rtf", "odt", "ods", "odp",
    "png", "jpg", "jpeg", "gif", "bmp", "webp", "svg", "ico", "tiff",
    "mp3", "wav", "flac", "ogg", "m4a", "aac",
    "mp4", "mkv", "webm", "mov", "avi",
    "zip", "7z", "tar", "gz",
];

fn to_wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

fn get_timestamp() -> u64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs()
}

fn detect_type(content: &str) -> &'static str {
    let trimmed = content.trim();
    if trimmed.starts_with('#')
        && trimmed.is_ascii()
        && (trimmed.len() == 4 || trimmed.len() == 7 || trimmed.len() == 9)
    {
        if trimmed[1..].chars().all(|c| c.is_ascii_hexdigit()) {
            return "color";
        }
    }
    if trimmed.starts_with("http://") || trimmed.starts_with("https://") {
        return "url";
    }
    if trimmed.contains("const ")
        || trimmed.contains("let ")
        || trimmed.contains("fn ")
        || trimmed.contains("import ")
    {
        return "code";
    }
    "text"
}

/// Cắt chuỗi xem trước tối đa `max_chars` ký tự Unicode (an toàn tuyệt đối với tiếng Việt có dấu).
fn build_preview(text: &str, max_chars: usize) -> String {
    let mut chars = text.chars();
    let prefix: String = chars.by_ref().take(max_chars).collect();
    if chars.next().is_some() {
        format!("{}...", prefix)
    } else {
        prefix
    }
}

/// Kiểm tra tệp an toàn trước khi mở trực tiếp (chặn UNC, symlink UNC `\\?\UNC\`, NTFS ADS, chặn tệp thực thi/script/shortcut).
pub(crate) fn validate_safe_open_path(path: &str) -> Result<PathBuf, String> {
    let trimmed = path.trim();
    reject_unc_and_ads(trimmed).map_err(|e| e.to_string())?;
    let raw = Path::new(trimmed);
    if !raw.exists() || !raw.is_file() {
        return Err("Tệp không tồn tại trên đĩa".to_string());
    }
    let canonical = raw
        .canonicalize()
        .map_err(|e| format!("Không thể chuẩn hóa đường dẫn tệp: {}", e))?;
    let clean_path = normalize_canonical_local_path(&canonical).map_err(|e| e.to_string())?;
    let ext = clean_path
        .extension()
        .and_then(|e| e.to_str())
        .map(|s| s.to_ascii_lowercase())
        .unwrap_or_default();
    if !SAFE_OPEN_EXTENSIONS.contains(&ext.as_str()) {
        return Err(format!(
            "Vì lý do bảo mật, AuraDesk không mở trực tiếp loại tệp '.{}'. Hãy dùng nút 'Vị trí' để xem trong Explorer.",
            if ext.is_empty() { "không có đuôi" } else { &ext }
        ));
    }
    Ok(clean_path)
}

/// Kiểm tra đường dẫn cục bộ để hiển thị trong Explorer (chặn UNC, symlink UNC, NTFS ADS & ký tự điều khiển).
pub(crate) fn validate_safe_reveal_path(path: &str) -> Result<PathBuf, String> {
    let trimmed = path.trim();
    reject_unc_and_ads(trimmed).map_err(|e| e.to_string())?;
    let raw = Path::new(trimmed);
    if !raw.exists() {
        return Err("Tệp hoặc thư mục không tồn tại trên đĩa".to_string());
    }
    let canonical = raw
        .canonicalize()
        .map_err(|e| format!("Không thể chuẩn hóa đường dẫn: {}", e))?;
    normalize_canonical_local_path(&canonical).map_err(|e| e.to_string())
}

/// Lấy toàn bộ danh sách lịch sử Clipboard hiện có trong RAM
#[tauri::command]
pub fn workstation_clipboard_get_history() -> Vec<ClipboardHistoryItem> {
    let mut lock = CLIPBOARD_HISTORY.lock().unwrap_or_else(|e| e.into_inner());
    if lock.is_none() {
        *lock = Some(Vec::new());
    }
    lock.as_ref().cloned().unwrap_or_default()
}

/// Đẩy một mục mới vào lịch sử Clipboard (loại bỏ trùng lặp liên tiếp, an toàn UTF-8 tiếng Việt)
#[tauri::command]
pub fn workstation_clipboard_push(content: String) -> Vec<ClipboardHistoryItem> {
    let trimmed = content.trim().to_string();
    if trimmed.is_empty() {
        return workstation_clipboard_get_history();
    }

    let mut lock = CLIPBOARD_HISTORY.lock().unwrap_or_else(|e| e.into_inner());
    let history = lock.get_or_insert_with(Vec::new);

    // Không thêm nếu trùng với mục gần nhất
    if let Some(first) = history.first() {
        if first.content == trimmed {
            return history.clone();
        }
    }

    // Xóa mục cũ nếu đã có trong danh sách để đẩy lên đầu
    history.retain(|item| item.content != trimmed);

    let content_type = detect_type(&trimmed).to_string();
    let preview = build_preview(&trimmed, 60);

    let item = ClipboardHistoryItem {
        id: format!("{}_{}", get_timestamp(), history.len()),
        content: trimmed,
        content_type,
        preview,
        timestamp: get_timestamp(),
    };

    history.insert(0, item);
    if history.len() > MAX_CLIPBOARD_ITEMS {
        history.truncate(MAX_CLIPBOARD_ITEMS);
    }

    history.clone()
}

/// Xóa sạch lịch sử Clipboard trong RAM
#[tauri::command]
pub fn workstation_clipboard_clear() -> bool {
    let mut lock = CLIPBOARD_HISTORY.lock().unwrap_or_else(|e| e.into_inner());
    *lock = Some(Vec::new());
    true
}

/// Giả lập phím bấm Ctrl + V để dán ngay lập tức vào phần mềm đích
#[tauri::command]
pub async fn workstation_simulate_paste(window: WebviewWindow) -> Result<bool, String> {
    mutation::require_window(&window, &["main", "island"])?;
    // Đợi 60ms để nhường focus cho ứng dụng phía dưới nếu cửa sổ Island đang thu gọn
    tokio::time::sleep(tokio::time::Duration::from_millis(60)).await;

    unsafe {
        keybd_event(0x11, 0, Default::default(), 0); // VK_CONTROL down
        keybd_event(0x56, 0, Default::default(), 0); // 'V' down
        keybd_event(0x56, 0, KEYEVENTF_KEYUP, 0); // 'V' up
        keybd_event(0x11, 0, KEYEVENTF_KEYUP, 0); // VK_CONTROL up
    }

    Ok(true)
}

/// Mở tệp tài liệu/media an toàn bằng ứng dụng mặc định qua Win32 ShellExecuteW (chặn thực thi .exe/.bat/.lnk/UNC/ADS).
#[tauri::command]
pub async fn workstation_open_file(window: WebviewWindow, path: String) -> Result<bool, String> {
    mutation::require_window(&window, &["main", "island"])?;
    let safe_path = validate_safe_open_path(&path)?;
    let path_str = safe_path.to_string_lossy().to_string();

    tokio::task::spawn_blocking(move || {
        let verb = to_wide("open");
        let file = to_wide(&path_str);
        let result = unsafe {
            let com_ok =
                CoInitializeEx(None, COINIT_APARTMENTTHREADED | COINIT_DISABLE_OLE1DDE).is_ok();
            let res = ShellExecuteW(
                HWND::default(),
                PCWSTR(verb.as_ptr()),
                PCWSTR(file.as_ptr()),
                PCWSTR::null(),
                PCWSTR::null(),
                SW_SHOWNORMAL,
            );
            if com_ok {
                CoUninitialize();
            }
            res
        };
        if result.0 <= 32 {
            return Err(format!(
                "Không thể mở tệp bằng ứng dụng mặc định (mã ShellExecuteW: {})",
                result.0
            ));
        }
        Ok(true)
    })
    .await
    .map_err(|e| format!("Lỗi luồng mở tệp: {}", e))?
}

/// Mở thư mục và chọn đúng tệp bằng Win32 `SHOpenFolderAndSelectItems` (không truyền tham số chuỗi vào `explorer.exe`).
#[tauri::command]
pub async fn workstation_reveal_in_explorer(
    window: WebviewWindow,
    path: String,
) -> Result<bool, String> {
    mutation::require_window(&window, &["main", "island"])?;
    let safe_path = validate_safe_reveal_path(&path)?;
    let path_str = safe_path.to_string_lossy().to_string();

    tokio::task::spawn_blocking(move || {
        let wide_path = to_wide(&path_str);
        unsafe {
            let com_ok = CoInitializeEx(None, COINIT_APARTMENTTHREADED).is_ok();
            let pidl = ILCreateFromPathW(PCWSTR(wide_path.as_ptr()));
            if pidl.is_null() {
                if com_ok {
                    CoUninitialize();
                }
                return Err("Không tạo được định danh Shell cho đường dẫn".to_string());
            }
            let hr = SHOpenFolderAndSelectItems(pidl, None, 0);
            ILFree(Some(pidl));
            if com_ok {
                CoUninitialize();
            }
            hr.map_err(|e| format!("SHOpenFolderAndSelectItems thất bại: {}", e))?;
        }
        Ok(true)
    })
    .await
    .map_err(|e| format!("Lỗi luồng mở Explorer: {}", e))?
}

/// Bật/tắt chế độ Tập trung (Focus Mode): Chặn toàn bộ thông báo popup (Zalo, Messenger, v.v.)
/// Có cơ chế rollback nếu bước ghi Registry thứ 2 thất bại.
#[tauri::command]
pub async fn workstation_set_focus_mode(
    window: WebviewWindow,
    enabled: bool,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_window(&window, &["main", "island"])?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || -> Result<(), String> {
        let push_subkey = r"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
        let settings_subkey = r"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

        if enabled {
            if let Ok(current) = read_registry_dword(push_subkey, "ToastEnabled") {
                let mut lock = PREV_TOAST_ENABLED.lock().unwrap_or_else(|e| e.into_inner());
                *lock = current;
            }
            if let Ok(current) =
                read_registry_dword(settings_subkey, "NOC_GLOBAL_SETTING_TOASTS_ENABLED")
            {
                let mut lock = PREV_SETTINGS_TOAST_ENABLED
                    .lock()
                    .unwrap_or_else(|e| e.into_inner());
                *lock = current;
            }

            let key = open_hkcu_key(push_subkey, true)
                .map_err(|e| format!("Không mở được PushNotifications: {:?}", e))?;
            set_registry_dword(&key, "ToastEnabled", 0)
                .map_err(|e| format!("Không tắt được ToastEnabled: {:?}", e))?;

            let key = open_hkcu_key(settings_subkey, true)
                .map_err(|e| format!("Không mở được Notifications\\Settings: {:?}", e))?;
            set_registry_dword(&key, "NOC_GLOBAL_SETTING_TOASTS_ENABLED", 0)
                .map_err(|e| format!("Không tắt được NOC_GLOBAL_SETTING_TOASTS_ENABLED: {:?}", e))?;
        } else {
            let restore_push = {
                let lock = PREV_TOAST_ENABLED.lock().unwrap_or_else(|e| e.into_inner());
                lock.unwrap_or(1)
            };
            let restore_settings = {
                let lock = PREV_SETTINGS_TOAST_ENABLED
                    .lock()
                    .unwrap_or_else(|e| e.into_inner());
                lock.unwrap_or(1)
            };

            let key = open_hkcu_key(push_subkey, true)
                .map_err(|e| format!("Không mở được PushNotifications: {:?}", e))?;
            set_registry_dword(&key, "ToastEnabled", restore_push)
                .map_err(|e| format!("Không khôi phục được ToastEnabled: {:?}", e))?;

            let key = open_hkcu_key(settings_subkey, true)
                .map_err(|e| format!("Không mở được Notifications\\Settings: {:?}", e))?;
            set_registry_dword(&key, "NOC_GLOBAL_SETTING_TOASTS_ENABLED", restore_settings).map_err(
                |e| format!("Không khôi phục được NOC_GLOBAL_SETTING_TOASTS_ENABLED: {:?}", e),
            )?;
        }

        Ok(())
    })
    .await
    .map_err(|e| format!("Lỗi luồng Focus Mode: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Không cập nhật được Focus Mode ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }

    Ok(enabled)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn vietnamese_clipboard_preview_never_panics_on_multibyte_utf8() {
        // Chuỗi tiếng Việt dài > 60 byte để byte 60 rơi đúng giữa ký tự UTF-8
        let vn = "Xin chào người dùng AuraDesk! Đây là một đoạn văn bản tiếng Việt rất dài có nhiều dấu thanh huyền sắc hỏi ngã nặng.";
        assert!(vn.len() > 60);
        let preview = build_preview(vn, 60);
        assert!(preview.ends_with("..."));
        assert_eq!(preview.chars().count(), 63);

        let items = workstation_clipboard_push(vn.to_string());
        assert!(!items.is_empty());
        assert_eq!(items[0].preview, preview);
        let _ = workstation_clipboard_clear();
    }

    #[test]
    fn blocks_rce_extensions_and_unc_in_open_file() {
        let tmp_exe = std::env::temp_dir().join(format!("auradesk_test_{}.exe", std::process::id()));
        let _ = std::fs::write(&tmp_exe, b"MZ");
        assert!(validate_safe_open_path(&tmp_exe.to_string_lossy()).is_err());
        let _ = std::fs::remove_file(&tmp_exe);

        let tmp_bat = std::env::temp_dir().join(format!("auradesk_test_{}.bat", std::process::id()));
        let _ = std::fs::write(&tmp_bat, b"echo hi");
        assert!(validate_safe_open_path(&tmp_bat.to_string_lossy()).is_err());
        let _ = std::fs::remove_file(&tmp_bat);

        assert!(validate_safe_open_path(r"\\attacker\share\doc.txt").is_err());
        assert!(validate_safe_open_path(r"C:\Temp\evil.exe:safe.txt").is_err());

        let tmp_txt = std::env::temp_dir().join(format!("auradesk_test_{}.txt", std::process::id()));
        let _ = std::fs::write(&tmp_txt, b"hello");
        assert!(validate_safe_open_path(&tmp_txt.to_string_lossy()).is_ok());
        let _ = std::fs::remove_file(&tmp_txt);
    }
}
