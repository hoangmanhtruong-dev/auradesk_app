use aura_win32::catalog::{CatalogManifest, CatalogValidator, CollectionItem};
use aura_win32::cursor::{install_cursor_pack, CursorPack};
use aura_win32::icon::apply_folder_icon;
use aura_win32::theme::{rgb_to_abgr, set_accent_color, set_app_theme, AppTheme};
use aura_win32::wallpaper::set_wallpaper;
use serde::{Deserialize, Serialize};
use std::path::{Component, Path, PathBuf};
use std::sync::{Mutex, OnceLock};
use std::time::SystemTime;
use tauri::{AppHandle, Manager, WebviewWindow};

use crate::commands::folder::validate_safe_user_folder;
use crate::commands::mutation;
use crate::commands::store::license::{effective_tier, LicenseTier};
use crate::state::AppStateHandle;

/// Trả về thư mục lưu tài sản dùng chung ngoài `%LOCALAPPDATA%` (`%USERPROFILE%\.auradesk`)
/// để thoát khỏi MSIX Filesystem Virtualization — giúp `explorer.exe`, trình tải con trỏ và
/// dịch vụ âm thanh Windows ngoài sandbox đọc được trực tiếp `.cur`, `.ico`, `.wav` và hình nền.
pub(crate) fn shared_shell_assets_root() -> Result<PathBuf, String> {
    if let Ok(profile) = std::env::var("USERPROFILE") {
        let trimmed = profile.trim();
        if !trimmed.is_empty() {
            return Ok(PathBuf::from(trimmed).join(".auradesk"));
        }
    }
    let local = std::env::var("LOCALAPPDATA")
        .map_err(|_| "Không tìm thấy biến môi trường USERPROFILE/LOCALAPPDATA".to_string())?;
    Ok(PathBuf::from(local).join("AuraDesk"))
}

pub(crate) fn resolve_library_dir(app: &AppHandle) -> PathBuf {
    // 1. CHỈ ở bản debug mới tìm theo CARGO_MANIFEST_DIR (tránh lộ đường dẫn máy dev trong bản Release)
    #[cfg(debug_assertions)]
    {
        let manifest_root = Path::new(env!("CARGO_MANIFEST_DIR"));
        let mut check_ancestor = Some(manifest_root);
        while let Some(ancestor) = check_ancestor {
            let pub_lib = ancestor.join("public").join("library");
            if pub_lib.join("catalog.json").exists() {
                return pub_lib;
            }
            let dist_lib = ancestor.join("dist").join("library");
            if dist_lib.join("catalog.json").exists() {
                return dist_lib;
            }
            let direct_lib = ancestor.join("library");
            if direct_lib.join("catalog.json").exists() {
                return direct_lib;
            }
            check_ancestor = ancestor.parent();
        }
    }

    // 2. Resource directory khi đóng gói Tauri (Tauri v2)
    if let Ok(res_dir) = app.path().resource_dir() {
        let candidates = [
            res_dir.join("library"),
            res_dir.join("public").join("library"),
            res_dir.join("_up_").join("public").join("library"),
            res_dir.clone(),
        ];
        for candidate in candidates {
            if candidate.join("catalog.json").exists() {
                return candidate;
            }
        }
    }

    // 3. Kiểm tra duyệt ngược các cấp thư mục cha từ file .exe đang chạy (MSIX / portable)
    if let Ok(exe) = std::env::current_exe() {
        let mut curr = exe.parent();
        for _ in 0..6 {
            if let Some(dir) = curr {
                let candidates = [
                    dir.join("library"),
                    dir.join("public").join("library"),
                    dir.join("dist").join("library"),
                ];
                for candidate in candidates {
                    if candidate.join("catalog.json").exists() {
                        return candidate;
                    }
                }
                curr = dir.parent();
            } else {
                break;
            }
        }
    }

    // 4. Thư mục hiện tại (CWD) và duyệt ngược các cấp cha
    if let Ok(cwd) = std::env::current_dir() {
        let mut curr = Some(cwd.as_path());
        for _ in 0..5 {
            if let Some(dir) = curr {
                let candidates = [
                    dir.join("public").join("library"),
                    dir.join("dist").join("library"),
                    dir.join("library"),
                ];
                for candidate in candidates {
                    if candidate.join("catalog.json").exists() {
                        return candidate;
                    }
                }
                curr = dir.parent();
            } else {
                break;
            }
        }
    }

    // 5. Fallback từ LOCALAPPDATA nếu có
    if let Ok(local) = std::env::var("LOCALAPPDATA") {
        let app_lib = PathBuf::from(local).join("AuraDesk").join("library");
        if app_lib.join("catalog.json").exists() {
            return app_lib;
        }
    }

    PathBuf::from("public").join("library")
}

