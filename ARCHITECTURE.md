# ARCHITECTURE.md — AuraDesk

**Dự án:** AuraDesk — Ứng dụng đẹp máy tính, trải nghiệm desktop Win32 hiệu năng cao, phân phối trên Microsoft Store.  
**Tech Stack:** Tauri v2 (Rust Backend) + React 18 (TypeScript) + Tailwind CSS + Zustand + `windows-rs`.  
**Ngôn ngữ:** Rust (backend), TypeScript (frontend).  
**Mục tiêu:** RAM khi thu về System Tray < 35MB (mục tiêu ~15–25MB), CPU khi chạy ngầm < 1%, chỉ tác động `HKEY_CURRENT_USER`,Snapshot & Rollback nguyên trạng (1-Click Panic Revert), Multi-binary (`auradesk.exe` + `AuraFlipClock.scr`).

---

## 1. Cấu trúc Monorepo / Cargo Workspace

### 1.1 Cây thư mục gốc dự án

```text
AuraDesk/
├── .github/
│   └── workflows/
│       ├── ci.yml
│       └── release.yml
├── .cargo/
│   └── config.toml
├── .editorconfig
├── .gitattributes
├── .gitignore
├── ARCHITECTURE.md
├── Cargo.toml                 # Workspace root (virtual manifest)
├── README.md
├── tauri.conf.json            # Tauri v2 config
├── package.json               # Frontend dependencies
├── pnpm-lock.yaml             # (hoặc yarn.lock / package-lock.json)
├── tsconfig.json
├── tailwind.config.js
├── postcss.config.js
├── index.html                 # Vite entry HTML
├── vite.config.ts
├── CHANGELOG.md
├── LICENSE
│
├── crates/                    # Cargo Workspace members (shared Rust libs & binaries)
│   ├── Cargo.toml             # crates workspace manifest (membership: aura-win32, aura-flipclock-scr)
│   │
│   ├── aura-win32/            # Thư viện Rust thuần: Win32 API, Registry, WorkerW, Cursor, Icon, Backup/Restore
│   │   ├── Cargo.toml
│   │   ├── src/
│   │   │   ├── lib.rs
│   │   │   ├── error.rs               # thiserror AuraWin32Error
│   │   │   ├── backup.rs              # 2.1 Backup & Panic Revert Engine
│   │   │   ├── theme.rs               # 2.2 Static Theme & Accent Color Sync
│   │   │   ├── wallpaper.rs           # 2.3 Live Wallpaper Engine (WorkerW Injection)
│   │   │   ├── scheduler.rs           # 2.4 Dynamic Time & Weather Scheduler
│   │   │   ├── cursor.rs              # 2.5 Cursor Pack Installer
│   │   │   ├── folder_icon.rs         # 2.6 Safe Folder Icon Customizer
│   │   │   └── registry.rs            # Registry helper (HKCU only)
│   │   └── tests/
│   │       └── integration.rs
│   │
│   └── aura-flipclock-scr/    # Binary độc lập: Screen Saver (.scr) dùng chung workspace
│       ├── Cargo.toml           # crate-type = ["bin"], output name = "AuraFlipClock"
│       ├── build.rs             # Post-build: copy/rename binary -> AuraFlipClock.scr
│       ├── src/
│       │   ├── main.rs
│       │   ├── args.rs            # Parse /s, /c, /p <HWND>
│       │   ├── clock.rs           # Flip clock rendering (GDI / Direct2D)
│       │   ├── burnin.rs          # Pixel Shifting algorithm
│       │   ├── input.rs           # WM_MOUSEMOVE / WM_KEYDOWN threshold handling
│       │   └── preview.rs         # Embed preview into parent HWND (/p mode)
│       └── tests/
│           └── args_test.rs
│
├── src-tauri/                 # Backend của ứng dụng chính AuraDesk (Tauri commands, Tray, Scheduler, Store IAP)
│   ├── Cargo.toml
│   ├── src/
│   │   ├── main.rs              # Tauri app entry, plugin registration, window lifecycle
│   │   ├── lib.rs
│   │   ├── commands/            # Tauri command modules (grouped by domain)
│   │   │   ├── mod.rs
│   │   │   ├── app.rs             # App lifecycle, license check, panic revert
│   │   │   ├── tray.rs            # System Tray commands + destroy/recreate WebView
│   │   │   ├── theme.rs           # Theme, accent, wallpaper commands
│   │   │   ├── wallpaper.rs       # Live wallpaper control commands
│   │   │   ├── weather.rs         # Weather scheduler commands
│   │   │   ├── cursor.rs          # Cursor pack commands
│   │   │   ├── folder.rs          # Folder icon commands
│   │   │   ├── store.rs           # Microsoft Store IAP / license commands
│   │   │   └── cloud.rs           # R2 download, manifest, cache commands
│   │   ├── state/
│   │   │   ├── mod.rs
│   │   │   ├── app_state.rs       # Global AppState (Arc<Mutex<...>>)
│   │   │   ├── tray_state.rs      # Tray + WebView destroy/recreate state
│   │   │   ├── license_state.rs   # Cached license (offline)
│   │   │   └── cache_state.rs     # Local cache manager (%LocalAppData%\AuraDesk\Cache)
│   │   ├── tray/
│   │   │   ├── mod.rs
│   │   │   ├── icon.rs            # Tray icon creation (LoadImage / Shell_NotifyIcon)
│   │   │   └── menu.rs            # Tray context menu (TrackPopupMenuEx)
│   │   ├── scheduler/
│   │   │   ├── mod.rs
│   │   │   └── weather.rs         # tokio::time::interval loop, Open-Meteo cache
│   │   ├── store/
│   │   │   ├── mod.rs
│   │   │   └── license.rs         # Windows::Services::Store::StoreContext wrapper
│   │   ├── cloud/
│   │   │   ├── mod.rs
│   │   │   ├── r2_client.rs       # R2 async streaming download + SHA-256 verify
│   │   │   └── manifest.rs        # theme_manifest.json / catalog_index.json parsing
│   │   ├── error.rs               # Tauri-compatible error conversion
│   │   └── utils.rs
│   ├── build.rs                 # (optional) codegen, resource embedding
│   └── tauri.conf.json          # (merged with root) windows, security, allowlist
│
├── src/                         # Frontend React + TypeScript + Tailwind CSS
│   ├── index.html
│   ├── main.tsx                 # React entry + Zustand providers
│   ├── App.tsx
│   ├── vite-env.d.ts
│   ├── components/              # Fluent UI / Dark Acrylic UI components
│   │   ├── layout/
│   │   │   ├── Shell.tsx
│   │   │   ├── Sidebar.tsx
│   │   │   └── TopBar.tsx
│   │   ├── theme/
│   │   │   ├── ThemePicker.tsx
│   │   │   ├── AccentColorPicker.tsx
│   │   │   └── WallpaperPreview.tsx
│   │   ├── weather/
│   │   │   ├── WeatherCard.tsx
│   │   │   └── ForecastList.tsx
│   │   ├── cursor/
│   │   │   ├── CursorPackGallery.tsx
│   │   │   └── CursorPreview.tsx
│   │   ├── folder/
│   │   │   ├── FolderIconEditor.tsx
│   │   │   └── FolderList.tsx
│   │   ├── store/
│   │   │   ├── LicenseStatus.tsx
│   │   │   ├── PurchaseButton.tsx
│   │   │   └── AddonStore.tsx
│   │   └── common/
│   │       ├── Spinner.tsx
│   │       ├── Toast.tsx
│   │       └── PanicRevertButton.tsx
│   ├── hooks/
│   │   ├── useTauri.ts            # invoke wrappers (typed)
│   │   ├── useTheme.ts
│   │   ├── useTray.ts
│   │   └── useLicense.ts
│   ├── stores/
│   │   ├── themeStore.ts          # Zustand: theme, accent, wallpaper state
│   │   ├── uiStore.ts             # Zustand: window visibility, tray state
│   │   ├── licenseStore.ts        # Zustand: license entitlements
│   │   └── cacheStore.ts          # Zustand: download progress, cache usage
│   ├── lib/
│   │   ├── tauri.ts               # @tauri-apps/api tauri instance
│   │   ├── api.ts                 # typed invoke helpers
│   │   └── utils.ts
│   ├── styles/
│   │   ├── globals.css            # Tailwind directives + acrylic backdrop vars
│   │   └── acrylic.css            # Dark Acrylic / mica backdrop CSS
│   ├── types/
│   │   ├── theme.ts               # ThemeManifest, ThemePack types
│   │   ├── weather.ts             # WMO code mapping
│   │   ├── license.ts             # LicenseTier, StoreProduct types
│   │   └── index.ts
│   └── assets/
│       ├── icons/                 # Tray icons, app icons
│       ├── images/
│       └── fonts/
│
├── resources/                   # Native assets (app icon, tray icons, default wallpapers)
│   ├── icons/
│   │   ├── app.ico
│   │   └── tray.ico
│   └── wallpapers/
│       └── default.jpg
│
└── scripts/
    ├── build-scr.ps1            # PowerShell: post-build .scr packaging
    └── sign.ps1               # Code signing (Microsoft Store / EV cert)
```

