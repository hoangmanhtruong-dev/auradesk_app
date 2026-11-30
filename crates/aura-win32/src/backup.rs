use crate::{AuraWin32Error, Result};
use crate::catalog::REQUIRED_CURSOR_ROLES;
use crate::icon::{restore_folder_icon, FolderBackupEntry};
use crate::registry::*;
use serde::{Deserialize, Serialize};
use std::collections::HashMap;
use std::path::{Path, PathBuf};
use windows::Win32::UI::WindowsAndMessaging::*;

fn to_wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

/// Phiên bản schema snapshot hiện tại. Version 4 bổ sung trạng thái thông báo
/// (Focus Mode) ngoài các trường của version 3.
pub const SNAPSHOT_VERSION: u32 = 4;

const EXPLORER_ACCENT_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
const LOCKSCREEN_CSP_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\PersonalizationCSP";
const EXPLORER_ADVANCED_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
const PUSH_NOTIFICATIONS_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
const NOTIFICATION_SETTINGS_KEY: &str =
    r"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
const SOUND_EVENTS: &[&str] = &[
    "DeviceConnect",
    "DeviceDisconnect",
    "Notification.Default",
    "EmptyRecycleBin",
    "SystemAsterisk",
    "SystemHand",
];

/// Kết quả khôi phục từng nhóm trạng thái. `success` chỉ true khi không có mục nào lỗi.
#[derive(Debug, Clone, Default, Serialize, Deserialize)]
pub struct RestoreReport {
    pub success: bool,
    pub restored_items: Vec<String>,
    pub failed_items: Vec<String>,
}

impl RestoreReport {
    fn mark_restored(&mut self, item: impl Into<String>) {
        self.restored_items.push(item.into());
    }

    fn mark_failed(&mut self, item: impl Into<String>, error: impl std::fmt::Display) {
        self.failed_items.push(format!("{}: {}", item.into(), error));
    }

    fn finish(mut self) -> Self {
        self.success = self.failed_items.is_empty();
        self
    }
}

impl SystemSnapshot {
    /// Snapshot cũ (version < 3) chưa có các trường mở rộng nên không thể
    /// khôi phục accent Explorer, lock screen, HideIcons hay sound scheme.
    pub fn is_legacy(&self) -> bool {
        self.explorer_accent_values.is_empty()
            && self.lockscreen_csp_values.is_empty()
            && self.advanced_values.is_empty()
            && self.notification_values.is_empty()
            && self.sound_scheme_values.is_empty()
    }
}

/// Trạng thái hệ thống chụp ảnh trước khi AuraDesk can thiệp lần đầu.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SystemSnapshot {
    #[serde(default)]
    pub wallpaper_path: String,
    #[serde(default)]
    pub personalize_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub dwm_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub cursor_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub folder_backups: Vec<FolderBackupEntry>,
    #[serde(default)]
    pub explorer_accent_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub lockscreen_csp_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub advanced_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub notification_values: HashMap<String, Option<RegistryValue>>,
    #[serde(default)]
    pub sound_scheme_values: HashMap<String, Option<RegistryValue>>,

    // Compatibility fields for version 1
    #[serde(default)]
    pub accent_color_menu: Option<u32>,
    #[serde(default)]
    pub system_uses_light_theme: Option<u32>,
    #[serde(default)]
    pub apps_use_light_theme: Option<u32>,
    #[serde(default)]
    pub cursors: Option<HashMap<String, String>>,
}

/// File backup_state.json lưu toàn bộ trạng thái gốc của Windows.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct BackupState {
    pub created_at: String,
    pub version: u32,
    pub system: SystemSnapshot,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub widget_layout: Option<serde_json::Value>,
}

/// Động cơ backup & khôi phục nguyên trạng (Panic Revert & Undo).
pub struct BackupEngine {
    #[allow(dead_code)]
    backup_dir: PathBuf,
    backup_path: PathBuf,
    undo_path: PathBuf,
}

