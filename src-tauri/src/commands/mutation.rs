use aura_win32::coordinator::{TransactionGuard, TransactionState};
use tauri::WebviewWindow;

use crate::state::{AppState, AppStateHandle};

/// Bảo vệ các lệnh đặc quyền chỉ cho phép cửa sổ chính (`main`) gọi, chặn `island` và `desktop-widgets`.
pub fn require_main_window(window: &WebviewWindow) -> Result<(), String> {
    require_window(window, &["main"])
}

/// Chỉ cho phép danh sách nhãn cửa sổ được liệt kê gọi lệnh đặc quyền (ví dụ `&["main", "island"]`).
pub fn require_window(window: &WebviewWindow, allowed: &[&str]) -> Result<(), String> {
    let label = window.label();
    if !allowed.contains(&label) {
        tracing::warn!(
            "Blocked privileged command invocation from unauthorized window '{}' (allowed: {:?})",
            label,
            allowed
        );
        return Err(format!(
            "Cửa sổ '{}' không có quyền thực hiện thao tác hệ thống này",
            label
        ));
    }
    Ok(())
}

/// Bắt đầu một thao tác ghi hệ thống: khóa Coordinator, đảm bảo baseline tồn tại
/// và chụp Undo trước khi bất kỳ registry/wallpaper nào bị thay đổi.
pub async fn begin_apply<'r>(
    state: &AppStateHandle<'r>,
) -> Result<TransactionGuard<'r>, String> {
    begin_apply_on(state.inner(), None).await
}

/// Như `begin_apply`, nhưng chụp thêm trạng thái `desktop.ini` hiện tại của thư mục
/// để Undo có thể trả icon thư mục về đúng trạng thái trước khi áp dụng.
pub async fn begin_apply_for_folder<'r>(
    state: &AppStateHandle<'r>,
    folder_path: &str,
) -> Result<TransactionGuard<'r>, String> {
    begin_apply_on(state.inner(), Some(folder_path)).await
}

/// Phiên bản dùng trực tiếp `&AppState`, cho các hàm không nhận Tauri `State`.
pub async fn begin_apply_on<'r>(
    app_state: &'r AppState,
    folder_path: Option<&str>,
) -> Result<TransactionGuard<'r>, String> {
    let guard = app_state
        .coordinator
        .acquire(TransactionState::Applying)
        .map_err(|e| e.to_string())?;

    let backup = app_state.backup.lock().await;
    backup
        .ensure_baseline_captured()
        .map_err(|e| format!("Không chụp được baseline: {}", e))?;
    if let Some(folder) = folder_path {
        backup
            .record_folder_snapshot(folder)
            .map_err(|e| format!("Không chụp được trạng thái thư mục: {}", e))?;
        backup
            .capture_undo_state_for_folder(folder)
            .map_err(|e| format!("Không chụp được Undo cho thư mục: {}", e))?;
    } else {
        backup
            .capture_undo_state()
            .map_err(|e| format!("Không chụp được Undo: {}", e))?;
    }

    Ok(guard)
}

/// Hoàn tác thao tác vừa lỗi và trả về `true` nếu khôi phục thành công trọn vẹn.
pub async fn rollback_last(state: &AppStateHandle<'_>) -> bool {
    rollback_last_on(state.inner()).await
}

/// Phiên bản dùng trực tiếp `&AppState`. Ghi log nếu rollback gặp sự cố thay vì nuốt lỗi im lặng.
pub async fn rollback_last_on(app_state: &AppState) -> bool {
    let backup = app_state.backup.lock().await;
    match backup.restore_undo_state() {
        Ok(report) if report.success => true,
        Ok(report) => {
            tracing::warn!("Rollback hoàn tất một phần: {:?}", report.failed_items);
            false
        }
        Err(err) => {
            tracing::error!("Rollback thất bại: {}", err);
            false
        }
    }
}

/// Chuỗi chú thích trung thực về kết quả rollback để gắn vào thông báo lỗi gửi UI.
pub fn rollback_status_suffix(rolled_back: bool) -> &'static str {
    if rolled_back {
        "đã hoàn tác"
    } else {
        "hoàn tác gặp sự cố — hãy dùng Khôi phục gốc nếu cần"
    }
}


/// Đổi chế độ Sáng/Tối của Windows trong một giao dịch (lưu điểm Undo, tự hoàn tác nếu lỗi).
/// Dùng chung cho menu khay hệ thống và Lịch Sáng/Tối.
pub async fn apply_app_theme_on(
    app_state: &AppState,
    target: aura_win32::theme::AppTheme,
) -> Result<(), String> {
    let _guard = begin_apply_on(app_state, None).await?;
    let result = tokio::task::spawn_blocking(move || aura_win32::theme::set_app_theme(target)).await;
    let error = match result {
        Ok(Ok(())) => return Ok(()),
        Ok(Err(err)) => err.to_string(),
        Err(err) => format!("lỗi luồng: {err}"),
    };
    let rolled = rollback_last_on(app_state).await;
    Err(format!("Đổi giao diện thất bại ({}): {error}", rollback_status_suffix(rolled)))
}
