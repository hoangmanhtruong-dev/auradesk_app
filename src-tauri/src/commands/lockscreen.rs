use aura_win32::registry::{open_hkcu_key, set_registry_string};
use aura_win32::wallpaper::get_wallpaper;
use serde::{Deserialize, Serialize};
use std::path::Path;
use tauri::WebviewWindow;
use windows::core::HSTRING;
use windows::Storage::StorageFile;
use windows::System::UserProfile::LockScreen;

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct LockScreenStatus {
    pub current_lockscreen_path: Option<String>,
    pub current_wallpaper_path: Option<String>,
    pub is_synced: bool,
}

fn apply_lockscreen_winrt_blocking(path: &str) -> Result<(), String> {
    aura_win32::reject_unc_and_ads(path).map_err(|e| e.to_string())?;
    let p = Path::new(path.trim());
    if !p.exists() || !p.is_file() {
        return Err(format!("Tệp ảnh không tồn tại: {}", path));
    }
    let abs_path = p.canonicalize().map_err(|e| e.to_string())?;
    let local_path = aura_win32::normalize_canonical_local_path(&abs_path)
        .map_err(|e| e.to_string())?;
    let path_str = local_path.to_string_lossy().to_string();
    let hstring = HSTRING::from(path_str.as_str());

    let file_op = StorageFile::GetFileFromPathAsync(&hstring)
        .map_err(|e| format!("WinRT GetFileFromPathAsync thất bại: {:?}", e))?;

    let file = file_op
        .get()
        .map_err(|e| format!("Lỗi mở tệp ảnh qua WinRT: {:?}", e))?;

    let set_op = LockScreen::SetImageFileAsync(&file)
        .map_err(|e| format!("WinRT SetImageFileAsync thất bại: {:?}", e))?;

    set_op
        .get()
        .map_err(|e| format!("Lỗi áp dụng Lock Screen WinRT: {:?}", e))?;

    // Cập nhật thêm vào Registry PersonalizationCSP làm backup
    if let Ok(key) = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
        true,
    ) {
        let _ = set_registry_string(&key, "LockScreenImagePath", &path_str);
        let _ = set_registry_string(&key, "LockScreenImageUrl", &path_str);
    }

    Ok(())
}

/// Đặt ảnh màn hình khóa (Lock Screen) thông qua WinRT API trên blocking pool (không chặn Tokio worker).
pub async fn apply_lockscreen_winrt(path: &str) -> Result<(), String> {
    let owned = path.to_string();
    tokio::task::spawn_blocking(move || apply_lockscreen_winrt_blocking(&owned))
        .await
        .map_err(|e| format!("Lỗi luồng đặt Lock Screen: {:?}", e))?
}

/// Khôi phục ảnh Lock Screen WinRT sau khi Registry CSP đã được hoàn nguyên (best-effort).
pub async fn sync_lockscreen_from_registry_best_effort() {
    let lock_path = aura_win32::registry::read_registry_string(
        r"Software\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
        "LockScreenImagePath",
    )
    .ok()
    .flatten();

    if let Some(path) = lock_path {
        if !path.trim().is_empty() && Path::new(&path).exists() {
            if let Err(err) = apply_lockscreen_winrt(&path).await {
                tracing::warn!("Không thể khôi phục WinRT LockScreen khi revert: {}", err);
            }
        }
    }
}

#[tauri::command]
pub async fn lockscreen_set_image(
    window: WebviewWindow,
    path: String,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;

    if let Err(err) = apply_lockscreen_winrt(&path).await {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi đặt màn hình khóa ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(())
}

#[tauri::command]
pub async fn lockscreen_sync_with_wallpaper(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> Result<String, String> {
    mutation::require_main_window(&window)?;
    let wallpaper_path = tokio::task::spawn_blocking(get_wallpaper)
        .await
        .map_err(|e| format!("Lỗi luồng đọc hình nền: {}", e))?
        .map_err(|e| format!("Không đọc được hình nền hiện tại: {:?}", e))?;

    if wallpaper_path.trim().is_empty() {
        return Err("Đường dẫn hình nền hiện tại rỗng".to_string());
    }

    let _guard = mutation::begin_apply(&state).await?;
    if let Err(err) = apply_lockscreen_winrt(&wallpaper_path).await {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi đồng bộ màn hình khóa ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(wallpaper_path)
}

#[tauri::command]
pub async fn lockscreen_get_status() -> Result<LockScreenStatus, String> {
    tokio::task::spawn_blocking(|| {
        let wallpaper_path = get_wallpaper().ok();
        let lock_path = aura_win32::registry::read_registry_string(
            r"Software\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            "LockScreenImagePath",
        )
        .unwrap_or_default();

        let is_synced = match (&wallpaper_path, &lock_path) {
            (Some(w), Some(l)) => w.trim().eq_ignore_ascii_case(l.trim()),
            _ => false,
        };

        Ok(LockScreenStatus {
            current_lockscreen_path: lock_path,
            current_wallpaper_path: wallpaper_path,
            is_synced,
        })
    })
    .await
    .map_err(|e| format!("Lỗi đọc trạng thái Lock Screen: {}", e))?
}