/// Ghi tệp an toàn theo kiểu atomic (ghi tệp tạm trong cùng thư mục rồi thay thế tệp đích).
pub fn write_file_atomic(target: &Path, content: &[u8]) -> Result<()> {
    let parent = target.parent().unwrap_or_else(|| Path::new("."));
    std::fs::create_dir_all(parent).map_err(AuraWin32Error::Io)?;
    let file_name = target
        .file_name()
        .and_then(|n| n.to_str())
        .unwrap_or("state.json");
    let tmp_name = format!(
        ".{}.{}.{}.tmp",
        file_name,
        std::process::id(),
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|d| d.as_nanos())
            .unwrap_or(0)
    );
    let tmp_path = parent.join(tmp_name);
    {
        use std::io::Write;
        let mut f = std::fs::File::create(&tmp_path).map_err(AuraWin32Error::Io)?;
        f.write_all(content).map_err(AuraWin32Error::Io)?;
        let _ = f.sync_all();
    }
    // Trên Windows std::fs::rename có thể báo lỗi nếu tệp đích tồn tại trên một số FS -> remove fallback an toàn.
    if std::fs::rename(&tmp_path, target).is_err() {
        if target.exists() {
            let _ = std::fs::remove_file(target);
        }
        std::fs::rename(&tmp_path, target).map_err(|e| {
            let _ = std::fs::remove_file(&tmp_path);
            AuraWin32Error::Io(e)
        })?;
    }
    Ok(())
}

impl BackupEngine {
    /// Tạo BackupEngine, đảm bảo thư mục `%LocalAppData%\AuraDesk` tồn tại.
    pub fn new() -> Result<Self> {
        let local_app_data = std::env::var("LOCALAPPDATA")
            .map_err(|_| AuraWin32Error::InvalidState("LOCALAPPDATA not found".into()))?;
        let backup_dir = PathBuf::from(local_app_data).join("AuraDesk");
        Self::with_dir(backup_dir)
    }

    /// Tạo BackupEngine với thư mục chỉ định (phục vụ unit test cô lập).
    pub fn with_dir(backup_dir: PathBuf) -> Result<Self> {
        std::fs::create_dir_all(&backup_dir).map_err(AuraWin32Error::Io)?;
        let backup_path = backup_dir.join("backup_state.json");
        let undo_path = backup_dir.join("undo_state.json");
        Ok(Self {
            backup_dir,
            backup_path,
            undo_path,
        })
    }

    /// Đảm bảo baseline đã được chụp trước lần can thiệp đầu tiên. Không bao giờ ghi đè nếu đã tồn tại.
    pub fn ensure_baseline_captured(&self) -> Result<()> {
        if !self.has_prior_backup() {
            let initial = self.capture_initial_state()?;
            self.save_backup(&initial)?;
        }
        Ok(())
    }

    /// Chụp lại baseline từ trạng thái hiện tại và lưu bản cũ thành file `.bak`.
    /// Dùng khi baseline cũ bị nhiễm hoặc được tạo bởi schema lỗi thời.
    pub fn reset_baseline(&self) -> Result<BackupState> {
        if self.backup_path.exists() {
            let stamp = std::time::SystemTime::now()
                .duration_since(std::time::UNIX_EPOCH)
                .map(|d| d.as_secs())
                .unwrap_or(0);
            let archived = self.backup_dir.join(format!("backup_state.{}.bak.json", stamp));
            std::fs::copy(&self.backup_path, &archived).map_err(AuraWin32Error::Io)?;
        }

        let fresh = self.capture_initial_state()?;
        self.save_backup(&fresh)?;
        self.clear_undo_backup()?;
        Ok(fresh)
    }

    /// Trả về (version, created_at) của baseline hiện có, nếu có.
    pub fn baseline_info(&self) -> Result<Option<(u32, String)>> {
        if !self.has_prior_backup() {
            return Ok(None);
        }
        let state = Self::load_backup(&self.backup_path)?;
        Ok(Some((state.version, state.created_at)))
    }