### 1.2 Cargo Workspace `Cargo.toml` (root)

```toml
[workspace]
resolver = "2"
members = [
    "crates/aura-win32",
    "crates/aura-flipclock-scr",
    "src-tauri",
]
default-members = ["src-tauri"]

[workspace.package]
version = "0.1.0"
edition = "2021"

[workspace.dependencies]
tauri = { version = "2", features = ["api-all"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
tokio = { version = "1", features = ["full"] }
thiserror = "1"
tracing = "0.1"
tracing-subscriber = { version = "0.3", features = ["env-filter"] }
windows = { version = "0.52", features = [
    "Win32_Foundation",
    "Win32_System_SystemServices",
    "Win32_System_Threading",
    "Win32_System_Memory",
    "Win32_System_LibraryLoader",
    "Win32_System_Registry",
    "Win32_System_SystemInformation",
    "Win32_Graphics_Gdi",
    "Win32_Graphics_Dwm",
    "Win32_UI_WindowsAndMessaging",
    "Win32_UI_Shell",
    "Win32_UI_Input",
    "Win32_Storage_FileSystem",
    "Services_Store",
] ]
```

### 1.3 `crates/aura-win32/Cargo.toml`

```toml
[package]
name = "aura-win32"
version = "0.1.0"
edition = "2021"

[dependencies]
serde = { version = "1", features = ["derive"] }
serde_json = "1"
thiserror = "1"
tokio = { version = "1", features = ["time"] }
windows = { version = "0.52", features = [
    "Win32_Foundation",
    "Win32_System_Registry",
    "Win32_System_SystemServices",
    "Win32_System_Threading",
    "Win32_System_Memory",
    "Win32_Graphics_Gdi",
    "Win32_UI_WindowsAndMessaging",
    "Win32_UI_Shell",
    "Win32_Storage_FileSystem",
] ]

[dev-dependencies]
```

### 1.4 `crates/aura-flipclock-scr/Cargo.toml`

```toml
[package]
name = "aura-flipclock-scr"
version = "0.1.0"
edition = "2021"

[[bin]]
name = "AuraFlipClock"
path = "src/main.rs"
# Required: Windows treats .scr as .exe; we rename via build.rs or post-build script.

[dependencies]
aura-win32 = { path = "../aura-win32" }
windows = { version = "0.52", features = [
    "Win32_Foundation",
    "Win32_UI_WindowsAndMessaging",
    "Win32_Graphics_Gdi",
] ]

[build-dependencies]
```

### 1.5 `src-tauri/Cargo.toml`

```toml
[package]
name = "auradesk-backend"
version = "0.1.0"
edition = "2021"

[dependencies]
tauri = { version = "2", features = ["api-all"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
tokio = { version = "1", features = ["full"] }
thiserror = "1"
tracing = "0.1"
tracing-subscriber = { version = "0.3", features = ["env-filter"] }
aura-win32 = { path = "../crates/aura-win32" }
windows = { version = "0.52", features = [
    "Win32_Foundation",
    "Win32_System_Registry",
    "Win32_System_SystemServices",
    "Win32_Graphics_Gdi",
    "Win32_UI_WindowsAndMessaging",
    "Win32_UI_Shell",
    "Services_Store",
] }
```

---

## 2. Thiết kế Chi tiết Module `aura-win32`

### 2.1 Backup & Panic Revert Engine

#### Cấu trúc lỗi (`error.rs`)

```rust
use thiserror::Error;

#[derive(Error, Debug)]
pub enum AuraWin32Error {
    #[error("Win32 API failed (code {0}): {1}")]
    Win32(u32, String),
    #[error("Registry error: {0}")]
    Registry(#[from] std::io::Error),
    #[error("Serialization error: {0}")]
    Serialization(#[from] serde_json::Error),
    #[error("IO error: {0}")]
    Io(#[from] std::io::Error),
    #[error("Backup not found: {0}")]
    BackupNotFound(String),
    #[error("Invalid state: {0}")]
    InvalidState(String),
    #[error("Panic revert failed: {0}")]
    PanicRevert(String),
}

pub type Result<T> = std::result::Result<T, AuraWin32Error>;
```

#### `backup_state.json` schema

Lưu tại `%LocalAppData%\AuraDesk\backup_state.json`. Tạo tại lần đầu chạy khi AuraDesk can thiệp vào hệ thống.

```json
{
  "created_at": "2026-11-14T08:00:00Z",
  "version": 1,
  "system": {
    "os_build": "22631.xxx",
    "is_dark_mode": false,
    "accent_color_dword": 16777215,
    "color_prevalence": 0,
    "wallpaper_path": "C:\\Users\\Admin\\AppData\\Roaming\\Microsoft\\Windows\\Themes\\TranscodedWallpaper.jpg",
    "cursor_scheme": "Windows Default"
  },
  "registry_snapshots": {
    "HKCU\\Control Panel\\Desktop": {
      "WallPaper": "C:\\...\\TranscodedWallpaper.jpg",
      "TileWallpaper": "0",
      "WallpaperStyle": "10"
    },
    "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize": {
      "AppsUseLightTheme": 1,
      "SystemUsesLightTheme": 1
    },
    "HKCU\\Control Panel\\Cursors": {
      "SchemeSource": "Default",
      "SchemeSourceCustom": "",
      "SchemeSourceID": "{...}"
    },
    "HKCU\\Software\\Microsoft\\Windows\\DWM": {
      "AccentColor": 16777215,
      "ColorPrevalence": 0,
      "AccentColorInactive": 16777215
    }
  },
  "files_backed_up": [
    {
      "path": "C:\\Users\\Admin\\Desktop\\SomeFolder\\desktop.ini",
      "sha256": "...",
      "attributes_before": "ARCHIVE"
    }
  ]
}
```

#### Struct & Trait

```rust
use serde::{Deserialize, Serialize};
use std::path::PathBuf;
use windows::Win32::Foundation::FILETIME;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SystemSnapshot {
    pub is_dark_mode: bool,
    pub accent_color_dword: u32,       // ABGR DWORD
    pub color_prevalence: u32,
    pub wallpaper_path: PathBuf,
    pub cursor_scheme: String,
    pub cursor_registry_snapshot: std::collections::HashMap<String, String>,
    pub dwm_registry_snapshot: std::collections::HashMap<String, u32>,
    pub desktop_registry_snapshot: std::collections::HashMap<String, String>,
    pub personalize_registry_snapshot: std::collections::HashMap<String, u32>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct BackupState {
    pub created_at: String,
    pub version: u32,
    pub os_build: String,
    pub system: SystemSnapshot,
    pub registry_snapshots: RegistrySnapshots,
    pub files_backed_up: Vec<FileBackupEntry>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct RegistrySnapshots {
    pub control_panel_desktop: std::collections::HashMap<String, String>,
    pub personalize: std::collections::HashMap<String, u32>,
    pub cursors: std::collections::HashMap<String, String>,
    pub dwm: std::collections::HashMap<String, u32>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct FileBackupEntry {
    pub path: PathBuf,
    pub sha256: String,
    pub attributes_before: u32,
    pub content_backup_path: Option<PathBuf>,
}

pub trait BackupEngine {
    fn capture_initial_state(&self) -> Result<BackupState>;
    fn save_backup(&self, state: &BackupState) -> Result<()>;
    fn load_backup(path: &Path) -> Result<BackupState>;
    fn panic_revert(&self, state: &BackupState) -> Result<()>;
    fn has_prior_backup(&self) -> bool;
}
```

#### Luồng panic revert (1-Click Panic Revert)

1. Đọc `backup_state.json`.
2. Ghi ngược registry HKCU (Desktop, Personalize, Cursors, DWM).
3. Khôi phục wallpaper bằng `SystemParametersInfoW(SPI_SETDESKWALLPAPER)`.
4. Xóa các file `desktop.ini` đã tạo, hoặc khôi phục attributes gốc.
5. Ghi log sự kiện revert vào Event Log hoặc file log.