const FILE_ATTRIBUTE_REPARSE_POINT: u32 = 0x0400;

/// Kiểm tra tên tệp/thư mục có trùng tên thiết bị dành riêng của Windows (CON, NUL, COM1..9, LPT1..9...) không.
fn is_windows_reserved_device_name(segment: &str) -> bool {
    let stem = segment.split('.').next().unwrap_or(segment);
    matches!(
        stem.to_ascii_uppercase().as_str(),
        "CON"
            | "PRN"
            | "AUX"
            | "NUL"
            | "COM1"
            | "COM2"
            | "COM3"
            | "COM4"
            | "COM5"
            | "COM6"
            | "COM7"
            | "COM8"
            | "COM9"
            | "LPT1"
            | "LPT2"
            | "LPT3"
            | "LPT4"
            | "LPT5"
            | "LPT6"
            | "LPT7"
            | "LPT8"
            | "LPT9"
    )
}

fn is_reparse_or_symlink(meta: &std::fs::Metadata) -> bool {
    if meta.file_type().is_symlink() {
        return true;
    }
    #[cfg(windows)]
    {
        use std::os::windows::fs::MetadataExt;
        if (meta.file_attributes() & FILE_ATTRIBUTE_REPARSE_POINT) != 0 {
            return true;
        }
    }
    false
}

/// Kiểm tra đường dẫn tương đối đích nằm gọn trong `ActiveAssets`,
/// từ chối `..`, đường dẫn gốc/ổ đĩa, ký tự NTFS ADS (`:`), tên thiết bị Windows và dấu chấm/khoảng trắng cuối.
fn validate_relative_asset_dest(rel_dest: &Path) -> Result<PathBuf, String> {
    let mut sanitized = PathBuf::new();
    for comp in rel_dest.components() {
        match comp {
            Component::Normal(seg) => {
                let s = seg.to_string_lossy();
                if s.is_empty()
                    || s.contains(':')
                    || s.contains('\0')
                    || s.contains('/')
                    || s.contains('\\')
                    || s.ends_with('.')
                    || s.ends_with(' ')
                    || is_windows_reserved_device_name(&s)
                {
                    return Err(format!(
                        "Đường dẫn đích tài sản không hợp lệ: {:?}",
                        rel_dest
                    ));
                }
                sanitized.push(seg);
            }
            Component::CurDir => {}
            Component::ParentDir | Component::RootDir | Component::Prefix(_) => {
                return Err(format!(
                    "Từ chối đường dẫn đích thoát khỏi ActiveAssets: {:?}",
                    rel_dest
                ));
            }
        }
    }

    if sanitized.as_os_str().is_empty() {
        return Err("Đường dẫn đích tài sản không được rỗng".to_string());
    }
    Ok(sanitized)
}