    /// Kiểm tra đã có bản backup Undo (trước lần Apply gần nhất) chưa.
    pub fn has_undo_backup(&self) -> bool {
        self.undo_path.exists()
    }

    /// Chụp trạng thái hiện tại làm điểm khôi phục Undo cho lần Apply tiếp theo.
    pub fn capture_undo_state(&self) -> Result<()> {
        self.write_undo_state(None, None)
    }

    /// Như `capture_undo_state`, nhưng kèm trạng thái hiện tại của một thư mục
    /// để Undo có thể trả icon thư mục về đúng trạng thái trước khi áp dụng.
    pub fn capture_undo_state_for_folder(&self, folder_path: &str) -> Result<()> {
        self.write_undo_state(Some(folder_path), None)
    }

    pub fn capture_profile_undo(&self, widget_layout: serde_json::Value) -> Result<()> {
        self.write_undo_state(None, Some(widget_layout))
    }

    pub fn undo_widget_layout(&self) -> Result<Option<serde_json::Value>> {
        Ok(Self::load_backup(&self.undo_path)?.widget_layout)
    }

    fn write_undo_state(&self, folder_path: Option<&str>, widget_layout: Option<serde_json::Value>) -> Result<()> {
        let mut current = self.capture_initial_state()?;
        current.widget_layout = widget_layout;
        if let Some(folder) = folder_path {
            let trimmed = folder.trim().trim_end_matches(['\\', '/']);
            if !trimmed.is_empty() {
                let entry = crate::icon::capture_folder_state(trimmed)?;
                current
                    .system
                    .folder_backups
                    .retain(|f| !f.folder_path.eq_ignore_ascii_case(&entry.folder_path));
                current.system.folder_backups.push(entry);
            }
        }
        let json = serde_json::to_string_pretty(&current).map_err(AuraWin32Error::Serialization)?;
        write_file_atomic(&self.undo_path, json.as_bytes())?;
        Ok(())
    }

    /// Xóa snapshot Undo (dùng sau khi Panic Revert thành công).
    pub fn clear_undo_backup(&self) -> Result<()> {
        if self.undo_path.exists() {
            std::fs::remove_file(&self.undo_path).map_err(AuraWin32Error::Io)?;
        }
        Ok(())
    }

    /// Khôi phục trạng thái ngay trước lần Apply gần nhất (Undo).
    pub fn restore_undo_state(&self) -> Result<RestoreReport> {
        if !self.has_undo_backup() {
            return Err(AuraWin32Error::InvalidState("No undo snapshot found".into()));
        }
        let state = Self::load_backup(&self.undo_path)?;
        self.restore_from_state(&state)
    }

    /// Chụp snapshot hiện trạng thư mục nếu chưa có trong baseline
    pub fn record_folder_snapshot(&self, folder_path: &str) -> Result<()> {
        self.ensure_baseline_captured()?;
        let mut state = Self::load_backup(&self.backup_path)?;
        let trimmed = folder_path.trim().trim_end_matches(['\\', '/']);
        if !state.system.folder_backups.iter().any(|f| f.folder_path.eq_ignore_ascii_case(trimmed)) {
            let entry = crate::icon::capture_folder_state(trimmed)?;
            state.system.folder_backups.push(entry);
            self.save_backup(&state)?;
        }
        Ok(())
    }

