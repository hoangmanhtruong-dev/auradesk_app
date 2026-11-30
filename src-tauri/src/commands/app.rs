use aura_win32::backup::{BackupEngine, RestoreReport, SNAPSHOT_VERSION};
use aura_win32::coordinator::TransactionState;
use serde::{Deserialize, Serialize};
use tauri::{AppHandle, Manager, WebviewWindow};

use crate::commands::catalog::resolve_library_dir;
use crate::commands::lockscreen::sync_lockscreen_from_registry_best_effort;
use crate::commands::mutation;
use crate::commands::weather::{load_weather_config, save_weather_config};
use crate::state::app_state::{AppState, AppStateHandle};

#[derive(Debug, Serialize, Deserialize)]
pub struct AppInitResponse {
    pub backup_exists: bool,
    pub version: String,
    pub baseline_version: u32,
    pub baseline_created_at: String,
    pub baseline_legacy: bool,
    pub snapshot_version: u32,
    pub library_dir: String,
}

fn build_init_response(backup: &BackupEngine, library_dir: String) -> Result<AppInitResponse, String> {
    let info = backup.baseline_info().map_err(|e| e.to_string())?;
    let (baseline_version, baseline_created_at) = info.unwrap_or((0, String::new()));
    Ok(AppInitResponse {
        backup_exists: backup.has_prior_backup(),
        version: env!("CARGO_PKG_VERSION").to_string(),
        baseline_version,
        baseline_created_at,
        baseline_legacy: baseline_version > 0 && baseline_version < SNAPSHOT_VERSION,
        snapshot_version: SNAPSHOT_VERSION,
        library_dir,
    })
}

/// Khởi tạo ứng dụng: kiểm tra backup đã tồn tại chưa, đảm bảo baseline được chụp an toàn.
#[tauri::command]
pub async fn app_init(
    app: AppHandle,
    state: AppStateHandle<'_>,
) -> Result<AppInitResponse, String> {
    let library_path = resolve_library_dir(&app);
    // assetProtocol chỉ mở sẵn thư mục dữ liệu AuraDesk; thư viện (khác nhau giữa dev và MSIX) được cấp lúc chạy.
    if let Err(err) = app.asset_protocol_scope().allow_directory(&library_path, true) {
        tracing::warn!("Không cấp được quyền asset cho thư viện: {err}");
    }
    let library_dir = library_path.to_string_lossy().to_string();
    let backup = state.backup.lock().await;
    backup.ensure_baseline_captured().map_err(|e| e.to_string())?;
    build_init_response(&backup, library_dir)
}

pub(crate) async fn panic_revert_internal(state: &AppState) -> Result<RestoreReport, String> {
    let _guard = state
        .coordinator
        .acquire(TransactionState::Reverting)
        .map_err(|e| e.to_string())?;

    {
        let weather = state.weather.lock().await;
        if let Some(scheduler) = weather.as_ref() {
            scheduler.stop();
        }
    }

    let mut config = load_weather_config();
    if config.auto_apply || config.last_applied_state.is_some() {
        config.auto_apply = false;
        config.last_applied_state = None;
        save_weather_config(&config)?;
    }

    let report = {
        let backup = state.backup.lock().await;
        tokio::task::block_in_place(|| {
            let report = backup.restore_original_state().map_err(|e| e.to_string())?;
            if report.success {
                backup.clear_undo_backup().map_err(|e| e.to_string())?;
            }
            Ok::<RestoreReport, String>(report)
        })?
    };

    // Đồng bộ lại ảnh Lock Screen qua WinRT nếu snapshot có LockScreenImagePath hợp lệ
    sync_lockscreen_from_registry_best_effort().await;

    Ok(report)
}

