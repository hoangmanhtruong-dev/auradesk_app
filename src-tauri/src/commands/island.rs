use tauri::{
    AppHandle, Emitter, LogicalPosition, LogicalSize, Manager, Position, Size, WebviewUrl,
    WebviewWindow, WebviewWindowBuilder,
};

use crate::commands::mutation;

const ISLAND_LABEL: &str = "island";
const ALLOWED_ISLAND_WINDOWS: &[&str] = &["main", ISLAND_LABEL];
const COMPACT_WIDTH: f64 = 280.0;
const COMPACT_HEIGHT: f64 = 52.0;
const EXPANDED_WIDTH: f64 = 430.0;
const EXPANDED_HEIGHT: f64 = 255.0;

fn position_top_center(window: &tauri::WebviewWindow, width: f64, y: f64) {
    if let Ok(Some(monitor)) = window.primary_monitor() {
        let scale = monitor.scale_factor();
        let screen_w = (monitor.size().width as f64) / scale;
        let x = ((screen_w - width) / 2.0).max(0.0);
        let _ = window.set_position(Position::Logical(LogicalPosition { x, y }));
    }
}

/// Đồng bộ trạng thái khi cửa sổ nổi `island` bị đóng từ bên ngoài (Alt+F4 / OS close).
pub fn handle_island_window_closed(app: &AppHandle) {
    crate::commands::smart_context::clear_island_game_mode_restore();
    let _ = app.emit(
        "auradesk://island-floating-changed",
        serde_json::json!({ "active": false }),
    );
}

/// Bật cửa sổ Dynamic Island nổi ghim trên màn hình Windows Desktop
#[tauri::command]
pub async fn island_toggle_floating(
    window: WebviewWindow,
    app: AppHandle,
    enable: bool,
) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_ISLAND_WINDOWS)?;
    crate::commands::smart_context::clear_island_game_mode_restore();
    let active = if enable {
        let island_window = if let Some(w) = app.get_webview_window(ISLAND_LABEL) {
            w
        } else {
            let builder = WebviewWindowBuilder::new(
                &app,
                ISLAND_LABEL,
                WebviewUrl::App("index.html#island".into()),
            )
            .title("AuraDesk Island")
            .transparent(true)
            .decorations(false)
            .always_on_top(true)
            .skip_taskbar(true)
            .resizable(false)
            .inner_size(COMPACT_WIDTH, COMPACT_HEIGHT);

            builder.build().map_err(|e| format!("Không tạo được cửa sổ nổi: {}", e))?
        };

        position_top_center(&island_window, COMPACT_WIDTH, 10.0);
        let _ = island_window.set_always_on_top(true);
        let _ = island_window.show();
        let _ = island_window.unminimize();
        true
    } else {
        if let Some(island_window) = app.get_webview_window(ISLAND_LABEL) {
            let _ = island_window.hide();
        }
        false
    };
    let _ = app.emit(
        "auradesk://island-floating-changed",
        serde_json::json!({ "active": active }),
    );
    Ok(active)
}

/// Thay đổi kích thước cửa sổ nổi giữa Compact và Expanded để không chắn chuột
#[tauri::command]
pub async fn island_resize_floating(
    window: WebviewWindow,
    app: AppHandle,
    expanded: bool,
) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_ISLAND_WINDOWS)?;
    if let Some(island_window) = app.get_webview_window(ISLAND_LABEL) {
        let (w, h) = if expanded {
            (EXPANDED_WIDTH, EXPANDED_HEIGHT)
        } else {
            (COMPACT_WIDTH, COMPACT_HEIGHT)
        };
        let _ = island_window.set_size(Size::Logical(LogicalSize { width: w, height: h }));
        position_top_center(&island_window, w, 10.0);
        Ok(true)
    } else {
        Ok(false)
    }
}

/// Kiểm tra trạng thái ghim nổi desktop
#[tauri::command]
pub fn island_is_floating_active(window: WebviewWindow, app: AppHandle) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_ISLAND_WINDOWS)?;
    Ok(app
        .get_webview_window(ISLAND_LABEL)
        .map(|w| w.is_visible().unwrap_or(false))
        .unwrap_or(false))
}

/// Mở hoặc focus lại cửa sổ ứng dụng chính AuraDesk từ Island
#[tauri::command]
pub fn island_open_main_app(window: WebviewWindow, app: AppHandle) -> Result<bool, String> {
    mutation::require_window(&window, ALLOWED_ISLAND_WINDOWS)?;
    if let Some(main) = app.get_webview_window("main") {
        crate::main_window::show(&main).map_err(|error| error.to_string())?;
        Ok(true)
    } else {
        Err("Không tìm thấy cửa sổ chính AuraDesk".to_string())
    }
}