    /// Chụp ảnh trạng thái hiện tại của Windows (wallpaper, personalize, DWM, 15 roles cursor).
    pub fn capture_initial_state(&self) -> Result<BackupState> {
        // --- Wallpaper ---
        let wallpaper_path = {
            let key = open_hkcu_key(r"Control Panel\Desktop", false)?;
            match get_registry_string(&key, "WallPaper") {
                Ok(v) => v,
                Err(_) => String::new(),
            }
        };

        // --- Personalize (Light/Dark mode & ColorPrevalence) ---
        let subkey_personalize = r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        let mut personalize_values = HashMap::new();
        for name in &["SystemUsesLightTheme", "AppsUseLightTheme", "ColorPrevalence"] {
            personalize_values.insert(name.to_string(), read_value(subkey_personalize, name)?);
        }

        // --- DWM (AccentColor, AccentColorInactive, ColorPrevalence) ---
        let subkey_dwm = r"Software\Microsoft\Windows\DWM";
        let mut dwm_values = HashMap::new();
        for name in &["AccentColor", "AccentColorInactive", "ColorPrevalence"] {
            dwm_values.insert(name.to_string(), read_value(subkey_dwm, name)?);
        }

        // --- Explorer Accent (AccentColorMenu, StartColorMenu, AccentPalette) ---
        let mut explorer_accent_values = HashMap::new();
        for name in &["AccentColorMenu", "StartColorMenu", "AccentPalette"] {
            explorer_accent_values.insert(name.to_string(), read_value(EXPLORER_ACCENT_KEY, name)?);
        }

        // --- Lock Screen CSP (được lockscreen_set_image ghi thêm) ---
        let mut lockscreen_csp_values = HashMap::new();
        for name in &["LockScreenImagePath", "LockScreenImageUrl"] {
            lockscreen_csp_values.insert(name.to_string(), read_value(LOCKSCREEN_CSP_KEY, name)?);
        }

        // --- Explorer Advanced (HideIcons do Smart OLED Care ghi) ---
        let mut advanced_values = HashMap::new();
        for name in &["HideIcons"] {
            advanced_values.insert(name.to_string(), read_value(EXPLORER_ADVANCED_KEY, name)?);
        }

        // --- Thông báo (Focus Mode ghi ToastEnabled + NOC_GLOBAL_SETTING_TOASTS_ENABLED) ---
        let mut notification_values = HashMap::new();
        for name in &["ToastEnabled"] {
            notification_values.insert(name.to_string(), read_value(PUSH_NOTIFICATIONS_KEY, name)?);
        }
        for name in &["NOC_GLOBAL_SETTING_TOASTS_ENABLED"] {
            notification_values
                .insert(name.to_string(), read_value(NOTIFICATION_SETTINGS_KEY, name)?);
        }

        // --- Sound scheme (giá trị mặc định của từng event .Current) ---
        let mut sound_scheme_values = HashMap::new();
        for event in SOUND_EVENTS {
            let subkey = format!(r"AppEvents\Schemes\Apps\.Default\{}\.Current", event);
            sound_scheme_values.insert((*event).to_string(), read_value(&subkey, "")?);
        }

        // --- 15 khóa con trỏ trong HKCU\Control Panel\Cursors ---
        let subkey_cursors = r"Control Panel\Cursors";
        let mut cursor_values = HashMap::new();
        for &name in REQUIRED_CURSOR_ROLES {
            cursor_values.insert(name.to_string(), read_value(subkey_cursors, name)?);
        }

        let created_at = std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|d| d.as_secs().to_string())
            .unwrap_or_else(|_| "0".to_string());

