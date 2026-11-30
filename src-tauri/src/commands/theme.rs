use serde::{Deserialize, Serialize};
use tauri::WebviewWindow;
use aura_win32::theme::{get_accent_color, get_app_theme, set_accent_color, set_app_theme, rgb_to_abgr, AppTheme};

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Serialize, Deserialize)]
pub enum ThemeMode {
    Light,
    Dark,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct AccentColorRequest {
    pub r: u8,
    pub g: u8,
    pub b: u8,
    pub a: u8,
    pub color_prevalence: u32,
}

/// Đọc chế độ Light/Dark thật từ registry Windows
#[tauri::command]
pub fn theme_get_mode() -> Result<ThemeMode, String> {
    let app_theme = get_app_theme().map_err(|e| e.to_string())?;
    match app_theme {
        AppTheme::Light => Ok(ThemeMode::Light),
        AppTheme::Dark => Ok(ThemeMode::Dark),
    }
}

/// Đặt chế độ Light/Dark cho Windows và các ứng dụng
#[tauri::command]
pub async fn theme_set(
    window: WebviewWindow,
    mode: ThemeMode,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_window(&window, &["main", "island"])?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || {
        let app_theme = match mode {
            ThemeMode::Light => AppTheme::Light,
            ThemeMode::Dark => AppTheme::Dark,
        };
        set_app_theme(app_theme).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| e.to_string())?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi đổi chế độ giao diện ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}

#[derive(Debug, Serialize, Deserialize)]
pub struct AccentColorResponse {
    pub r: u8,
    pub g: u8,
    pub b: u8,
    pub a: u8,
    pub color_prevalence: u32,
}

/// Đọc accent thật từ Windows để UI không hiển thị màu đã lưu nhưng chưa áp dụng.
#[tauri::command]
pub fn theme_get_accent() -> Result<AccentColorResponse, String> {
    let (r, g, b, a, color_prevalence) = get_accent_color().map_err(|e| e.to_string())?;
    Ok(AccentColorResponse {
        r,
        g,
        b,
        a,
        color_prevalence,
    })
}

#[tauri::command]
pub async fn theme_set_accent(
    window: WebviewWindow,
    req: AccentColorRequest,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || {
        let abgr = rgb_to_abgr(req.r, req.g, req.b, req.a);
        set_accent_color(abgr, req.color_prevalence).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| e.to_string())?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi đặt màu nhấn ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}