---

### 2.2 Static Theme & Accent Color Sync

#### `windows-rs` features cần bật

```
Win32_System_SystemServices   (SystemParametersInfoW)
Win32_System_Registry         (RegSetValueEx, RegOpenKeyEx, ...)
Win32_UI_Shell                (SHChangeNotify)
```

#### Struct & hàm

```rust
use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, UINT, WPARAM, BOOL};
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::Win32::System::SystemServices::*;

pub const SPI_SETDESKWALLPAPER: UINT = 0x0014;
pub const SPI_GETDESKWALLPAPER: UINT = 0x0073;
pub const SPI_SETCURSORS: UINT = 0x0057;
pub const SPIF_UPDATEINIFILE: UINT = 0x0001;
pub const SPIF_SENDCHANGE: UINT = 0x0002;

pub const SPI_SETDESKWALLPAPER_DEPRECATED: UINT = 0x0014; // SPI_SETDESKWALLPAPER

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum AppTheme {
    Light,
    Dark,
}

#[derive(Debug, Clone, Copy)]
pub struct AccentColor {
    pub abgr: u32, // Windows stores DWORD as ABGR (Alpha-Blue-Green-Red)
    pub color_prevalence: u32, // 0 = off, 1 = on (Apply accent to Start/taskbar/title bars)
}

pub struct ThemeEngine;

impl ThemeEngine {
    /// Thiết lập Light/Dark Mode qua Registry HKCU
    pub fn set_app_theme(theme: AppTheme) -> Result<()> {
        // HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize
        // AppsUseLightTheme, SystemUsesLightTheme
        let key_path = r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        let value_light: u32 = match theme {
            AppTheme::Light => 1,
            AppTheme::Dark => 0,
        };
        Self::set_registry_dword(key_path, "AppsUseLightTheme", value_light)?;
        Self::set_registry_dword(key_path, "SystemUsesLightTheme", value_light)?;
        // Notify explorer
        Self::send_setting_change()?;
        Ok(())
    }

    /// Ghi màu nhấn (AccentColor) dưới dạng DWORD ABGR vào DWM registry
    pub fn set_accent_color(color: AccentColor) -> Result<()> {
        let key_path = r"Software\Microsoft\Windows\DWM";
        Self::set_registry_dword(key_path, "AccentColor", color.abgr)?;
        Self::set_registry_dword(key_path, "AccentColorInactive", color.abgr)?;
        Self::set_registry_dword(key_path, "ColorPrevalence", color.color_prevalence)?;
        Self::send_setting_change()?;
        Ok(())
    }

    /// Thiết lập wallpaper tĩnh
    pub fn set_wallpaper(path: &str) -> Result<()> {
        let wide: Vec<u16> = path.encode_utf16().collect();
        unsafe {
            SystemParametersInfoW(
                SPI_SETDESKWALLPAPER,
                wide.len() as _,
                wide.as_ptr() as *mut _,
                SPIF_UPDATEINIFILE | SPIF_SENDCHANGE,
            )
        }
        .ok()
        .map_err(|e| AuraWin32Error::Win32(e.code() as u32, "SystemParametersInfoW(SPI_SETDESKWALLPAPER)".into()))?;
        Ok(())
    }

    fn send_setting_change(&self) -> Result<()> {
        unsafe {
            SendMessageTimeoutW(
                HWND_BROADCAST,
                WM_SETTINGCHANGE,
                0,
                "Environment".encode_utf16().as_ptr() as *mut _ as _,
                SMTO_ABORTIFHUNG,
                5000,
                &mut 0,
            )
        }
        .ok()
        .map_err(|e| AuraWin32Error::Win32(e.code() as u32, "SendMessageTimeoutW WM_SETTINGCHANGE".into()))?;
        Ok(())
    }

    fn set_registry_dword(path: &str, value_name: &str, data: u32) -> Result<()> {
        // Open/create HKCU key, RegSetValueExW REG_DWORD
        // ... implementation omitted for brevity, uses windows::Win32::System::Registry
        Ok(())
    }
}
```

#### Tính toán DWORD ABGR từ RGB

```rust
pub fn rgb_to_abgr(r: u8, g: u8, b: u8, a: u8 = 255) -> u32 {
    // Windows DWM expects DWORD in memory layout: Alpha Blue Green Red
    // As a u32 value read on little-endian: 0xRRGGBBAB? No.
    // Correct: DWORD value = (A << 24) | (B << 16) | (G << 8) | R
    ((a as u32) << 24) | ((b as u32) << 16) | ((g as u32) << 8) | (r as u32)
}
```

---

### 2.3 Live Wallpaper Engine (`WorkerW` Injection)

#### Mermaid sequence diagram

```mermaid
sequenceDiagram
    participant App as AuraDesk (Rust Backend)
    participant Progman as Progman (Program Manager)
    participant DefView as SHELLDLL_DefView
    participant WorkerW as WorkerW Desktop
    participant Video as Video Playback Window (HWND)

    App->>Progman: FindWindowW("Progman", null)
    App->>Progman: SendMessageTimeoutW(0x052C, 0, 0, ...)
    Progman->>DefView: Creates SHELLDLL_DefView (hidden)
    App->>DefView: EnumWindows find "SHELLDLL_DefView"
    DefView-->>App: Return HWND DefView
    App->>DefView: GetParent / EnumChildWindows locate WorkerW
    App-->>WorkerW: Obtain WorkerW HWND
    App->>Video: Create video playback window (child, borderless, WS_CHILD)
    App->>Video: SetParent(VideoHWND, WorkerWHWND)
    App->>Video: SetWindowPos size = WorkerW client rect
    App->>OS: SHQueryUserNotificationState / GetForegroundWindow
    OS-->>App: Presentation mode / Fullscreen foreground
    App->>Video: Pause/Resume video based on state
```

#### Mã giả Rust (pseudo-Rust)

```rust
use windows::Win32::Foundation::{HWND, RECT};
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::Win32::UI::Shell::*;
use windows::Win32::Graphics::Gdi::*;

pub struct WorkerWEngine {
    workerw: Option<HWND>,
    video_hwnd: Option<HWND>,
    is_active: bool,
}

impl WorkerWEngine {
    pub fn inject_video_window(&mut self) -> Result<HWND> {
        // 1. Tìm Progman
        let progman = unsafe { FindWindowW("Progman\0".encode_utf16().as_ptr(), std::ptr::null()) }
            .map_err(|e| AuraWin32Error::Win32(e.code() as u32, "FindWindow Progman".into()))?;

        // 2. Gửi 0x052C để Progman tạo SHELLDLL_DefView
        unsafe {
            SendMessageTimeoutW(
                progman,
                0x052C,
                0,
                0,
                SMTO_NORMAL | SMTO_ABORTIFHUNG,
                1000,
                &mut 0,
            );
        }

        // 3. EnumWindows tìm SHELLDLL_DefView
        let defview = self.find_window_by_class("SHELLDLL_DefView")?;

        // 4. Lấy WorkerW từ DefView (là child desktop, class "WorkerW")
        let workerw = self.find_workerw_from_defview(defview)?;
        self.workerw = Some(workerw);

        // 5. Tạo cửa sổ phát video (WS_CHILD, WS_VISIBLE, borderless)
        let video_hwnd = self.create_video_window()?;
        self.video_hwnd = Some(video_hwnd);

        // 6. SetParent video vào WorkerW
        unsafe {
            SetParent(video_hwnd, workerw)
                .map_err(|e| AuraWin32Error::Win32(e.code() as u32, "SetParent".into()))?;
        }

        // 7. Fit kích thước vào WorkerW client rect
        let mut rect = RECT::default();
        unsafe { GetClientRect(workerw, &mut rect); }
        unsafe {
            SetWindowPos(
                video_hwnd,
                HWND_TOP,
                0, 0,
                rect.right - rect.left,
                rect.bottom - rect.top,
                SWP_SHOWWINDOW,
            );
        }

        self.is_active = true;
        Ok(video_hwnd)
    }

    pub fn pause_resume_by_system_state(&self) -> Result<()> {
        // Sử dụng SHQueryUserNotificationState hoặc kiểm tra GetForegroundWindow
        let state = unsafe { SHQueryUserNotificationState()? };
        let should_pause = matches!(state, 
            QUNS_NOTIFICATION_MODE | QUNS_UI_ACCESS_MODE | QUNS_PRESENTATION_MODE
        );

        // Hoặc kiểm tra cửa sổ foreground toàn màn hình:
        // let fg = GetForegroundWindow();
        // let rect = GetWindowRect(fg);
        // compare with screen rect

        if should_pause {
            self.pause_video()?;
        } else {
            self.resume_video()?;
        }
        Ok(())
    }

    fn find_window_by_class(&self, class: &str) -> Result<HWND> {
        // EnumWindows callback, compare GetClassNameW
        // ...
        unimplemented!()
    }

    fn find_workerw_from_defview(&self, defview: HWND) -> Result<HWND> {
        // EnumChildWindows / GetParent chain to locate WorkerW class
        // ...
        unimplemented!()
    }

    fn create_video_window(&self) -> Result<HWND> {
        // CreateWindowExW(WS_EX_TOOLWINDOW, "VideoClass", "", WS_CHILD|WS_VISIBLE, ...)
        unimplemented!()
    }

    fn pause_video(&self) -> Result<()> { unimplemented!() }
    fn resume_video(&self) -> Result<()> { unimplemented!() }
}
```