fn copy_to_active_in(active_base: &Path, src: &Path, rel_dest: &Path) -> Result<PathBuf, String> {
    let safe_rel = validate_relative_asset_dest(rel_dest)?;
    std::fs::create_dir_all(active_base)
        .map_err(|e| format!("create_dir_all(active_base) failed: {}", e))?;
    let canon_base = std::fs::canonicalize(active_base)
        .map_err(|e| format!("canonicalize(active_base) failed: {}", e))?;

    let components: Vec<&std::ffi::OsStr> = safe_rel
        .components()
        .filter_map(|c| match c {
            Component::Normal(seg) => Some(seg),
            _ => None,
        })
        .collect();
    let (file_name, parent_dirs) = components
        .split_last()
        .ok_or_else(|| "Đường dẫn đích tài sản không có tên tệp".to_string())?;

    // Duyệt và kiểm tra từng thư mục trung gian trước khi tạo mới để chặn junction/symlink escape
    let mut cur_dir = canon_base.clone();
    for seg in parent_dirs {
        let next_dir = cur_dir.join(seg);
        match std::fs::symlink_metadata(&next_dir) {
            Ok(meta) => {
                if is_reparse_or_symlink(&meta) {
                    return Err(format!(
                        "Từ chối đi qua liên kết biểu tượng/junction trong ActiveAssets: {:?}",
                        rel_dest
                    ));
                }
                if !meta.is_dir() {
                    return Err(format!(
                        "Thành phần trung gian không phải thư mục trong ActiveAssets: {:?}",
                        rel_dest
                    ));
                }
            }
            Err(err) if err.kind() == std::io::ErrorKind::NotFound => {
                std::fs::create_dir(&next_dir)
                    .map_err(|e| format!("create_dir failed: {}", e))?;
            }
            Err(err) => {
                return Err(format!("Không kiểm tra được thư mục đích: {}", err));
            }
        }
        let canon_next = std::fs::canonicalize(&next_dir)
            .map_err(|e| format!("canonicalize(parent) failed: {}", e))?;
        if !canon_next.starts_with(&canon_base) {
            return Err(format!(
                "Đích sao chép vượt ra ngoài thư mục ActiveAssets: {:?}",
                rel_dest
            ));
        }
        cur_dir = canon_next;
    }

    let canon_dest = cur_dir.join(file_name);
    if let Ok(meta) = std::fs::symlink_metadata(&canon_dest) {
        if is_reparse_or_symlink(&meta) {
            return Err(format!(
                "Từ chối ghi đè liên kết biểu tượng/junction trong ActiveAssets: {:?}",
                rel_dest
            ));
        }
        if meta.is_dir() {
            return Err(format!(
                "Đích sao chép trùng với thư mục hiện có trong ActiveAssets: {:?}",
                rel_dest
            ));
        }
    }

    std::fs::copy(src, &canon_dest)
        .map_err(|e| format!("Copy failed from {:?} to {:?}: {}", src, canon_dest, e))?;

    let verified_dest = std::fs::canonicalize(&canon_dest)
        .map_err(|e| format!("canonicalize(dest) failed: {}", e))?;
    if !verified_dest.starts_with(&canon_base) {
        let _ = std::fs::remove_file(&canon_dest);
        return Err(format!(
            "Tệp đích thoát khỏi thư mục ActiveAssets: {:?}",
            rel_dest
        ));
    }

    // Trả về đường dẫn Win32 sạch (không chứa tiền tố `\\?\`) để tương thích SPI_SETDESKWALLPAPER/desktop.ini
    Ok(active_base.join(&safe_rel))
}

/// Sao chép tài sản (wallpaper/cursor/icon) ra `%USERPROFILE%\.auradesk\ActiveAssets`
/// để mọi tiến trình Windows ngoài MSIX container đều đọc được ổn định.
pub(crate) fn copy_to_active(src: &Path, rel_dest: &Path) -> Result<PathBuf, String> {
    let active_base = shared_shell_assets_root()?.join("ActiveAssets");
    copy_to_active_in(&active_base, src, rel_dest)
}

pub(crate) fn parse_hex(hex: &str) -> Option<(u8, u8, u8)> {
    aura_win32::parse_hex_rgb(hex)
}

/// Giải mã màu nhấn RGB của một CollectionItem một cách chính xác:
/// Ưu tiên mã Hex trực tiếp ở `collection.color`, sau đó `collection.accent`,
/// rồi mới tra cứu asset ID trong `manifest.assets` (fix lỗi 0/36 bộ sưu tập đổi màu Accent).
pub(crate) fn resolve_collection_accent_rgb(
    collection: &CollectionItem,
    manifest: &CatalogManifest,
) -> Option<(u8, u8, u8)> {
    if let Some(rgb) = parse_hex(&collection.color) {
        return Some(rgb);
    }
    if let Some(rgb) = parse_hex(&collection.accent) {
        return Some(rgb);
    }
    manifest
        .assets
        .iter()
        .find(|a| {
            a.kind == "color"
                && ((!collection.accent.is_empty() && a.id == collection.accent)
                    || (!collection.color.is_empty() && a.id == collection.color))
        })
        .and_then(|a| a.color.as_deref())
        .and_then(parse_hex)
}

/// Xác định hạng bản quyền bắt buộc cho một bộ sưu tập từ dữ liệu catalog đóng gói (không tin file cache sửa tay).
pub(crate) fn collection_required_tier(collection: &CollectionItem) -> &'static str {
    collection.required_tier()
}

