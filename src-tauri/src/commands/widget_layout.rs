use serde::{Deserialize, Serialize};
use tauri::{AppHandle, Manager};

use super::{omni_widgets, widgets};

#[derive(Debug, Clone, Serialize, Deserialize)]
pub(crate) struct WidgetLayout {
    pub bento: BentoLayout,
    pub omni: omni_widgets::OmniLayout,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub(crate) struct BentoLayout {
    pub is_enabled: bool,
    pub flipclock_enabled: bool,
    pub weather_enabled: bool,
    pub quick_note_enabled: bool,
    pub pomodoro_enabled: bool,
    pub opacity: f32,
}

impl WidgetLayout {
    pub(crate) fn capture(app: &AppHandle) -> Result<Self, String> {
        let config = widgets::load_config();
        let is_enabled = match app.get_webview_window("desktop-widgets") {
            Some(window) => window.is_visible().map_err(|error| error.to_string())?,
            None => false,
        };
        Ok(Self {
            bento: BentoLayout {
                is_enabled,
                flipclock_enabled: config.flipclock_enabled,
                weather_enabled: config.weather_enabled,
                quick_note_enabled: config.quick_note_enabled,
                pomodoro_enabled: config.pomodoro_enabled,
                opacity: config.opacity,
            },
            omni: omni_widgets::snapshot(app)?,
        })
    }

    pub(crate) async fn apply(self, app: &AppHandle) -> Result<(), String> {
        let host_app = app.clone();
        tokio::task::spawn_blocking(move || omni_widgets::apply_layout(&host_app, self.omni))
            .await
            .map_err(|error| error.to_string())??;

        let layout = self.bento;
        let config = tokio::task::spawn_blocking(move || {
            let mut config = widgets::load_config();
            config.is_enabled = layout.is_enabled;
            config.flipclock_enabled = layout.flipclock_enabled;
            config.weather_enabled = layout.weather_enabled;
            config.quick_note_enabled = layout.quick_note_enabled;
            config.pomodoro_enabled = layout.pomodoro_enabled;
            config.opacity = layout.opacity.clamp(0.2, 1.0);
            widgets::save_config_to_disk(&config)?;
            Ok::<_, String>(config)
        })
        .await
        .map_err(|error| error.to_string())??;
        widgets::set_layer(app, config)?;
        Ok(())
    }
}