---

### 2.4 Dynamic Time & Weather Scheduler

#### Cấu trúc scheduler (`scheduler.rs`)

```rust
use tokio::time::{interval, Duration};
use std::time::Instant;

pub struct WeatherScheduler {
    interval_secs: u64,
    cache: WeatherCache,
    open_meteo_url: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct WeatherCache {
    pub temperature_c: f32,
    pub weather_code: u32,
    pub wmo_state: WmoState,
    pub last_updated: std::time::SystemTime,
    pub sunrise: Option<String>,
    pub sunset: Option<String>,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum WmoState {
    Morning,
    Day,
    Evening,
    Night,
    Rain,
}

pub struct TimeContext {
    pub hour: u32,
    pub is_weekend: bool,
    pub season: Season,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum Season { Spring, Summer, Autumn, Winter }
```

#### Ánh xạ WMO Weather Code sang 5 trạng thái

| WMO Code | Ý nghĩa | WmoState |
|----------|---------|----------|
| 0 | Trời trong | Day/Night (theo giờ) |
| 1, 2, 3 | Có mây | Day/Night (theo giờ) |
| 45, 48 | Sương mù | Day/Night (theo giờ) |
| 51, 53, 55, 56, 57 | Mưa phèn nhẹ | Rain |
| 61, 63, 65, 66, 67 | Mưa | Rain |
| 71, 73, 75, 77, 85, 86 | Tuyết | Day/Night (theo giờ) |
| 95, 96, 99 | Dông bão | Rain |

Luận hướng thời điểm trong ngày (dùng giờ địa phương):
- 05:00–11:59 → `morning`
- 12:00–16:59 → `day`
- 17:00–20:59 → `evening`
- 21:00–04:59 → `night`
- Nếu WMO code chỉ mưa/tuyết/dông → `rain` (override)

#### Vòng lặp `tokio::time::interval`

```rust
impl WeatherScheduler {
    pub async fn run(mut self, mut stop_rx: tokio::sync::broadcast::Receiver<()>) -> Result<()> {
        let mut tick = interval(Duration::from_secs(self.interval_secs)); // default 900s (15 phút)
        loop {
            tokio::select! {
                _ = tick.tick() => {
                    if let Err(e) = self.refresh_weather().await {
                        tracing::warn!("weather refresh failed: {}", e);
                    }
                }
                _ = stop_rx.recv() => break,
            }
        }
        Ok(())
    }

    async fn refresh_weather(&mut self) -> Result<()> {
        // 1. Kiểm tra cache (nếu còn < 15 phút, không gọi API)
        // 2. Gọi Open-Meteo API (GET forecast?current_weather=true)
        // 3. Parse JSON, map WMO code -> WmoState
        // 4. Gửi event tới Tauri frontend qua tauri::event::Event
        // 5. Cập nhật cache
        unimplemented!()
    }
}
```

---

### 2.5 Cursor Pack Installer

#### Bảng ánh xạ 15 khóa con trỏ trong `HKCU\Control Panel\Cursors`

| STC ID (const) | Tên registry value | Mô tả |
|----------------|-------------------|-------|
| 32512 | `AppStarting` | Con trỏ đang khởi động ứng dụng |
| 32513 | `Arrow` | Con trỏ mặc định |
| 32514 | `Crosshair` | Chéo |
| 32515 | `Hand` | Bàn tay (hyperlink) |
| 32516 | `Help` | Trợ giúp (dấu chấm hỏi) |
| 32517 | `No` | Không cho phép (hình tròn gạch ngang) |
| 32642 | `NWPen` | Cái bút |
| 32643 | `SizeAll` | Thay đổi kích thước tất cả hướng |
| 32644 | `SizeNESW` | Thay đổi kích thước Đông Nam - Tây Bắc |
| 32645 | `SizeNS` | Thay đổi kích thước Nam Bắc |
| 32646 | `SizeNWSE` | Thay đổi kích thước Tây Bắc - Đông Nam |
| 32647 | `SizeWE` | Thay đổi kích thước Đông Tây |
| 32648 | `UpArrow` | Mũi tên lên |
| 32649 | `Wait` | Đợi (hourglass) |
| 32650 | `Default` | Con trỏ mặc định hệ thống |

#### Struct CursorPack

```rust
pub struct CursorEntry {
    pub stc_id: u32,
    pub registry_value: &'static str,
    pub cursor_file: PathBuf, // .cur hoặc .ani
}

pub struct CursorPack {
    pub name: String,
    pub author: String,
    pub version: String,
    pub cursors: Vec<CursorEntry>,
}

pub fn install_cursor_pack(pack: &CursorPack) -> Result<()> {
    // 1. Ghi mỗi .cur/.ani vào đường dẫn đã download
    // 2. Ghi giá trị đường dẫn vào từng registry value trong HKCU\Control Panel\Cursors
    // 3. Gọi SystemParametersInfoW(SPI_SETCURSORS, 0, null, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE)
    // 4. Tùy chọn: ghi SchemeSource = "Custom" để Explorer nhận diện scheme mới
    unimplemented!()
}
```

---

### 2.6 Safe Folder Icon Customizer

#### Cơ chế

1. Tạo file `desktop.ini` trong thư mục mục tiêu với nội dung:

```ini
[ShellClassInfo]
IconResource=C:\Path\To\Icon.ico,0
IconFile=%SystemRoot%\system32\shell32.dll
IconIndex=0
```

2. Thiết lập thuộc tính file:
   - `desktop.ini`: `FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_SYSTEM`
   - Thư mục mục tiêu: `FILE_ATTRIBUTE_READONLY` (để Explorer đọc `desktop.ini`)

3. Gọi `SHChangeNotify(SHCNE_ATTRIBUTES, SHCNF_PATH, folder_path, NULL)` để làm tươi khung nhìn Explorer.

#### Struct & hàm

```rust
pub struct FolderIconCustomization {
    pub folder_path: PathBuf,
    pub icon_path: PathBuf,
    pub icon_index: u32,
}

pub fn apply_folder_icon(custom: &FolderIconCustomization) -> Result<()> {
    let desktop_ini = custom.folder_path.join("desktop.ini");
    let ini_content = format!(
        "[ShellClassInfo]\r\nIconResource={},{}\r\n",
        custom.icon_path.to_string_lossy(),
        custom.icon_index
    );
    std::fs::write(&desktop_ini, ini_content)?;

    // Set attributes on desktop.ini: HIDDEN | SYSTEM
    set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_SYSTEM)?;

    // Set folder readonly
    set_file_attributes(&custom.folder_path, FILE_ATTRIBUTE_READONLY)?;

    // Notify Explorer
    unsafe {
        SHChangeNotify(
            SHCNE_ATTRIBUTES,
            SHCNF_PATH,
            custom.folder_path.as_os_str().encode_wide().next().map(|_| custom.folder_path.as_ptr() as *const _),
            std::ptr::null_mut(),
        );
    }

    Ok(())
}

pub fn remove_folder_icon(folder_path: &Path) -> Result<()> {
    let desktop_ini = folder_path.join("desktop.ini");
    if desktop_ini.exists() {
        std::fs::remove_file(&desktop_ini)?;
    }
    // Remove readonly attribute
    set_file_attributes(folder_path, FILE_ATTRIBUTE_NORMAL)?;
    // Notify
    SHChangeNotify(...);
    Ok(())
}
```

---

## 3. Kiến trúc Binary Màn hình chờ `AuraFlipClock.scr`