fn ensure_tier_allows(tier: LicenseTier, required: &str, item_label: &str) -> Result<(), String> {
    if tier.allows(required) {
        Ok(())
    } else {
        Err(format!(
            "'{}' yêu cầu gói {} (hiện tại: {}). Vui lòng nâng cấp bản Pro để sử dụng.",
            item_label,
            required,
            tier.label()
        ))
    }
}

struct CachedCatalog {
    path: PathBuf,
    modified: Option<SystemTime>,
    len: u64,
    manifest: CatalogManifest,
}

static CATALOG_CACHE: OnceLock<Mutex<Option<CachedCatalog>>> = OnceLock::new();

fn load_catalog_blocking(lib_dir: &Path) -> Result<CatalogManifest, String> {
    let catalog_path = lib_dir.join("catalog.json");
    if !catalog_path.exists() {
        return Err(format!("Catalog file not found at {:?}", catalog_path));
    }

    let meta = std::fs::metadata(&catalog_path)
        .map_err(|e| format!("Failed to stat catalog file: {}", e))?;
    let modified = meta.modified().ok();
    let len = meta.len();

    let cache_mutex = CATALOG_CACHE.get_or_init(|| Mutex::new(None));
    {
        let guard = cache_mutex.lock().unwrap_or_else(|e| e.into_inner());
        if let Some(cached) = guard.as_ref() {
            if cached.path == catalog_path && cached.modified == modified && cached.len == len {
                return Ok(cached.manifest.clone());
            }
        }
    }

    let content = std::fs::read_to_string(&catalog_path)
        .map_err(|e| format!("Failed to read catalog file: {}", e))?;
    let manifest: CatalogManifest = serde_json::from_str(&content)
        .map_err(|e| format!("Failed to parse catalog JSON: {}", e))?;

    CatalogValidator::validate(&manifest, Some(lib_dir))
        .map_err(|e| format!("Catalog validation error: {}", e))?;

    {
        let mut guard = cache_mutex.lock().unwrap_or_else(|e| e.into_inner());
        *guard = Some(CachedCatalog {
            path: catalog_path,
            modified,
            len,
            manifest: manifest.clone(),
        });
    }

    Ok(manifest)
}

/// Nạp và kiểm định toàn bộ thư viện catalog từ đĩa (chạy trên blocking pool để không nghẽn Tokio worker)
#[tauri::command]
pub async fn catalog_load(app: AppHandle) -> Result<CatalogManifest, String> {
    let lib_dir = resolve_library_dir(&app);
    tokio::task::spawn_blocking(move || load_catalog_blocking(&lib_dir))
        .await
        .map_err(|e| format!("Lỗi luồng nạp catalog: {}", e))?
}

/// Lấy thông tin chi tiết một bộ phối (collection) theo ID
#[tauri::command]
pub async fn catalog_get_collection(
    id: String,
    app: AppHandle,
) -> Result<Option<CollectionItem>, String> {
    let manifest = catalog_load(app).await?;
    Ok(manifest.collections.into_iter().find(|c| c.id == id))
}

#[derive(Debug, Deserialize)]
pub struct ApplyCollectionRequest {
    pub collection_id: String,
    pub apply_theme: bool,
    pub apply_accent: bool,
    pub apply_wallpaper: bool,
    pub apply_cursor: bool,
    pub target_folder_path: Option<String>,
}

#[derive(Debug, Serialize)]
pub struct ApplyCollectionResponse {
    pub success: bool,
    pub applied_items: Vec<String>,
}

/// Áp dụng bộ sưu tập với cơ chế Atomic Transaction Coordinator, kiểm tra bản quyền và Rollback an toàn
#[tauri::command]
pub async fn catalog_apply_collection(
    window: WebviewWindow,
    req: ApplyCollectionRequest,
    app: AppHandle,
    state: AppStateHandle<'_>,
) -> Result<ApplyCollectionResponse, String> {
    mutation::require_main_window(&window)?;

    // Xác thực thư mục mục tiêu bằng validator canonicalize trước khi chạm vào đĩa
    let validated_folder = match req.target_folder_path.as_deref().map(str::trim) {
        Some(folder) if !folder.is_empty() => Some(validate_safe_user_folder(folder)?),
        _ => None,
    };

    let (lib_dir, manifest, collection) = prepare_collection(&app, &state, &req.collection_id).await?;

    let folder_str = validated_folder
        .as_ref()
        .map(|p| p.to_string_lossy().to_string());
    let _guard = match folder_str.as_deref() {
        Some(folder) => mutation::begin_apply_for_folder(&state, folder).await?,
        None => mutation::begin_apply(&state).await?,
    };

    let result = apply_collection_parts(lib_dir, manifest, collection, req, folder_str).await;

    match result {
        Ok(applied_items) => Ok(ApplyCollectionResponse {
            success: true,
            applied_items,
        }),
        Err(err) => {
            let rolled = mutation::rollback_last(&state).await;
            Err(format!(
                "Lỗi khi áp dụng bộ sưu tập ({}): {}",
                mutation::rollback_status_suffix(rolled),
                err
            ))
        }
    }
}

