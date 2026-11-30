use serde::{Deserialize, Serialize};
use tauri::WebviewWindow;
use aura_win32::cursor::{install_cursor_pack, CursorPack, CURSOR_KEYS};

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Serialize, Deserialize)]
pub struct CursorPackRequest {
    pub name: String,
    pub paths: Vec<(String, String)>,
}

#[tauri::command]
pub async fn cursor_install(
    window: WebviewWindow,
    req: CursorPackRequest,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || {
        let pack = CursorPack {
            name: req.name,
            paths: req.paths,
        };
        install_cursor_pack(&pack).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng cài con trỏ: {:?}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi cài bộ con trỏ ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}

#[tauri::command]
pub fn cursor_get_keys() -> Result<Vec<String>, String> {
    Ok(CURSOR_KEYS.iter().map(|s| s.to_string()).collect())
}