### 3.1 `Cargo.toml` & post-build `.scr`

Windows nhận diện file `.scr` như một PE executable. Vì vậy ta build ra binary `AuraFlipClock.exe`, rồi đổi tên thành `AuraFlipClock.scr`.

`crates/aura-flipclock-scr/build.rs`:

```rust
fn main() {
    // Let cargo place the binary, then a PowerShell/cmd post-build step renames it.
    // See scripts/build-scr.ps1
    println!("cargo:rerun-if-changed=src/main.rs");
}
```

`scripts/build-scr.ps1`:

```powershell
param($BuildMode)
$src = "target/$BuildMode/AuraFlipClock.exe"
$dst = "target/$BuildMode/AuraFlipClock.scr"
if (Test-Path $src) { Copy-Item $src $dst -Force }
# Optional: sign .scr with code signing cert
```

### 3.2 Parse tham số dòng lệnh Windows

Windows truyền các tham số sau khi người dùng cấu hình Screen Saver:

- `/s` — Chạy screen saver toàn màn hình (mode chính).
- `/c` — Mở hộp thoại cấu hình (Settings dialog).
- `/p <HWND>` hoặc `/p:<HWND>` — Nhúng cửa sổ preview vào HWND của hộp thoại "Screen Saver Settings" của Windows.

```rust
use clap::Parser; // hoặc parse thủ công với std::env::args

#[derive(Debug)]
pub enum ScrArgs {
    FullScreen,       // /s
    Configure,        // /c
    Preview { parent_hwnd: usize }, // /p 12345
    Unknown,
}

pub fn parse_args() -> ScrArgs {
    let args: Vec<String> = std::env::args().collect();
    if args.len() < 2 { return ScrArgs::Unknown; }

    match args[1].to_lowercase().as_str() {
        "/s" => ScrArgs::FullScreen,
        "/c" => ScrArgs::Configure,
        s if s.starts_with("/p") => {
            let rest = s.trim_start_matches("/p").trim_start_matches(':').trim();
            if let Ok(hwnd) = usize::from_str_radix(rest, 10) {
                ScrArgs::Preview { parent_hwnd: hwnd }
            } else {
                ScrArgs::Unknown
            }
        }
        _ => ScrArgs::Unknown,
    }
}
```

### 3.3 Nhúng cửa sổ Preview vào HWND (`/p`)

```rust
use windows::Win32::Foundation::HWND;
use windows::Win32::UI::WindowsAndMessaging::*;

pub fn embed_preview(parent_hwnd: HWND) -> Result<()> {
    // Lấy kích thước client area của cửa sổ cha
    let mut rect = RECT::default();
    unsafe { GetClientRect(parent_hwnd, &mut rect); }

    // Tạo cửa sổ con (WS_CHILD | WS_VISIBLE), không viền, vẽ đồng hồ lật
    let clock_hwnd = unsafe {
        CreateWindowExW(
            0,
            "AuraFlipClockClass\0".encode_utf16().as_ptr(),
            std::ptr::null(),
            WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN,
            0, 0,
            rect.right - rect.left,
            rect.bottom - rect.top,
            parent_hwnd,
            HMENU(0),
            HINSTANCE::default(), // hInstance from GetModuleHandleW
            std::ptr::null_mut(),
        )
    };

    if clock_hwnd.is_invalid() {
        return Err(AuraWin32Error::Win32(0, "CreateWindowEx preview".into()));
    }

    unsafe { ShowWindow(clock_hwnd, SW_SHOW); }
    Ok(())
}
```

### 3.4 Thuật toán chống Burn-in OLED (Pixel Shifting)

Màn hình OLED dễ bị burn-in nếu hình ảnh tĩnh hiển thị quá lâu ở cùng vị trí. Triển khai dịch chuyển nhẹ đồng hồ lật theo hình elip/tròn nhỏ mỗi 10–30 giây.

```rust
pub struct PixelShifter {
    center_x: i32,
    center_y: i32,
    radius: i32,
    angle: f64,
    step: f64,
    last_shift: Instant,
}

impl PixelShifter {
    pub fn new(center_x: i32, center_y: i32, radius: i32) -> Self {
        Self {
            center_x, center_y, radius,
            angle: 0.0,
            step: 0.1, // ~5.7 độ mỗi bước
            last_shift: Instant::now(),
        }
    }

    pub fn update_offset(&mut self) -> (i32, i32) {
        if self.last_shift.elapsed() < Duration::from_secs(20) {
            return (0, 0);
        }
        self.last_shift = Instant::now();
        self.angle += self.step;
        if self.angle > 2.0 * std::f64::consts::PI {
            self.angle -= 2.0 * std::f64::consts::PI;
        }
        let dx = (self.angle.cos() * self.radius as f64) as i32;
        let dy = (self.angle.sin() * self.radius as f64) as i32;
        (dx, dy)
    }
}
```

### 3.5 Bắt sự kiện thoát nhanh (< 50ms)

Sử dụng `WM_MOUSEMOVE` với ngưỡng threshold (tránh rung chuột nhỏ) và `WM_KEYDOWN` để thoát.

```rust
pub struct InputGuard {
    last_mouse_pos: Option<(i32, i32)>,
    threshold_px: i32, // ngưỡng di chuyển chuột để coi là "người dùng muốn thoát"
    exit_requested: bool,
}

impl InputGuard {
    pub fn new(threshold_px: i32) -> Self {
        Self {
            last_mouse_pos: None,
            threshold_px,
            exit_requested: false,
        }
    }

    pub fn on_mouse_move(&mut self, x: i32, y: i32) {
        if let Some((lx, ly)) = self.last_mouse_pos {
            let dx = (x - lx).abs();
            let dy = (y - ly).abs();
            if dx > self.threshold_px || dy > self.threshold_px {
                self.exit_requested = true;
            }
        }
        self.last_mouse_pos = Some((x, y));
    }

    pub fn on_key_down(&mut self) {
        self.exit_requested = true; // Bất kỳ phím nào cũng thoát ngay
    }

    pub fn should_exit(&self) -> bool {
        self.exit_requested
    }
}
```

Vòng lặp message:

```rust
unsafe {
    while GetMessageW(&mut msg, HWND::default(), 0, 0).into() {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
        if guard.should_exit() {
            PostQuitMessage(0);
            break;
        }
    }
}
```

---

## 4. Quản lý Tài nguyên Đám mây (Cloudflare R2) & Local Cache

### 4.1 JSON Schema

#### `theme_manifest.json`

```json
{
  "$schema": "https://auradesk.app/schemas/theme_manifest.v1.json",
  "version": 1,
  "generated_at": "2026-11-14T08:00:00Z",
  "themes": [
    {
      "id": "aurora-night",
      "name": "Aurora Night",
      "author": "AuraDesk Team",
      "version": "1.0.0",
      "type": "dynamic",
      "preview_url": "https://r2.example.com/themes/aurora-night/preview.jpg",
      "files": [
        {
          "kind": "wallpaper",
          "path": "wallpaper.mp4",
          "size": 1234567,
          "sha256": "a1b2c3...",
          "mime": "video/mp4"
        },
        {
          "kind": "accent",
          "path": "accent.png",
          "size": 45678,
          "sha256": "d4e5f6...",
          "mime": "image/png"
        },
        {
          "kind": "cursor_pack",
          "path": "cursors.zip",
          "size": 987654,
          "sha256": "7890ab...",
          "mime": "application/zip"
        }
      ],
      "tier_required": "pro", // free | subscription | pro | addon
      "price_cents": 0,
      "currency": "USD"
    }
  ]
}
```

#### `catalog_index.json`

```json
{
  "version": 1,
  "updated_at": "2026-11-14T08:00:00Z",
  "manifest_url": "https://r2.example.com/manifests/theme_manifest.json",
  "cache_dir": "%LocalAppData%\\AuraDesk\\Cache",
  "max_cache_size_mb": 5120,
  "groups": [
    {
      "id": "free_themes",
      "name": "Free Themes",
      "theme_ids": ["aurora-night", "ocean-day"]
    },
    {
      "id": "premium_addons",
      "name": "Premium Add-ons",
      "theme_ids": ["neon-city", "forest-mist"]
    }
  ]
}
```

### 4.2 Cấu trúc thư mục cache