        Ok(BackupState {
            widget_layout: None,
            created_at,
            version: SNAPSHOT_VERSION,
            system: SystemSnapshot {
                wallpaper_path,
                personalize_values,
                dwm_values,
                cursor_values,
                folder_backups: Vec::new(),
                explorer_accent_values,
                lockscreen_csp_values,
                advanced_values,
                notification_values,
                sound_scheme_values,
                accent_color_menu: None,
                system_uses_light_theme: None,
                apps_use_light_theme: None,
                cursors: None,
            },
        })
    }

    /// Lưu BackupState ra file JSON theo kiểu atomic (tránh hỏng file nếu mất điện/crash).
    pub fn save_backup(&self, state: &BackupState) -> Result<()> {
        let json = serde_json::to_string_pretty(state).map_err(AuraWin32Error::Serialization)?;
        write_file_atomic(&self.backup_path, json.as_bytes())?;
        Ok(())
    }

    /// Đọc BackupState từ đường dẫn file chỉ định.
    pub fn load_backup(path: &Path) -> Result<BackupState> {
        let json = std::fs::read_to_string(path).map_err(AuraWin32Error::Io)?;
        serde_json::from_str(&json).map_err(AuraWin32Error::Serialization)
    }

    /// Kiểm tra file backup đã tồn tại chưa.
    pub fn has_prior_backup(&self) -> bool {
        self.backup_path.exists()
    }

    /// Khôi phục nguyên trạng toàn bộ hệ thống từ backup (1-Click Panic Revert).
    /// Trả về báo cáo chi tiết: một mục lỗi không chặn các mục còn lại.
    pub fn restore_original_state(&self) -> Result<RestoreReport> {
        if !self.has_prior_backup() {
            return Err(AuraWin32Error::PanicRevert(
                "No backup found to revert".into(),
            ));
        }
        let state = Self::load_backup(&self.backup_path)?;
        self.restore_from_state(&state)
    }

    /// Khôi phục nội dung từ một snapshot đã lưu (dùng chung cho Baseline và Undo).
    pub fn restore_from_state(&self, state: &BackupState) -> Result<RestoreReport> {
        let mut report = RestoreReport::default();

        // 1. Restore wallpaper (bỏ qua nếu baseline không có đường dẫn).
        if !state.system.wallpaper_path.trim().is_empty() {
            match restore_wallpaper(&state.system.wallpaper_path) {
                Ok(()) => report.mark_restored("wallpaper"),
                Err(e) => report.mark_failed("wallpaper", e),
            }
        }

        // 2. Personalize (Light/Dark + ColorPrevalence)
        if !state.system.personalize_values.is_empty() {
            restore_registry_map(
                &mut report,
                "personalize",
                r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                &state.system.personalize_values,
            );
        } else if let (Some(sys), Some(apps)) = (state.system.system_uses_light_theme, state.system.apps_use_light_theme) {
            // Version 1 fallback
            match open_hkcu_key(r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", true) {
                Ok(key) => {
                    let mut ok = true;
                    if let Err(e) = set_registry_dword(&key, "SystemUsesLightTheme", sys) {
                        report.mark_failed("personalize\\SystemUsesLightTheme", e);
                        ok = false;
                    }
                    if let Err(e) = set_registry_dword(&key, "AppsUseLightTheme", apps) {
                        report.mark_failed("personalize\\AppsUseLightTheme", e);
                        ok = false;
                    }
                    if ok {
                        report.mark_restored("personalize");
                    }
                }
                Err(e) => report.mark_failed("personalize", e),
            }
        }

        // 3. DWM accent
        if !state.system.dwm_values.is_empty() {
            restore_registry_map(
                &mut report,
                "dwm",
                r"Software\Microsoft\Windows\DWM",
                &state.system.dwm_values,
            );
        } else if let Some(color) = state.system.accent_color_menu {
            // Version 1 fallback
            match open_hkcu_key(r"Software\Microsoft\Windows\DWM", true) {
                Ok(key) => match set_registry_dword(&key, "AccentColor", color) {
                    Ok(()) => {
                        let _ = set_registry_dword(&key, "AccentColorInactive", color);
                        report.mark_restored("dwm");
                    }
                    Err(e) => report.mark_failed("dwm\\AccentColor", e),
                },
                Err(e) => report.mark_failed("dwm", e),
            }
        }

        // 4. Explorer accent (Start menu / accent palette)
        restore_registry_map(
            &mut report,
            "explorer_accent",
            EXPLORER_ACCENT_KEY,
            &state.system.explorer_accent_values,
        );

        // 5. Lock Screen CSP
        restore_registry_map(
            &mut report,
            "lockscreen_csp",
            LOCKSCREEN_CSP_KEY,
            &state.system.lockscreen_csp_values,
        );

        // 6. Explorer Advanced (HideIcons / Smart OLED Care)
        restore_registry_map(
            &mut report,
            "explorer_advanced",
            EXPLORER_ADVANCED_KEY,
            &state.system.advanced_values,
        );
        if !state.system.advanced_values.is_empty() {
            crate::theme::send_setting_change("ShellState");
        }

        // 7. Thông báo (Focus Mode)
        if !state.system.notification_values.is_empty() {
            let mut ok = true;
            for (name, value) in &state.system.notification_values {
                let subkey = match name.as_str() {
                    "ToastEnabled" => PUSH_NOTIFICATIONS_KEY,
                    "NOC_GLOBAL_SETTING_TOASTS_ENABLED" => NOTIFICATION_SETTINGS_KEY,
                    _ => continue,
                };
                if let Err(e) = restore_value(subkey, name, value) {
                    report.mark_failed(format!("notifications\\{}", name), e);
                    ok = false;
                }
            }
            if ok {
                report.mark_restored("notifications");
            }
        }

        // 8. Sound scheme (mỗi event là một subkey riêng)
        if !state.system.sound_scheme_values.is_empty() {
            let mut ok = true;
            for (event, value) in &state.system.sound_scheme_values {
                let subkey = format!(r"AppEvents\Schemes\Apps\.Default\{}\.Current", event);
                if let Err(e) = restore_value(&subkey, "", value) {
                    report.mark_failed(format!("sound_scheme\\{}", event), e);
                    ok = false;
                }
            }
            if ok {
                report.mark_restored("sound_scheme");
            }
        }

        // 8. Cursor
        if !state.system.cursor_values.is_empty() {
            restore_registry_map(
                &mut report,
                "cursor",
                r"Control Panel\Cursors",
                &state.system.cursor_values,
            );
        } else if let Some(cursors) = &state.system.cursors {
            // Version 1 fallback
            match open_hkcu_key(r"Control Panel\Cursors", true) {
                Ok(key) => {
                    let mut ok = true;
                    for (name, path) in cursors {
                        if let Err(e) = set_registry_string(&key, name, path) {
                            report.mark_failed(format!("cursor\\{}", name), e);
                            ok = false;
                        }
                    }
                    if ok {
                        report.mark_restored("cursor");
                    }
                }
                Err(e) => report.mark_failed("cursor", e),
            }
        }

        // 9. Folder icons
        if !state.system.folder_backups.is_empty() {
            let mut ok = true;
            for folder_entry in &state.system.folder_backups {
                if let Err(e) = restore_folder_icon(folder_entry) {
                    report.mark_failed(format!("folder:{}", folder_entry.folder_path), e);
                    ok = false;
                }
            }
            if ok {
                report.mark_restored("folder_icons");
            }
        }

        // 10. Notify Windows. Đây là best-effort, không làm hỏng kết quả registry.
        crate::theme::send_setting_change("ImmersiveColorSet");
        crate::theme::send_setting_change("Environment");
        report.mark_restored("notify_shell");
        let _ = apply_cursor_change();

        Ok(report.finish())
    }
}