async fn prepare_collection(app: &AppHandle, state: &crate::state::AppState, id: &str)
    -> Result<(PathBuf, CatalogManifest, CollectionItem), String>
{
    let lib_dir = resolve_library_dir(app);
    let manifest = catalog_load(app.clone()).await?;
    let collection = manifest
        .collections
        .iter()
        .find(|c| c.id == id)
        .cloned()
        .ok_or_else(|| format!("Collection {} not found", id))?;

    // Kiểm tra bản quyền phía backend
    let tier = {
        let cache = state.license_cache.lock().await;
        effective_tier(&cache)
    };
    ensure_tier_allows(tier, collection_required_tier(&collection), &collection.name)?;

    Ok((lib_dir, manifest, collection))
}

pub(crate) async fn automatic_collection(app: &AppHandle, state: &crate::state::AppState, id: &str) -> Result<String, String> {
    let (dir, manifest, collection) = prepare_collection(app, state, id).await?;
    let name = collection.name.clone();
    let req = ApplyCollectionRequest {
        collection_id: id.to_owned(),
        apply_theme: true, apply_accent: true, apply_wallpaper: true,
        apply_cursor: false, target_folder_path: None,
    };
    apply_collection_parts(dir, manifest, collection, req, None).await?;
    Ok(name)
}

