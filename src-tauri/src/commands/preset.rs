use std::path::PathBuf;
use std::sync::Mutex;
use std::time::SystemTime;
use serde::{Deserialize, Serialize};
use tauri::{AppHandle, WebviewWindow};
use aura_win32::backup::write_file_atomic;
use aura_win32::coordinator::TransactionState;
use aura_win32::cursor::{install_cursor_pack, validate_cursor_pack, CursorPack, CURSOR_KEYS};
use aura_win32::parse_hex_rgb;
use aura_win32::theme::{get_accent_color, get_app_theme, set_accent_color, set_app_theme, rgb_to_abgr, AppTheme};
use aura_win32::wallpaper::{get_wallpaper, set_wallpaper};
use crate::commands::mutation;
use crate::state::{AppState, AppStateHandle};
use super::{store::license::effective_tier, widget_layout::WidgetLayout};

static PRESETS_LOCK: Mutex<()> = Mutex::new(());

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct UserPreset {
    pub id: String,
    pub name: String,
    pub created_at: String,
    pub theme_mode: String,
    pub accent_hex: String,
    pub wallpaper_path: String,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    desktop: Option<DesktopProfile>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
struct DesktopProfile {
    widgets: WidgetLayout,
    cursor_paths: Vec<(String, String)>,
}

fn presets_path() -> Result<PathBuf, String> {
    let local = std::env::var("LOCALAPPDATA").map_err(|_| "LOCALAPPDATA not found".to_string())?;
    let dir = PathBuf::from(local).join("AuraDesk");
    std::fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
    Ok(dir.join("user_presets.json"))
}

fn load_presets_from_disk() -> Result<Vec<UserPreset>, String> {
    let path = presets_path()?;
    if !path.exists() {
        return Ok(Vec::new());
    }
    let content = std::fs::read_to_string(&path).map_err(|e| e.to_string())?;
    serde_json::from_str(&content).map_err(|e| e.to_string())
}

fn save_presets_to_disk(presets: &[UserPreset]) -> Result<(), String> {
    let path = presets_path()?;
    let json = serde_json::to_string_pretty(presets).map_err(|e| e.to_string())?;
    write_file_atomic(&path, json.as_bytes()).map_err(|e| e.to_string())
}

fn parse_hex(hex: &str) -> Option<(u8, u8, u8)> {
    parse_hex_rgb(hex)
}

/// Lấy danh sách preset cá nhân của người dùng
#[tauri::command]
pub fn preset_list() -> Result<Vec<UserPreset>, String> {
    load_presets_from_disk()
}

/// Lưu cấu hình hiện tại của Windows thành một Preset mới
#[tauri::command]
pub async fn preset_save_current(
    window: WebviewWindow,
    app: AppHandle,
    name: String,
    include_widgets: Option<bool>,
    state: AppStateHandle<'_>,
) -> Result<UserPreset, String> {
    mutation::require_main_window(&window)?;
    let name_trim = name.trim();
    if name_trim.is_empty() {
        return Err("Tên preset không được để trống".into());
    }

    let pro_profile = include_widgets.unwrap_or(false);
    if pro_profile {
        require_pro(&state).await?;
    }
    let _guard = state.coordinator.acquire_automatic(TransactionState::Syncing).map_err(|e| e.to_string())?;
    let mode = match get_app_theme().map_err(|e| e.to_string())? {
        AppTheme::Light => "Light",
        AppTheme::Dark => "Dark",
    };

    let (r, g, b, _a, _prev) = get_accent_color().map_err(|e| e.to_string())?;
    let accent_hex = format!("#{:02X}{:02X}{:02X}", r, g, b);
    let wallpaper = get_wallpaper().map_err(|e| e.to_string())?;
    let desktop = if pro_profile {
        let cursor_paths = CURSOR_KEYS.into_iter().map(|key| {
            aura_win32::registry::read_registry_string(r"Control Panel\Cursors", key)
                .map(|value| (key.to_owned(), value.unwrap_or_default()))
                .map_err(|e| e.to_string())
        }).collect::<Result<Vec<_>, _>>()?;
        let widgets = WidgetLayout::capture(&app)?;
        Some(DesktopProfile { widgets, cursor_paths })
    } else {
        None
    };

    let now_secs = SystemTime::now()
        .duration_since(SystemTime::UNIX_EPOCH)
        .unwrap_or_default()
        .as_nanos();

    let preset = UserPreset {
        id: format!("preset_{}", now_secs),
        name: name_trim.to_string(),
        created_at: chrono_now_string(),
        theme_mode: mode.to_string(),
        accent_hex,
        wallpaper_path: wallpaper,
        desktop,
    };

    let _file_guard = PRESETS_LOCK.lock().unwrap_or_else(|e| e.into_inner());
    let mut presets = load_presets_from_disk()?;
    if !pro_profile && presets.iter().any(|p| p.name == preset.name && p.desktop.is_some()) {
        return Err("Tên này đã được dùng bởi hồ sơ Pro.".into());
    }
    presets.retain(|p| p.name != preset.name);
    presets.push(preset.clone());
    save_presets_to_disk(&presets)?;

    Ok(preset)
}

/// Áp dụng một preset cá nhân vào hệ thống
#[tauri::command]
pub async fn preset_apply(
    window: WebviewWindow,
    app: AppHandle,
    id: String,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let preset = find_preset(&id)?;
    let desktop = preset.desktop.clone();
    if desktop.is_some() {
        require_pro(&state).await?;
    }
    let _guard;
    let widget_undo;
    if desktop.is_some() {
        _guard = state.coordinator.acquire(TransactionState::Applying).map_err(|e| e.to_string())?;
        let previous = WidgetLayout::capture(&app)?;
        let serialized = serde_json::to_value(&previous).map_err(|e| e.to_string())?;
        let backup = state.backup.lock().await;
        backup.ensure_baseline_captured().map_err(|e| e.to_string())?;
        backup.capture_profile_undo(serialized).map_err(|e| e.to_string())?;
        widget_undo = Some(previous);
    } else {
        _guard = mutation::begin_apply(&state).await?;
        widget_undo = None;
    }

    let result = apply_appearance(preset).await;

    let (result, widgets_attempted) = match (result, desktop) {
        (Ok(()), Some(profile)) => (profile.widgets.apply(&app).await, true),
        (result, _) => (result, false),
    };
    if let Err(err) = result {
        let mut rolled = mutation::rollback_last(&state).await;
        if widgets_attempted {
            if let Some(previous) = widget_undo {
                if let Err(error) = previous.apply(&app).await {
                    tracing::warn!("Widget profile rollback failed: {error}");
                    rolled = false;
                }
            }
        }
        return Err(format!(
            "Lỗi khi áp dụng preset ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }

    Ok(true)
}

fn find_preset(id: &str) -> Result<UserPreset, String> {
    load_presets_from_disk()?.into_iter().find(|preset| preset.id == id)
        .ok_or_else(|| format!("Preset {id} không tồn tại"))
}

pub(crate) async fn automatic_profile(app: &AppHandle, state: &AppState, id: &str) -> Result<String, String> {
    let preset = find_preset(id)?;
    let profile = preset.desktop.clone().ok_or("Cần chọn hồ sơ desktop Pro.")?;
    require_pro(state).await?;
    let name = preset.name.clone();
    apply_appearance(preset).await?;
    profile.widgets.apply(app).await?;
    Ok(name)
}

async fn apply_appearance(preset: UserPreset) -> Result<(), String> {
    tokio::task::spawn_blocking(move || -> Result<(), String> {
        let cursor_pack = preset.desktop.as_ref().map(|profile| CursorPack {
            name: preset.name.clone(), paths: profile.cursor_paths.clone(),
        });
        if let Some(pack) = &cursor_pack {
            for (_, path) in &pack.paths {
                if !path.trim().is_empty() {
                    aura_win32::reject_unc_and_ads(path).map_err(|e| e.to_string())?;
                }
            }
            validate_cursor_pack(pack).map_err(|e| e.to_string())?;
        }
        let mode = match preset.theme_mode.as_str() {
            "Light" => AppTheme::Light,
            _ => AppTheme::Dark,
        };
        set_app_theme(mode).map_err(|e| e.to_string())?;

        if let Some((r, g, b)) = parse_hex(&preset.accent_hex) {
            let abgr = rgb_to_abgr(r, g, b, 255);
            set_accent_color(abgr, 0).map_err(|e| e.to_string())?;
        }

        if !preset.wallpaper_path.is_empty() {
            aura_win32::reject_unc_and_ads(&preset.wallpaper_path).map_err(|e| e.to_string())?;
            let wp = PathBuf::from(&preset.wallpaper_path);
            if wp.exists() && wp.is_file() {
                let canonical = wp
                    .canonicalize()
                    .map_err(|e| format!("Không chuẩn hóa được đường dẫn hình nền: {}", e))?;
                let safe_wp = aura_win32::normalize_canonical_local_path(&canonical)
                    .map_err(|e| e.to_string())?;
                set_wallpaper(&safe_wp.to_string_lossy()).map_err(|e| e.to_string())?;
            } else if preset.desktop.is_some() {
                return Err("Không tìm thấy hình nền của hồ sơ.".into());
            }
        }
        if let Some(pack) = &cursor_pack {
            install_cursor_pack(pack).map_err(|e| e.to_string())?;
        }

        Ok(())
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng preset: {}", e))
    .and_then(|result| result)

}

/// Xóa một preset cá nhân
#[tauri::command]
pub fn preset_delete(window: WebviewWindow, id: String) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let _file_guard = PRESETS_LOCK.lock().unwrap_or_else(|e| e.into_inner());
    let mut presets = load_presets_from_disk()?;
    presets.retain(|p| p.id != id);
    save_presets_to_disk(&presets)?;
    Ok(true)
}

async fn require_pro(state: &AppState) -> Result<(), String> {
    let cache = state.license_cache.lock().await;
    if effective_tier(&cache).allows("pro") {
        Ok(())
    } else {
        Err("Hồ sơ desktop yêu cầu AuraDesk Pro.".into())
    }
}

fn chrono_now_string() -> String {
    let now = SystemTime::now()
        .duration_since(SystemTime::UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs();
    format!("{}", now)
}
