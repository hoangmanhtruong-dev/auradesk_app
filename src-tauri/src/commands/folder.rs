use aura_win32::icon::{apply_folder_icon, remove_folder_icon, validate_safe_local_resource_path};
use aura_win32::{normalize_canonical_local_path, reject_unc_and_ads};
use serde::{Deserialize, Serialize};
use std::path::{Path, PathBuf};
use tauri::WebviewWindow;

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Serialize, Deserialize)]
pub struct FolderIconRequest {
    pub folder_path: String,
    pub icon_path: String,
    pub icon_index: u32,
}

/// Chuẩn hóa và kiểm tra thư mục mục tiêu trước khi ghi `desktop.ini`.
/// Dùng `canonicalize()` + kiểm tra `\\?\UNC\` để chống bypass bằng `C:/Windows`, `..` hoặc symlink/junction.
pub(crate) fn validate_safe_user_folder(path_str: &str) -> Result<PathBuf, String> {
    let trimmed = path_str.trim();
    reject_unc_and_ads(trimmed).map_err(|e| e.to_string())?;

    let raw_path = Path::new(trimmed);
    if !raw_path.exists() || !raw_path.is_dir() {
        return Err("Đường dẫn thư mục không tồn tại hoặc không phải là thư mục hợp lệ".to_string());
    }

    let canonical = raw_path
        .canonicalize()
        .map_err(|e| format!("Không thể chuẩn hóa đường dẫn thư mục: {}", e))?;
    let local_canonical =
        normalize_canonical_local_path(&canonical).map_err(|e| e.to_string())?;
    let normalized = local_canonical.to_string_lossy().replace('/', "\\");

    // Chặn ổ đĩa gốc, ví dụ "C:\", "D:\"
    let clean = normalized.trim_end_matches('\\');
    if clean.len() <= 2 || (clean.len() == 2 && clean.ends_with(':')) {
        return Err("Không được phép can thiệp trực tiếp vào ổ đĩa gốc".to_string());
    }

    let lower = format!("{}\\", clean.to_ascii_lowercase());
    let blocked_prefixes = [
        r"\windows\",
        r"\program files\",
        r"\program files (x86)\",
        r"\programdata\",
        r"\system volume information\",
        r"\$recycle.bin\",
        r"\recovery\",
        r"\users\default\",
        r"\users\public\desktop\",
    ];

    // Cắt bỏ tiền tố ổ đĩa "c:" để so sánh chính xác ranh giới thành phần thư mục
    let without_drive = lower
        .get(2..)
        .unwrap_or(lower.as_str());
    for blocked in blocked_prefixes {
        if without_drive.starts_with(blocked) || lower.contains(blocked) {
            return Err(format!(
                "Thư mục hệ thống Windows được bảo vệ an toàn: {}",
                blocked.trim_matches('\\')
            ));
        }
    }

    Ok(PathBuf::from(clean))
}

/// Xác thực tệp biểu tượng hợp lệ (.ico / .exe / .dll cục bộ, không UNC, không ADS, không ký tự điều khiển).
pub(crate) fn validate_safe_icon_file(icon_path: &str) -> Result<PathBuf, String> {
    let trimmed = icon_path.trim();
    validate_safe_local_resource_path(trimmed).map_err(|e| e.to_string())?;
    reject_unc_and_ads(trimmed).map_err(|e| e.to_string())?;
    let p = Path::new(trimmed);
    if !p.exists() || !p.is_file() {
        return Err("Tệp biểu tượng không tồn tại trên đĩa".to_string());
    }
    let ext = p
        .extension()
        .and_then(|e| e.to_str())
        .map(|s| s.to_ascii_lowercase())
        .unwrap_or_default();
    if !matches!(ext.as_str(), "ico" | "exe" | "dll") {
        return Err("Chỉ chấp nhận tệp biểu tượng định dạng .ico, .exe hoặc .dll".to_string());
    }
    let canonical = p
        .canonicalize()
        .map_err(|e| format!("Không thể chuẩn hóa đường dẫn biểu tượng: {}", e))?;
    let clean_path = normalize_canonical_local_path(&canonical).map_err(|e| e.to_string())?;
    let clean = clean_path.to_string_lossy().to_string();
    validate_safe_local_resource_path(&clean).map_err(|e| e.to_string())?;
    Ok(clean_path)
}

#[tauri::command]
pub async fn folder_icon_apply(
    window: WebviewWindow,
    req: FolderIconRequest,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let safe_folder = validate_safe_user_folder(&req.folder_path)?;
    let safe_icon = validate_safe_icon_file(&req.icon_path)?;
    let folder_str = safe_folder.to_string_lossy().to_string();
    let icon_str = safe_icon.to_string_lossy().to_string();
    let icon_index = req.icon_index;

    let _guard = mutation::begin_apply_for_folder(&state, &folder_str).await?;
    let result = tokio::task::spawn_blocking(move || {
        apply_folder_icon(&folder_str, &icon_str, icon_index).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng gán icon thư mục: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi gán icon thư mục ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}

#[tauri::command]
pub async fn folder_icon_remove(
    window: WebviewWindow,
    folder_path: String,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let safe_folder = validate_safe_user_folder(&folder_path)?;
    let folder_str = safe_folder.to_string_lossy().to_string();

    let _guard = mutation::begin_apply_for_folder(&state, &folder_str).await?;
    let result = tokio::task::spawn_blocking(move || {
        remove_folder_icon(&folder_str).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng gỡ icon thư mục: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi gỡ icon thư mục ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}

#[tauri::command]
pub async fn folder_pick_directory(window: WebviewWindow) -> Result<Option<String>, String> {
    mutation::require_main_window(&window)?;
    let folder = rfd::AsyncFileDialog::new()
        .set_title(crate::commands::settings::l("Chọn thư mục muốn đổi icon", "Choose the folder to change its icon"))
        .pick_folder()
        .await;

    Ok(folder.map(|f| f.path().to_string_lossy().to_string()))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn blocks_windows_system_dirs_even_with_forward_slashes_or_traversal() {
        assert!(validate_safe_user_folder(r"C:\").is_err());
        assert!(validate_safe_user_folder("C:/Windows").is_err());
        assert!(validate_safe_user_folder("C:/Windows/System32/..").is_err());
        assert!(validate_safe_user_folder(r"\\attacker\share\folder").is_err());
    }

    #[test]
    fn allows_user_temp_directory() {
        let dir = std::env::temp_dir().join(format!("auradesk_folder_test_{}", std::process::id()));
        let _ = std::fs::create_dir_all(&dir);
        let res = validate_safe_user_folder(&dir.to_string_lossy());
        assert!(res.is_ok(), "Expected temp dir to be allowed, got: {:?}", res);
        let _ = std::fs::remove_dir_all(&dir);
    }
}