async fn apply_collection_parts(
    lib_dir: PathBuf, manifest: CatalogManifest, collection: CollectionItem,
    req: ApplyCollectionRequest, folder_str: Option<String>,
) -> Result<Vec<String>, String> {
    tokio::task::spawn_blocking(move || -> Result<Vec<String>, String> {
        let mut applied_items = Vec::new();

        // 1. Chế độ giao diện (Light/Dark)
        if req.apply_theme {
            let app_theme = match collection.mode.to_lowercase().as_str() {
                "light" => AppTheme::Light,
                _ => AppTheme::Dark,
            };
            set_app_theme(app_theme).map_err(|e| e.to_string())?;
            applied_items.push("theme".to_string());
        }

        // 2. Màu nhấn (Accent color)
        if req.apply_accent {
            if let Some((r, g, b)) = resolve_collection_accent_rgb(&collection, &manifest) {
                let abgr = rgb_to_abgr(r, g, b, 255);
                set_accent_color(abgr, 0).map_err(|e| e.to_string())?;
                applied_items.push("accent".to_string());
            }
        }

        // 3. Hình nền (Wallpaper)
        if req.apply_wallpaper {
            if let Some(wp_asset) = manifest.assets.iter().find(|a| a.id == collection.wallpaper) {
                if let Some(rel_path) = &wp_asset.path {
                    let src = lib_dir.join(rel_path);
                    if src.exists() {
                        let file_name = src.file_name().ok_or("Invalid wallpaper file name")?;
                        let rel_dest = PathBuf::from("wallpapers").join(file_name);
                        let dest = copy_to_active(&src, &rel_dest)?;
                        set_wallpaper(&dest.to_string_lossy()).map_err(|e| e.to_string())?;
                        applied_items.push("wallpaper".to_string());
                    }
                }
            }
        }

        // 4. Con trỏ chuột (Cursor scheme 15 roles)
        if req.apply_cursor {
            if let Some(cursor_asset) = manifest.assets.iter().find(|a| a.id == collection.cursor) {
                if let Some(roles_map) = &cursor_asset.roles {
                    let mut paths = Vec::new();
                    for (role, role_info) in roles_map {
                        let src = lib_dir.join(&role_info.path);
                        if src.exists() {
                            let file_name = src.file_name().ok_or("Invalid cursor file name")?;
                            let rel_dest =
                                PathBuf::from("cursors").join(&cursor_asset.id).join(file_name);
                            let dest = copy_to_active(&src, &rel_dest)?;
                            paths.push((role.clone(), dest.to_string_lossy().to_string()));
                        }
                    }
                    if !paths.is_empty() {
                        install_cursor_pack(&CursorPack {
                            name: cursor_asset.name.clone(),
                            paths,
                        })
                        .map_err(|e| e.to_string())?;
                        applied_items.push("cursor".to_string());
                    }
                }
            }
        }

        // 5. Icon thư mục (đã được xác thực an toàn)
        if let Some(target_folder) = &folder_str {
            if let Some(icon_asset) = manifest.assets.iter().find(|a| a.id == collection.icon) {
                if let Some(icons_list) = &icon_asset.icons {
                    if let Some(folder_icon) = icons_list
                        .iter()
                        .find(|i| i.id.contains("folder") || i.id == "default")
                    {
                        let src = lib_dir.join(&folder_icon.path);
                        if src.exists() {
                            let file_name = src.file_name().ok_or("Invalid icon file name")?;
                            let rel_dest =
                                PathBuf::from("icons").join(&icon_asset.id).join(file_name);
                            let dest = copy_to_active(&src, &rel_dest)?;
                            apply_folder_icon(target_folder, &dest.to_string_lossy(), 0)
                                .map_err(|e| e.to_string())?;
                            applied_items.push("folder_icon".to_string());
                        }
                    }
                }
            }
        }

        Ok(applied_items)
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng bộ sưu tập: {}", e))?

}

#[derive(Debug, Deserialize)]
pub struct ApplySingleAssetRequest {
    pub asset_type: String, // "theme" | "color" | "wallpaper" | "cursor" | "icon"
    pub value: String,      // e.g. "Dark", "#00f0ff", asset ID
    pub target_folder_path: Option<String>,
}

/// Áp dụng riêng lẻ từng thành phần từ Thư viện Offline
#[tauri::command]
pub async fn catalog_apply_single_asset(
    window: WebviewWindow,
    req: ApplySingleAssetRequest,
    app: AppHandle,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;

    let validated_folder = match req.target_folder_path.as_deref().map(str::trim) {
        Some(folder) if !folder.is_empty() => Some(validate_safe_user_folder(folder)?),
        _ => None,
    };

    let lib_dir = resolve_library_dir(&app);
    let manifest = catalog_load(app).await?;

    // Kiểm tra bản quyền phía backend cho các asset thuộc gói Pro (cloud wallpapers)
    if req.asset_type == "wallpaper" {
        if let Some(asset) = manifest
            .assets
            .iter()
            .find(|a| a.id == req.value && a.kind == "wallpaper")
        {
            let is_cloud_wp = manifest
                .collections
                .iter()
                .any(|c| c.wallpaper == asset.id && collection_required_tier(c) == "pro");
            if is_cloud_wp {
                let tier = {
                    let cache = state.license_cache.lock().await;
                    effective_tier(&cache)
                };
                ensure_tier_allows(tier, "pro", &asset.name)?;
            }
        }
    }

    let folder_str = validated_folder
        .as_ref()
        .map(|p| p.to_string_lossy().to_string());
    let _guard = match folder_str.as_deref() {
        Some(folder) => mutation::begin_apply_for_folder(&state, folder).await?,
        None => mutation::begin_apply(&state).await?,
    };

    let result = tokio::task::spawn_blocking(move || -> Result<(), String> {
        match req.asset_type.as_str() {
            "theme" => {
                let mode = match req.value.to_lowercase().as_str() {
                    "light" => AppTheme::Light,
                    _ => AppTheme::Dark,
                };
                set_app_theme(mode).map_err(|e| e.to_string())?;
            }
            "color" => {
                let hex = if req.value.starts_with('#') {
                    req.value.clone()
                } else if let Some(asset) = manifest
                    .assets
                    .iter()
                    .find(|a| a.id == req.value && a.kind == "color")
                {
                    asset.color.clone().unwrap_or_else(|| "#0078D7".to_string())
                } else {
                    return Err(format!("Color {} not found", req.value));
                };

                let (r, g, b) = parse_hex(&hex).ok_or("Invalid hex color")?;
                let abgr = rgb_to_abgr(r, g, b, 255);
                set_accent_color(abgr, 0).map_err(|e| e.to_string())?;
            }
            "wallpaper" => {
                let asset = manifest
                    .assets
                    .iter()
                    .find(|a| a.id == req.value && a.kind == "wallpaper")
                    .ok_or_else(|| format!("Wallpaper {} not found", req.value))?;
                let rel_path = asset.path.as_ref().ok_or("Wallpaper path is empty")?;
                let src = lib_dir.join(rel_path);
                let file_name = src.file_name().ok_or("Invalid wallpaper file name")?;
                let rel_dest = PathBuf::from("wallpapers").join(file_name);
                let dest = copy_to_active(&src, &rel_dest)?;
                set_wallpaper(&dest.to_string_lossy()).map_err(|e| e.to_string())?;
            }
            "cursor" => {
                let asset = manifest
                    .assets
                    .iter()
                    .find(|a| a.id == req.value && a.kind == "cursor")
                    .ok_or_else(|| format!("Cursor pack {} not found", req.value))?;
                let roles_map = asset.roles.as_ref().ok_or("Cursor pack has no roles")?;
                let mut paths = Vec::new();
                for (role, role_info) in roles_map {
                    let src = lib_dir.join(&role_info.path);
                    if src.exists() {
                        let file_name = src.file_name().ok_or("Invalid cursor file name")?;
                        let rel_dest = PathBuf::from("cursors").join(&asset.id).join(file_name);
                        let dest = copy_to_active(&src, &rel_dest)?;
                        paths.push((role.clone(), dest.to_string_lossy().to_string()));
                    }
                }
                if !paths.is_empty() {
                    install_cursor_pack(&CursorPack {
                        name: asset.name.clone(),
                        paths,
                    })
                    .map_err(|e| e.to_string())?;
                }
            }
            "icon" => {
                let target_trim = folder_str
                    .as_deref()
                    .ok_or("Target folder required for icon")?;

                let (pack_id, specific_icon_id) = if let Some((p, s)) = req.value.split_once(':') {
                    (p, Some(s))
                } else {
                    (req.value.as_str(), None)
                };

                let asset = manifest
                    .assets
                    .iter()
                    .find(|a| a.id == pack_id && a.kind == "icon")
                    .ok_or_else(|| format!("Icon pack {} not found", pack_id))?;
                let icons_list = asset.icons.as_ref().ok_or("Icon pack has no icons")?;

                let selected_icon = if let Some(spec_id) = specific_icon_id {
                    icons_list
                        .iter()
                        .find(|i| i.id == spec_id)
                        .ok_or_else(|| format!("Icon {} not found in pack {}", spec_id, pack_id))?
                } else {
                    icons_list
                        .iter()
                        .find(|i| i.id.contains("folder") || i.id == "default")
                        .unwrap_or(&icons_list[0])
                };

                let src = lib_dir.join(&selected_icon.path);
                let file_name = src.file_name().ok_or("Invalid icon file name")?;
                let rel_dest = PathBuf::from("icons").join(&asset.id).join(file_name);
                let dest = copy_to_active(&src, &rel_dest)?;
                apply_folder_icon(target_trim, &dest.to_string_lossy(), 0)
                    .map_err(|e| e.to_string())?;
            }
            other => return Err(format!("Unknown asset type: {}", other)),
        }
        Ok(())
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng tài sản: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi khi áp dụng ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }

    Ok(true)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn real_catalog_declares_explicit_tiers() {
        let lib_dir = PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .parent()
            .unwrap()
            .join("public")
            .join("library");
        let manifest = load_catalog_blocking(&lib_dir).expect("catalog should load cleanly");
        let mut pro = 0;
        for col in &manifest.collections {
            let tier = col.tier.as_deref().unwrap_or_else(|| panic!("{} has no tier", col.id));
            let tagged_cloud = col.tags.iter().any(|t| t.eq_ignore_ascii_case("cloud"));
            assert_eq!(tier == "pro", tagged_cloud, "{}: tier and `cloud` tag disagree", col.id);
            if collection_required_tier(col) == "pro" {
                pro += 1;
            }
        }
        assert_eq!((pro, manifest.collections.len() - pro), (24, 12));
    }

    #[test]
    fn resolves_accent_from_real_catalog_collections() {
        let repo_root = PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .parent()
            .unwrap()
            .to_path_buf();
        let lib_dir = repo_root.join("public").join("library");
        let manifest = load_catalog_blocking(&lib_dir).expect("catalog should load cleanly");
        assert_eq!(manifest.collections.len(), 36);

        // Verify 36/36 collections resolve a valid RGB accent color!
        for col in &manifest.collections {
            let rgb = resolve_collection_accent_rgb(col, &manifest);
            assert!(
                rgb.is_some(),
                "Collection {} failed to resolve accent RGB (color={}, accent={})",
                col.id,
                col.color,
                col.accent
            );
        }

        // Verify cloud collections retain subtitle, category, category_title after serde roundtrip
        let tech_count = manifest
            .collections
            .iter()
            .filter(|c| c.category.as_deref() == Some("tech"))
            .count();
        assert_eq!(tech_count, 6);
    }

    #[test]
    fn copy_to_active_rejects_traversal_and_absolute_paths() {
        let root = std::env::temp_dir().join(format!(
            "auradesk_copy_active_test_{}",
            std::process::id()
        ));
        let _ = std::fs::remove_dir_all(&root);
        let active_base = root.join("ActiveAssets");
        let src = root.join("source.txt");
        std::fs::create_dir_all(&root).unwrap();
        std::fs::write(&src, b"hello").unwrap();

        // Valid nested relative destination succeeds
        let ok = copy_to_active_in(&active_base, &src, Path::new("wallpapers/test.jpg"))
            .expect("valid relative dest should succeed");
        assert!(ok.exists());
        assert!(std::fs::canonicalize(&ok)
            .unwrap()
            .starts_with(std::fs::canonicalize(&active_base).unwrap()));

        // ParentDir traversal rejected
        assert!(copy_to_active_in(&active_base, &src, Path::new("../escape.txt")).is_err());
        assert!(
            copy_to_active_in(&active_base, &src, Path::new("wallpapers/../../escape.txt"))
                .is_err()
        );
        assert!(!root.join("escape.txt").exists());

        // RootDir and Prefix/absolute rejected
        assert!(copy_to_active_in(&active_base, &src, Path::new(r"\escape.txt")).is_err());
        assert!(copy_to_active_in(&active_base, &src, Path::new(r"C:\Windows\escape.txt")).is_err());

        // Empty / CurDir only / ADS / Windows reserved device names / trailing dot or space rejected
        assert!(copy_to_active_in(&active_base, &src, Path::new("")).is_err());
        assert!(copy_to_active_in(&active_base, &src, Path::new(".")).is_err());
        assert!(
            copy_to_active_in(&active_base, &src, Path::new("wallpapers/img.jpg:evil.exe"))
                .is_err()
        );
        assert!(copy_to_active_in(&active_base, &src, Path::new("wallpapers/CON.jpg")).is_err());
        assert!(copy_to_active_in(&active_base, &src, Path::new("NUL")).is_err());
        assert!(copy_to_active_in(&active_base, &src, Path::new("wallpapers/test.jpg.")).is_err());
        assert!(copy_to_active_in(&active_base, &src, Path::new("wallpapers/test.jpg ")).is_err());
        // Existing directory as destination rejected
        assert!(copy_to_active_in(&active_base, &src, Path::new("wallpapers")).is_err());

        // Real Windows NTFS directory junction escape test (no admin required)
        #[cfg(windows)]
        {
            let outside = root.join("OutsideTarget");
            std::fs::create_dir_all(&outside).unwrap();
            let junction_path = active_base.join("junction_link");
            let status = std::process::Command::new("cmd")
                .args([
                    "/C",
                    "mklink",
                    "/J",
                    &junction_path.to_string_lossy(),
                    &outside.to_string_lossy(),
                ])
                .status()
                .expect("failed to invoke cmd mklink /J");
            assert!(status.success(), "mklink /J should succeed on NTFS without elevation");

            // Attempt copying into nested subdir through junction: must fail AND must NOT create outside/nested
            let res = copy_to_active_in(
                &active_base,
                &src,
                Path::new("junction_link/nested_escape/evil.txt"),
            );
            assert!(res.is_err(), "copy through junction must be rejected");
            assert!(
                !outside.join("nested_escape").exists(),
                "must NOT create subdirectories outside ActiveAssets before containment check"
            );
            assert!(
                !outside.join("evil.txt").exists(),
                "must NOT write files outside ActiveAssets"
            );

            // Clean up junction before removing root
            let _ = std::fs::remove_dir(&junction_path);
        }

        let _ = std::fs::remove_dir_all(&root);
    }
}