```
%LocalAppData%\AuraDesk\
├── Cache\
│   ├── manifest.json               # theme_manifest.json đã tải
│   ├── catalog.json                # catalog_index.json đã tải
│   ├── themes\
│   │   ├── aurora-night\
│   │   │   ├── wallpaper.mp4
│   │   │   ├── accent.png
│   │   │   └── .sha256             # sidecar hash file
│   │   └── neon-city\
│   │       └── ...
│   ├── cursors\
│   │   └── *.cur / *.ani
│   └── .cache_index                # Binary index (dung lượng, last access)
├── backup_state.json
└── logs\
```

### 4.3 Streaming Download + Progress Event + SHA-256

```rust
pub struct R2Client {
    endpoint: String,
    bucket: String,
    client: reqwest::Client,
}

impl R2Client {
    pub async fn download_to_cache(
        &self,
        object_key: &str,
        dest: &Path,
        on_progress: impl Fn(u64, u64) + Send + 'static,
    ) -> Result<()> {
        let url = format!("{}/{}/{}", self.endpoint, self.bucket, object_key);
        let resp = self.client.get(url).send().await?;
        let total = resp.content_length().unwrap_or(0);
        let mut downloaded: u64 = 0;
        let mut file = std::fs::File::create(dest)?;
        let mut hasher = Sha256::new();

        let mut stream = resp.bytes_stream();
        while let Some(chunk) = stream.next().await {
            let chunk = chunk?;
            hasher.update(&chunk);
            std::io::Write::write_all(&mut file, &chunk)?;
            downloaded += chunk.len() as u64;
            on_progress(downloaded, total);
        }

        // Verify SHA-256
        let hash = format!("{:x}", hasher.finalize());
        // compare with expected hash from manifest
        Ok(())
    }
}
```

Khi download, Tauri event `download-progress` được đẩy về React UI để hiển thị thanh tiến độ.

Quản lý dung lượng: nếu `%LocalAppData%\AuraDesk\Cache` vượt quá `max_cache_size_mb`, xóa các theme cũ nhất (LRU) dựa trên `.cache_index`.

---

## 5. Tích hợp Thanh toán Microsoft Store SDK (In-App Purchase)

### 5.1 Gọi `Windows::Services::Store::StoreContext` từ Rust

Windows Store SDK được cung cấp qua `windows` crate feature `Services_Store`. StoreContext cần được gắn với `HWND` của cửa sổ chính qua `IInitializeWithWindow`.

```rust
use windows::Win32::Foundation::HWND;
use windows::Services::Store::*;

pub struct StoreLicenseManager {
    context: Option<StoreContext>,
    hwnd: HWND,
}

impl StoreLicenseManager {
    pub fn new(hwnd: HWND) -> Result<Self> {
        let context = StoreContext::get_default()?;
        // Gắn HWND vào StoreContext để các dialog mua hàng hiện đúng cửa sổ cha
        let initialize: IInitializeWithWindow = context.cast()?;
        unsafe {
            initialize.Initialize(hwnd)?;
        }
        Ok(Self { context: Some(context), hwnd })
    }

    pub async fn get_license(&self) -> Result<LicenseInfo> {
        let context = self.context.as_ref().unwrap();
        let license = context.get_app_license_async()?.await?;
        Ok(LicenseInfo {
            is_active: license.is_active()?,
            expiration: license.expiration_date()?,
            add_on_licenses: self.get_add_on_licenses()?,
        })
    }

    pub async fn request_purchase(&self, product_id: &str) -> Result<PurchaseResult> {
        let context = self.context.as_ref().unwrap();
        let result = context.request_purchase_async(product_id)?.await?;
        Ok(PurchaseResult {
            status: result.status()?, // Succeeded, NotFulfilled, AlreadyPurchased, CanceledByUser, etc.
            product_id: product_id.to_string(),
        })
    }

    pub async fn request_purchase_with_offer(&self, product_id: &str, offer_id: &str) -> Result<PurchaseResult> {
        let context = self.context.as_ref().unwrap();
        let result = context.request_purchase_with_offer_async(product_id, offer_id)?.await?;
        Ok(PurchaseResult { status: result.status()?, product_id: product_id.to_string() })
    }

    fn get_add_on_licenses(&self) -> Result<Vec<AddOnLicense>> {
        // get_add_on_licenses_async -> iterate map
        unimplemented!()
    }
}
```

### 5.2 Luồng kiểm tra bản quyền

| Gói | Kiểm tra | Mã sản phẩm Store |
|-----|----------|------------------|
| Free | Luôn active | `Free` (built-in) |
| Subscription | `get_app_license_async()` kiểm tra `IsActive`, ngày hết hạn | `AuraDesk.Subscription` |
| Pro Lifetime | `get_app_license_async()` kiểm tra `IsActive` (vô thời hạn) | `AuraDesk.ProLifetime` |
| Durable Add-on (Theme Pack lẻ) | `get_add_on_licensesAsync()` kiểm tra từng ThemePack ID | `AuraDesk.ThemePack.{id}` |

```rust
#[derive(Debug, Clone, Serialize, Deserialize)]
pub enum LicenseTier {
    Free,
    Subscription,
    ProLifetime,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct LicenseInfo {
    pub tier: LicenseTier,
    pub is_active: bool,
    pub expires_at: Option<String>, // ISO8601
    pub add_ons: Vec<AddOnLicense>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AddOnLicense {
    pub product_id: String,
    pub is_active: bool,
    pub expires_at: Option<String>,
}
```

### 5.3 Chế độ Offline Cache License

Khi thiết bị thất mạng, ứng dụng vẫn cần cho phép sử dụng các tính năng đã mua trước đó.

```rust
pub struct LicenseCache {
    path: PathBuf,
    cached: Option<LicenseInfo>,
}

impl LicenseCache {
    pub fn save(&self, info: &LicenseInfo) -> Result<()> {
        let json = serde_json::to_string_pretty(info)?;
        std::fs::write(&self.path, json)?;
        Ok(())
    }

    pub fn load(&self) -> Result<Option<LicenseInfo>> {
        if !self.path.exists() { return Ok(None); }
        let json = std::fs::read_to_string(&self.path)?;
        Ok(Some(serde_json::from_str(&json)?))
    }

    pub fn is_cache_fresh(&self, max_age_hours: u64) -> bool {
        // Kiểm tra last modified của file cache
        // Nếu > max_age_hours và không có mạng -> coi là stale, chỉ cho phép Free tier
        unimplemented!()
    }
}
```

Luồng:
1. Khởi động: kiểm tra mạng.
2. Có mạng → gọi Store SDK → cập nhật `license_cache.json`.
3. Không mạng → đọc `license_cache.json` nếu còn fresh → cho phép dùng theo cached tier.
4. Không mạng và cache miss/stale → downgrade về Free tier, hiển thị thông báo "Vui lòng kết nối mạng để xác thực gói paid".

---

## 6. Giao tiếp IPC (Tauri Commands & Events) & Tối ưu RAM System Tray

### 6.1 Danh sách toàn bộ Tauri Commands

| Command | Mô tả | Tham số | Trả về |
|---------|-------|---------|--------|
| `app_init` | Khởi tạo ứng dụng, capture backup lần đầu | none | `AppInitResult` |
| `app_panic_revert` | 1-Click Panic Revert khôi phục nguyên trạng | `backup_id` | `bool` |
| `app_get_license` | Kiểm tra bản quyền (Store) | none | `LicenseInfo` |
| `app_purchase` | Mua hàng qua Microsoft Store | `product_id`, `offer_id?` | `PurchaseResult` |
| `theme_set` | Thiết lập theme (Light/Dark) | `theme: AppTheme` | `bool` |
| `theme_set_accent` | Thiết lập màu nhấn DWORD ABGR | `abgr: u32`, `prevalence: u32` | `bool` |
| `theme_set_wallpaper` | Thiết lập wallpaper tĩnh | `path: String` | `bool` |
| `wallpaper_live_start` | Bắt đầu live wallpaper (WorkerW injection) | `video_path: String` | `bool` |
| `wallpaper_live_stop` | Dừng live wallpaper, giải phóng HWND | none | `bool` |
| `wallpaper_live_pause` | Tạm dừng video (theo trạng thái hệ thống) | none | `bool` |
| `cursor_install` | Cài đặt bộ con trỏ | `pack_id: String` | `bool` |
| `cursor_uninstall` | Gỡ bộ con trỏ, khôi phục mặc định | none | `bool` |
| `folder_icon_apply` | Tùy chỉnh icon thư mục | `folder_path`, `icon_path` | `bool` |
| `folder_icon_remove` | Gỡ tùy chỉnh icon thư mục | `folder_path` | `bool` |
| `weather_refresh` | Làm mới thời tiết thủ công | none | `WeatherInfo` |
| `cloud_download` | Tải theme từ R2 | `object_key`, `dest` | `DownloadProgress` events |
| `cloud_cache_status` | Xem dung lượng cache | none | `CacheStatus` |
| `tray_hide_window` | Ẩn cửa sổ chính, giảm RAM | none | `bool` |
| `tray_show_window` | Hiển thị lại cửa sổ từ tray | none | `bool` |

