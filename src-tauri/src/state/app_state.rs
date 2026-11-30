use std::sync::Arc;
use tauri::State;
use tokio::sync::Mutex;
use aura_win32::backup::BackupEngine;
use aura_win32::coordinator::Coordinator;
use crate::commands::weather::WeatherScheduler;
use crate::store::license::{LicenseCache, StoreLicenseManager};
use crate::commands::cloud::R2Client;

/// Global application state shared across all Tauri commands.
pub struct AppState {
    pub backup: Mutex<BackupEngine>,
    pub coordinator: Coordinator,
    pub(crate) automation: Mutex<crate::commands::automation::Automation>,
    pub(crate) schedule_changed: tokio::sync::Notify,
    pub weather: Mutex<Option<Arc<WeatherScheduler>>>,
    pub store_license: Mutex<Option<StoreLicenseManager>>,
    pub r2_client: Mutex<Option<Arc<R2Client>>>,
    pub license_cache: Mutex<LicenseCache>,
}

impl AppState {
    pub fn new() -> Result<Self, Box<dyn std::error::Error>> {
        let backup = BackupEngine::new().expect("failed to init BackupEngine");
        // Đảm bảo chụp baseline ngay lần đầu chạy trước khi bất kỳ thay đổi nào xảy ra
        let _ = backup.ensure_baseline_captured();

        Ok(Self {
            backup: Mutex::new(backup),
            coordinator: Coordinator::new(),
            automation: Mutex::default(),
            schedule_changed: tokio::sync::Notify::new(),
            weather: Mutex::new(None),
            store_license: Mutex::new(None),
            r2_client: Mutex::new(None),
            license_cache: Mutex::new(LicenseCache::new()?),
        })
    }
}

/// Tauri state type alias for convenient injection.
pub type AppStateHandle<'a> = State<'a, AppState>;
