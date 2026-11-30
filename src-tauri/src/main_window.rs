use tauri::WebviewWindow;

fn set_webview_visible(window: &WebviewWindow, visible: bool) -> tauri::Result<()> {
    // Hiding the parent HWND alone leaves the WebView2 compositor running.
    window.with_webview(move |webview| {
        if let Err(error) = unsafe { webview.controller().SetIsVisible(visible) } {
            tracing::warn!("Could not update main WebView2 visibility: {error}");
        }
    })?;
    set_document_visible(window, visible)
}

pub(crate) fn set_document_visible(window: &WebviewWindow, visible: bool) -> tauri::Result<()> {
    // Controller visibility does not always propagate to the document's
    // visibilityState, so stop page rendering explicitly as well.
    window.eval(if visible {
        "document.documentElement.removeAttribute('data-aura-tray-hidden')"
    } else {
        "document.documentElement.setAttribute('data-aura-tray-hidden', '')"
    })
}

pub(crate) fn hide(window: &WebviewWindow) -> tauri::Result<()> {
    window.hide()?;
    set_webview_visible(window, false)
}

pub(crate) fn show(window: &WebviewWindow) -> tauri::Result<()> {
    window.show()?;
    let _ = window.unminimize();
    set_webview_visible(window, true)?;
    window.set_focus()
}