Khai báo ví dụ:

```rust
#[tauri::command]
pub async fn app_init(state: State<'_, AppState>) -> Result<AppInitResponse, String> {
    // capture initial backup, check license, initialize scheduler
    unimplemented!()
}

#[tauri::command]
pub async fn theme_set_accent(abgr: u32, prevalence: u32) -> Result<bool, String> {
    aura_windows::theme::ThemeEngine::set_accent_color(AccentColor { abgr, color_prevalence: prevalence })
        .map_err(|e| e.to_string())
}
```

### 6.2 Tauri Events (Rust → React)

| Event | Payload | Mô tả |
|-------|---------|-------|
| `download-progress` | `{ object_key, downloaded, total, percent }` | Cập nhật thanh tiến độ tải R2 |
| `weather-updated` | `WeatherInfo` | Dữ liệu thời tiết mới từ scheduler |
| `license-changed` | `LicenseInfo` | Bản quyền thay đổi (mua thành công, hết hạn, offline) |
| `tray-state-changed` | `{ visible: boolean, ram_mb: f32 }` | Cửa sổ ẩn/hiện, thay đổi RAM |
| `backup-created` | `{ path: String }` | Backup state đã được tạo |

### 6.3 Chiến lược Destroy-on-Close, Recreate-on-Tray-Click

#### Vấn đề
WebView2 (`msedgewebview2.exe`) chiếm ~80–150MB RAM. Khi người dùng nhấn nút đóng (X), nếu chỉ ẩn cửa sổ thì tiến trình WebView2 vẫn sống và RAM tổng thể của AuraDesk vẫn cao (>100MB), vi phạm yêu cầu <35MB khi thu vào khay hệ thống.

#### Giải pháp

1. **Ngắt kết nối và hủy cửa sổ chính:**
   - Bắt sự kiện `tauri://window-close-requested` hoặc override nút đóng.
   - Gọi `window.close()` để hủy hoàn toàn `WebView2` process (`msedgewebview2.exe` kết thúc).
   - Tiến trình Rust nền (`auradesk.exe`) vẫn chạy, giữ System Tray icon, scheduler, tray menu.
   - Mức RAM của Rust process giảm xuống ~15–25MB (chỉ runtime Tokio, tray icon, scheduler).

2. **Lưu trạng thái UI trước khi đóng:**
   - Lưu trạng thái theme, vị trí cửa sổ, tab đang mở vào Zustand (để khôi phục khi mở lại).
   - Không xóa dữ liệu Zustand (dùng trong memory của Rust? Không—Zustand nằm ở React, sẽ bị mất khi WebView tắt. Cần lưu trữ tạm thời trong Rust `AppState` hoặc file session).

3. **Khởi tạo lại từ System Tray:**
   - Người dùng nhấp đúp vào tray icon (hoặc chọn "Restore" từ menu chuột phải).
   - Tauri tạo lại `WebView2` window mới (`tauri::WebviewWindowBuilder`).
   - React mount lại, Zustand re-hydrate từ Rust `AppState` qua command `app_get_session_state`.
   - WebView2 process khởi động lại, RAM tạm thời tăng nhưng đúng bằng nhu cầu sử dụng.

#### Mã mẫu (Rust)

```rust
// src-tauri/src/main.rs
fn main() {
    tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(|app, argv, cwd| {
            // Nếu user mở lại khi đã chạy: restore từ tray
            app.get_webview_window("main").unwrap().show().unwrap();
            app.get_webview_window("main").unwrap().set_focus().unwrap();
        }))
        .setup(|app| {
            let window = app.get_webview_window("main").unwrap();
            
            // Bắt sự kiện đóng cửa sổ
            let window_clone = window.clone();
            window.on_window_event(move |event| {
                if let tauri::WindowEvent::CloseRequested { .. } = event {
                    // Veto close mặc định, thay vào đó hủy webview và ẩn
                    window_clone.destroy().unwrap(); // hủy WebView2 process
                    // Tray vẫn còn, app chạy ngầm
                }
            });
            
            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            commands::tray_hide_window,
            commands::tray_show_window,
            // ... other commands
        ])
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}

// System tray menu handler
#[tauri::command]
pub async fn tray_show_window(app: AppHandle) -> Result<(), String> {
    let window = app.get_webview_window("main")
        .unwrap_or_else(|| {
            // Tạo lại window nếu đã bị destroy
            WebviewWindowBuilder::new(&app, "main", WebviewWindowUrl::App("/").into())
                .build()
                .unwrap()
        });
    window.show().unwrap();
    window.set_focus().unwrap();
    Ok(())
}

#[tauri::command]
pub async fn tray_hide_window(app: AppHandle) -> Result<(), String> {
    if let Some(window) = app.get_webview_window("main") {
        window.destroy().unwrap(); // Giải phóng WebView2, RAM về ~15-25MB
    }
    Ok(())
}
```

**Mục tiêu RAM:**
- Trình duyệt WebView2 đang mở: 80–150MB.
- Sau khi `destroy()` và ẩn vào tray: Rust process + tray + scheduler ≈ 15–25MB.
- CPU khi chạy ngầm: < 1% (chỉ có `tokio::time::interval` timer mỗi 15 phút cho weather, không có loop vẽ).

---

## 7. Kế hoạch Triển khai theo Bước cho AI Coding Agent

Dự án chia thành 6 Phase. Mỗi Phase chứa các Atomic Task rõ ràng. Mỗi task phải có file output cụ thể và test acceptence.

### Phase 1: Fondacija Workspace & `aura-win32` Core

**Task 1.1 — Tạo cấu trúc thư mục & Cargo Workspace**
- Tạo file `Cargo.toml` root (virtual workspace) với 3 members.
- Tạo `crates/aura-win32/Cargo.toml`, `crates/aura-flipclock-scr/Cargo.toml`, `src-tauri/Cargo.toml`.
- Cấu hình `.cargo/config.toml`, `tauri.conf.json`, `package.json`, `vite.config.ts`, `tailwind.config.js`.
- **Acceptance:** `cargo build --workspace` thành công không lỗi.

**Task 1.2 — Xây dựng `aura-win32::error` và `registry` helper**
- `src/error.rs`: enum `AuraWin32Error` với `thiserror`.
- `src/registry.rs`: helper đọc/ghi DWORD, String, Binary trong `HKCU` (`RegOpenKeyExW`, `RegSetValueExW`, `RegQueryValueExW`).
- **Acceptance:** Unit test ghi/đọc một giá trị DWORD test vào `HKCU\Software\AuraDesk\Test`.