/// Khôi phục toàn bộ value trong một map registry và ghi báo cáo theo nhóm.
fn restore_registry_map(
    report: &mut RestoreReport,
    label: &str,
    subkey: &str,
    values: &HashMap<String, Option<RegistryValue>>,
) {
    if values.is_empty() {
        return;
    }
    let mut ok = true;
    for (name, value) in values {
        if let Err(e) = restore_value(subkey, name, value) {
            report.mark_failed(format!("{}\\{}", label, name), e);
            ok = false;
        }
    }
    if ok {
        report.mark_restored(label);
    }
}

/// Khôi phục hình nền desktop.
fn restore_wallpaper(path: &str) -> Result<()> {
    if path.is_empty() {
        return Ok(());
    }
    let wide = to_wide(path);
    unsafe {
        // Theo tài liệu Win32, uiParam của SPI_SETDESKWALLPAPER phải bằng 0.
        SystemParametersInfoW(
            SPI_SETDESKWALLPAPER,
            0,
            Some(wide.as_ptr() as *mut std::ffi::c_void),
            SPIF_UPDATEINIFILE | SPIF_SENDCHANGE,
        )
        .map_err(|e| AuraWin32Error::Win32(e.code().0 as i32, "SystemParametersInfoW SPI_SETDESKWALLPAPER".into()))?;
    }
    Ok(())
}