pub(crate) async fn undo_apply_internal(app: &AppHandle, state: &AppState) -> Result<RestoreReport, String> {
    let _guard = state
        .coordinator
        .acquire(TransactionState::Reverting)
        .map_err(|e| e.to_string())?;

    let (mut report, widgets) = {
        let backup = state.backup.lock().await;
        tokio::task::block_in_place(|| {
            let widgets = backup.undo_widget_layout().map_err(|e| e.to_string())?
                .map(serde_json::from_value::<super::widget_layout::WidgetLayout>)
                .transpose().map_err(|e| e.to_string())?;
            let report = backup.restore_undo_state().map_err(|e| e.to_string())?;
            Ok::<_, String>((report, widgets))
        })?
    };

    if let Some(layout) = widgets {
        match layout.apply(app).await {
            Ok(()) => report.restored_items.push("widget_layout".into()),
            Err(error) => {
                report.success = false;
                report.failed_items.push(format!("widget_layout: {error}"));
            }
        }
    }
    if report.success {
        state.backup.lock().await.clear_undo_backup().map_err(|e| e.to_string())?;
    }
    sync_lockscreen_from_registry_best_effort().await;
    Ok(report)
}

/// 1-Click Panic Revert: khôi phục nguyên trạng toàn bộ hệ thống từ backup_state.json.
#[tauri::command]
pub async fn app_panic_revert(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> Result<RestoreReport, String> {
    mutation::require_main_window(&window)?;
    panic_revert_internal(state.inner()).await
}

/// Hoàn tác lần áp dụng gần nhất (Single-step Undo từ undo_state.json).
#[tauri::command]
pub async fn app_undo_apply(
    window: WebviewWindow,
    app: AppHandle,
    state: AppStateHandle<'_>,
) -> Result<RestoreReport, String> {
    mutation::require_window(&window, &["main", "island"])?;
    undo_apply_internal(&app, state.inner()).await
}

/// Kiểm tra xem có bản sao lưu Undo để hoàn tác hay không.
#[tauri::command]
pub async fn app_has_undo(state: AppStateHandle<'_>) -> Result<bool, String> {
    let backup = state.backup.lock().await;
    Ok(backup.has_undo_backup())
}

/// Chụp lại baseline từ trạng thái Windows hiện tại.
#[tauri::command]
pub async fn app_reset_baseline(
    window: WebviewWindow,
    app: AppHandle,
    confirmation: String,
    state: AppStateHandle<'_>,
) -> Result<AppInitResponse, String> {
    mutation::require_main_window(&window)?;
    if confirmation != "RESET_BASELINE" {
        return Err("Xác nhận không hợp lệ để đặt lại baseline".to_string());
    }
    let _guard = state
        .coordinator
        .acquire(TransactionState::Syncing)
        .map_err(|e| e.to_string())?;

    let library_path = resolve_library_dir(&app);
    // assetProtocol chỉ mở sẵn thư mục dữ liệu AuraDesk; thư viện (khác nhau giữa dev và MSIX) được cấp lúc chạy.
    if let Err(err) = app.asset_protocol_scope().allow_directory(&library_path, true) {
        tracing::warn!("Không cấp được quyền asset cho thư viện: {err}");
    }
    let library_dir = library_path.to_string_lossy().to_string();
    let backup = state.backup.lock().await;
    backup.reset_baseline().map_err(|e| e.to_string())?;
    build_init_response(&backup, library_dir)
}

/// Mở hộp thoại chọn tệp ảnh bằng rfd không làm thay đổi hình nền ngay
#[tauri::command]
pub async fn app_pick_image_file(window: WebviewWindow) -> Result<Option<String>, String> {
    mutation::require_main_window(&window)?;
    let file = rfd::AsyncFileDialog::new()
        .add_filter(crate::commands::settings::l("Hình ảnh", "Images"), &["png", "jpg", "jpeg", "bmp", "webp"])
        .set_title(crate::commands::settings::l("Chọn tệp hình ảnh", "Choose an image file"))
        .pick_file()
        .await;

    if let Some(handle) = file {
        Ok(Some(handle.path().to_string_lossy().to_string()))
    } else {
        Ok(None)
    }
}