**Task 1.3 — Triển khai `BackupEngine` & `backup_state.json`**
- `src/backup.rs`: struct `BackupState`, `SystemSnapshot`, `RegistrySnapshots`.
- Hàm `capture_initial_state()` đọc wallpaper, theme, accent, cursor từ registry + file hệ thống.
- Lưu thành `backup_state.json` tại `%LocalAppData%\AuraDesk\`.
- **Acceptance:** Chạy hàm capture, file JSON được tạo đúng schema, có thể reload lại.

**Task 1.4 — Triển khai `Panic Revert`**
- Hàm `panic_revert()` ghi ngược registry từ backup, gọi `SystemParametersInfoW(SPI_SETDESKWALLPAPER)`, xóa `desktop.ini` custom.
- **Acceptance:** Thay đổi theme, sau đó gọi panic revert, registry và wallpaper quay lại trạng thái ban đầu.

### Phase 2: Theme, Accent, Wallpaper & Cursor

**Task 2.1 — Static Theme & Accent Color Sync**
- `src/theme.rs`: `ThemeEngine::set_app_theme`, `set_accent_color`, `set_wallpaper`.
- Hàm `rgb_to_abgr`.
- Gọi `SystemParametersInfoW(SPI_SETDESKWALLPAPER)` và ghi registry `HKCU\...\Personalize`, `HKCU\Software\Microsoft\Windows\DWM`.
- **Acceptance:** Đổi màu nhấn trong registry reflect ngay lập tức vào Windows (khởi động lại explorer không cần thiết nếu gửi `WM_SETTINGCHANGE`).

**Task 2.2 — Live Wallpaper Engine (`WorkerW` Injection)**
- `src/wallpaper.rs`: `WorkerWEngine` tìm `Progman`, gửi `0x052C`, `EnumWindows` tìm `SHELLDLL_DefView`, lấy `WorkerW`, `SetParent` cửa sổ video.
- Hàm pause/resume bằng `SHQueryUserNotificationState` hoặc kiểm tra foreground fullscreen.
- **Acceptance:** Video hiển thị dưới các icon desktop (kể cả khi chuột nhấp chuông desktop). Video pause khi trình duyệt toàn màn hình.

**Task 2.3 — Cursor Pack Installer**
- `src/cursor.rs`: Bảng 15 khóa con trỏ, ghi `HKCU\Control Panel\Cursors`, gọi `SystemParametersInfoW(SPI_SETCURSORS, ...)`.
- **Acceptance:** Cài một bộ con trỏ test, con trỏ chuột thay đổi ngay lập tức mà không cần đăng xuất.

**Task 2.4 — Safe Folder Icon Customizer**
- `src/folder_icon.rs`: Tạo `desktop.ini`, set `FILE_ATTRIBUTE_HIDDEN|SYSTEM` cho file, `READONLY` cho thư mục, gọi `SHChangeNotify`.
- **Acceptance:** Thư mục trên Desktop hiển thị icon custom, file `desktop.ini` ẩn, thu icon xem lại đúng.

### Phase 3: Frontend React + Tauri IPC (Core UI)

**Task 3.1 — Scaffold Frontend & Zustand Stores**
- Tạo React 18 + TypeScript + Vite + Tailwind.
- Stores: `themeStore`, `uiStore`, `licenseStore`, `cacheStore`.
- Theme dark acrylic CSS (backdrop-filter, mica-like).
- **Acceptance:** `npm run dev` chạy, giao diện trống hiển thị đúng dark mode.

**Task 3.2 — Tạo Typed Tauri Invoke Wrappers**
- `src/lib/api.ts`: wrapper quanh `invoke` từ `@tauri-apps/api/tauri`.
- Types cho mọi command/response.
- **Acceptance:** Gọi `app_init` từ React, nhận phản hồi đúng kiểu TypeScript.

**Task 3.3 — Theme & Accent UI**
- Components: `ThemePicker`, `AccentColorPicker`, `WallpaperPreview`.
- Gắn commands `theme_set`, `theme_set_accent`, `theme_set_wallpaper`.
- **Acceptance:** Chọn màu trên UI thay đổi registry và wallpaper thật trên Windows.

**Task 3.4 — System Tray & Destroy/Recreate**
- `src-tauri/src/tray/`: tạo tray icon, menu chuột phải (Show/Hide/Exit).
- Override nút đóng: `destroy()` WebView thay vì `hide()`.
- Command `tray_show_window` tạo lại window nếu cần.
- **Acceptance:** Đóng cửa sổ → RAM giảm xuống <35MB (tray vẫn sống). Nhấp tray → cửa sổ hiện lại.

### Phase 4: Scheduler, Weather & Cloud (R2)

**Task 4.1 — Dynamic Time & Weather Scheduler**
- `src-tauri/src/scheduler/weather.rs`: `tokio::time::interval` 15 phút, gọi Open-Meteo, cache kết quả.
- Map WMO code → 5 trạng thái.
- Gửi Tauri event `weather-updated` về React.
- **Acceptance:** Sau 15 giây (test interval ngắn), UI hiển thị thời tiết và trạng thái `day`/`night` đúng.

**Task 4.2 — Cloudflare R2 Client & Local Cache**
- `src-tauri/src/cloud/r2_client.rs`: async streaming download, progress callback, SHA-256 verify.
- Quản lý thư mục `%LocalAppData%\AuraDesk\Cache`, LRU cleanup khi vượt quota.
- **Acceptance:** Tải một file test từ R2, hash khớp, progress event được đẩy lên React UI.

**Task 4.3 — Theme Manifest & Catalog UI**
- Parse `theme_manifest.json` và `catalog_index.json`.
- Component `AddonStore` hiển thị danh sách theme, nút mua/tải.
- **Acceptance:** Danh sách theme từ manifest hiển thị đúng, nhấn tải → progress bar chạy.

### Phase 5: Microsoft Store IAP & License

**Task 5.1 — StoreContext Wrapper**
- `src-tauri/src/store/license.rs`: khởi tạo `StoreContext`, gắn `HWND` bằng `IInitializeWithWindow`.
- Hàm `get_license_async`, `request_purchase_async`.
- **Acceptance:** App khởi động, gọi `get_license`, nhận `LicenseInfo` (mock hoặc thật tuỳ môi trường test).

**Task 5.2 — License Tier Logic & Offline Cache**
- Enum `LicenseTier`: Free, Subscription, ProLifetime.
- `LicenseCache` lưu `license_cache.json`, kiểm tra freshness.
- Luồng offline: nếu mất mạng và cache fresh → dùng cached tier; nếu stale → downgrade Free.
- **Acceptance:** Tắt mạng, khởi động app, vẫn hiển thị đúng tier đã mua trước đó (nếu cache còn fresh).

**Task 5.3 — Store UI Components**
- `LicenseStatus`, `PurchaseButton`, `AddonStore`.
- Gắn commands `app_get_license`, `app_purchase`.
- **Acceptance:** Nút "Mua Pro" gọi Store dialog, sau khi mua thành công `license-changed` event cập nhật UI.

### Phase 6: FlipClock SCR & Final Polish

**Task 6.1 — Cấu hình `AuraFlipClock.scr` Build**
- `crates/aura-flipclock-scr/Cargo.toml`, `build.rs`, `scripts/build-scr.ps1`.
- Output file `.scr` trong `target/debug/` và `target/release/`.
- **Acceptance:** `cargo build -p aura-flipclock-scr` sinh ra file `AuraFlipClock.scr`.

**Task 6.2 — Parse Args & Preview Mode (`/p`)**
- `src/args.rs`: parse `/s`, `/c`, `/p <HWND>`.
- `src/preview.rs`: nhúng cửa sổ đồng hồ vào `HWND` hộp thoại Screen Saver Settings.
- **Acceptance:** Chạy `AuraFlipClock.scr /p 12345` với HWND hợp lệ, đồng hồ hiển thị trong khung preview.

**Task 6.3 — Pixel Shifting & Input Threshold**
- `src/burnin.rs`: PixelShifter dịch chuyển đồng hồ elip nhỏ mỗi 20 giây.
- `src/input.rs`: `WM_MOUSEMOVE` threshold, `WM_KEYDOWN` thoát <50ms.
- **Acceptance:** Di chuyển chuột ngang qua ngưỡng → screen saver thoát ngay. Bấm phím bất kỳ → thoát.

**Task 6.4 — Integration Test & RAM Benchmark**
- Chạy toàn bộ app, đóng cửa sổ chính, đo RAM Rust process (Process Explorer / Task Manager).
- Mục tiêu: < 35MB, lý tưởng 15–25MB.
- CPU idle < 1%.
- **Acceptance:** Báo cáo RAM/CPU đạt tiêu chuẩn.

### Phase 7: Microsoft Store Packaging & CI/CD (Optional)

**Task 7.1 — MSIX Packaging**
- Cấu hình `tauri.conf.json` windows MSI/MSIX.
- Code signing certificate (EV hoặc Store cert).
- **Acceptance:** Sinh ra file `.msix` có thể cài trên Windows 10/11.

**Task 7.2 — GitHub Actions CI**
- Workflow build Rust + Frontend, chạy test, tạo release artifact.
- **Acceptance:** Push tag triggers build và upload `.msix` + `.scr` vào GitHub Release.

---

## Kết luận

Tài liệu này định nghĩa toàn bộ thiết kế kỹ thuật cho AuraDesk:
- **Multi-binary workspace:** `auradesk.exe` (Tauri) + `AuraFlipClock.scr` (screen saver) chia sẻ `aura-win32`.
- **Chỉ tác động HKCU**, không patch DLL hệ thống, có Panic Revert 1-click.
- **RAM tray < 35MB** thông qua WebView2 destroy-on-close.
- **Store IAP** qua `windows::Services::Store`, có offline cache license.
- **Cloud R2** với SHA-256 verify và LRU cache.

AI Coding Agent có thể bắt đầu code từ **Phase 1, Task 1.1** và tiến hành tuần tự theo danh sách atomic tasks ở trên.