/// Gọi SPI_SETCURSORS để áp dụng bộ con trỏ mới ngay lập tức.
fn apply_cursor_change() -> Result<()> {
    unsafe {
        // SPI_SETCURSORS yêu cầu fWinIni = 0; truyền SPIF_UPDATEINIFILE sẽ khiến Windows trả về FALSE (code 0).
        let _ = SystemParametersInfoW(
            SPI_SETCURSORS,
            0,
            None,
            SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0),
        );
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    fn temp_backup_dir(tag: &str) -> PathBuf {
        let dir = std::env::temp_dir().join(format!(
            "auradesk_backup_test_{}_{}",
            tag,
            std::process::id()
        ));
        let _ = std::fs::remove_dir_all(&dir);
        dir
    }

    fn sample_state(version: u32) -> BackupState {
        BackupState {
            widget_layout: None,
            created_at: "1700000000".to_string(),
            version,
            system: SystemSnapshot {
                wallpaper_path: String::new(),
                personalize_values: HashMap::new(),
                dwm_values: HashMap::new(),
                cursor_values: HashMap::new(),
                folder_backups: Vec::new(),
                explorer_accent_values: HashMap::new(),
                lockscreen_csp_values: HashMap::new(),
                advanced_values: HashMap::new(),
                notification_values: HashMap::new(),
                sound_scheme_values: HashMap::new(),
                accent_color_menu: None,
                system_uses_light_theme: None,
                apps_use_light_theme: None,
                cursors: None,
            },
        }
    }

    #[test]
    fn atomic_save_and_load_roundtrip() {
        let dir = temp_backup_dir("roundtrip");
        let engine = BackupEngine::with_dir(dir.clone()).unwrap();
        assert!(!engine.has_prior_backup());
        assert!(!engine.has_undo_backup());

        let state = sample_state(SNAPSHOT_VERSION);
        engine.save_backup(&state).unwrap();
        assert!(engine.has_prior_backup());

        let loaded = BackupEngine::load_backup(&engine.backup_path).unwrap();
        assert_eq!(loaded.version, SNAPSHOT_VERSION);
        assert_eq!(loaded.created_at, "1700000000");

        let info = engine.baseline_info().unwrap().unwrap();
        assert_eq!(info.0, SNAPSHOT_VERSION);
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn restore_without_backup_returns_error() {
        let dir = temp_backup_dir("empty");
        let engine = BackupEngine::with_dir(dir.clone()).unwrap();
        assert!(engine.restore_original_state().is_err());
        assert!(engine.restore_undo_state().is_err());
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn legacy_snapshot_detection() {
        let legacy = sample_state(1);
        assert!(legacy.system.is_legacy());

        let mut modern = sample_state(SNAPSHOT_VERSION);
        modern.system.advanced_values.insert("HideIcons".to_string(), None);
        assert!(!modern.system.is_legacy());
    }

    #[test]
    fn restore_report_marks_success_only_when_no_failures() {
        let mut ok_report = RestoreReport::default();
        ok_report.mark_restored("wallpaper");
        let ok_report = ok_report.finish();
        assert!(ok_report.success);

        let mut failed_report = RestoreReport::default();
        failed_report.mark_restored("wallpaper");
        failed_report.mark_failed("cursor", "denied");
        let failed_report = failed_report.finish();
        assert!(!failed_report.success);
        assert_eq!(failed_report.failed_items.len(), 1);
    }
}
