use aura_win32::parse_hex_rgb;
use aura_win32::theme::{set_accent_color, set_app_theme, AppTheme};
use aura_win32::wallpaper::set_wallpaper;
use serde::{Deserialize, Serialize};
use std::fs::{create_dir_all, File};
use std::io::{Read, Write};
use std::path::{Path, PathBuf};
use tauri::WebviewWindow;
use zip::write::{SimpleFileOptions, ZipWriter};
use zip::ZipArchive;

use crate::commands::catalog::shared_shell_assets_root;
use crate::commands::lockscreen::apply_lockscreen_winrt;
use crate::commands::mutation;
use crate::commands::sounds::apply_sound_scheme;
use crate::state::AppStateHandle;

const MAX_MANIFEST_BYTES: u64 = 512 * 1024; // 512 KB
const MAX_WALLPAPER_BYTES: u64 = 50 * 1024 * 1024; // 50 MB
const ALLOWED_WALLPAPER_EXTS: &[&str] = &["jpg", "jpeg", "png", "bmp", "webp"];

fn is_windows_reserved_id(id: &str) -> bool {
    matches!(
        id.to_ascii_uppercase().as_str(),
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

/// Chỉ cho phép ID gói ASCII an toàn để không thể thoát khỏi thư mục ImportedPacks
/// hoặc trùng tên thiết bị dành riêng của Windows.
fn validate_pack_id(id: &str) -> Result<(), String> {
    if id.is_empty()
        || id.len() > 64
        || !id
            .chars()
            .all(|c| c.is_ascii_alphanumeric() || c == '-' || c == '_')
        || is_windows_reserved_id(id)
    {
        return Err(
            "Mã gói không hợp lệ: chỉ cho phép chữ, số, '-' và '_' (tối đa 64 ký tự, không trùng tên thiết bị Windows)"
                .to_string(),
        );
    }
    Ok(())
}

/// Xác thực chữ ký magic bytes ảnh (chống giả mạo đuôi ảnh bằng tệp thực thi `.exe`/`.bat`/script).
pub(crate) fn detect_image_magic(bytes: &[u8]) -> Option<&'static str> {
    if bytes.len() >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF {
        return Some("jpg");
    }
    if bytes.len() >= 8 && &bytes[0..8] == b"\x89PNG\r\n\x1a\n" {
        return Some("png");
    }
    if bytes.len() >= 12 && &bytes[0..4] == b"RIFF" && &bytes[8..12] == b"WEBP" {
        return Some("webp");
    }
    if bytes.len() >= 2 && &bytes[0..2] == b"BM" {
        return Some("bmp");
    }
    None
}

/// Kiểm tra tên entry ảnh trong file ZIP .aurapack: chỉ chấp nhận `wallpaper.<ext>` thuộc allowlist,
/// tuyệt đối không chứa `:`, `/`, `\`, `..` hay đuôi thực thi.
fn validate_zip_wallpaper_entry_name(name: &str) -> Option<&'static str> {
    if name.contains(['/', '\\', ':', '\0']) || name.contains("..") {
        return None;
    }
    let lower = name.to_ascii_lowercase();
    let ext = lower.strip_prefix("wallpaper.")?;
    ALLOWED_WALLPAPER_EXTS
        .iter()
        .copied()
        .find(|&allowed| allowed == ext)
}

/// Đọc giới hạn tối đa `limit` byte từ stream (chống Zip Decompression Bomb ngay cả khi header ZIP bị giả mạo).
fn read_bounded<R: Read>(reader: &mut R, limit: u64, label: &str) -> Result<Vec<u8>, String> {
    let mut buf = Vec::new();
    let mut limited = reader.take(limit.saturating_add(1));
    limited
        .read_to_end(&mut buf)
        .map_err(|e| format!("Không đọc được {}: {}", label, e))?;
    if (buf.len() as u64) > limit {
        return Err(format!(
            "{} vượt quá giới hạn dung lượng an toàn ({} bytes)",
            label, limit
        ));
    }
    Ok(buf)
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AuraPackManifest {
    pub schema_version: String,
    pub id: String,
    pub name: String,
    pub author: String,
    pub description: String,
    pub created_at: i64,
    pub theme_mode: String,
    pub accent_hex: String,
    pub sound_scheme_id: Option<String>,
    pub cursor_pack_id: Option<String>,
    pub folder_icon_id: Option<String>,
    pub has_wallpaper_asset: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AuraPackImportResult {
    pub manifest: AuraPackManifest,
    pub extracted_wallpaper_path: Option<String>,
    pub pack_file_path: String,
}

fn get_imported_pack_dir(pack_id: &str) -> Result<PathBuf, String> {
    let dir = shared_shell_assets_root()?
        .join("ImportedPacks")
        .join(pack_id);
    create_dir_all(&dir).map_err(|e| format!("Không tạo được thư mục giải nén gói: {}", e))?;
    Ok(dir)
}

#[tauri::command]
pub async fn aurapack_export(
    window: WebviewWindow,
    manifest: AuraPackManifest,
    wallpaper_file_path: Option<String>,
) -> Result<String, String> {
    mutation::require_main_window(&window)?;
    validate_pack_id(&manifest.id)?;
    let file_stem = manifest.id.clone();

    let save_handle = rfd::AsyncFileDialog::new()
        .set_title(crate::commands::settings::l("Xuất gói chia sẻ AuraDesk (.aurapack)", "Export AuraDesk share package (.aurapack)"))
        .set_file_name(&format!("{}.aurapack", file_stem))
        .add_filter(crate::commands::settings::l("Gói AuraDesk (.aurapack)", "AuraDesk package (.aurapack)"), &["aurapack", "zip"])
        .save_file()
        .await
        .ok_or_else(|| "Người dùng đã hủy xuất file".to_string())?;

    let out_path = save_handle.path().to_path_buf();

    tokio::task::spawn_blocking(move || {
        // Xác thực tệp hình nền trước khi đóng gói (chặn xuất tệp tùy ý không phải ảnh hoặc UNC)
        let validated_wp: Option<(&'static str, Vec<u8>)> = if let Some(wp_path) = wallpaper_file_path
        {
            let trimmed = wp_path.trim();
            if trimmed.is_empty() {
                None
            } else {
                if trimmed.starts_with(r"\\") || trimmed.starts_with("//") {
                    return Err("Không cho phép đóng gói tệp từ đường dẫn mạng UNC".to_string());
                }
                let p = Path::new(trimmed);
                if !p.exists() || !p.is_file() {
                    return Err("Tệp hình nền không tồn tại".to_string());
                }
                let ext = p
                    .extension()
                    .and_then(|e| e.to_str())
                    .map(|s| s.to_ascii_lowercase())
                    .unwrap_or_default();
                if !ALLOWED_WALLPAPER_EXTS.contains(&ext.as_str()) {
                    return Err(
                        "Chỉ cho phép đóng gói tệp ảnh JPG, PNG, WebP hoặc BMP làm hình nền"
                            .to_string(),
                    );
                }
                let mut f = File::open(p).map_err(|e| format!("Không mở được ảnh nền: {}", e))?;
                let data = read_bounded(&mut f, MAX_WALLPAPER_BYTES, "hình nền")?;
                let magic_ext = detect_image_magic(&data).ok_or_else(|| {
                    "Tệp hình nền không có chữ ký định dạng ảnh hợp lệ".to_string()
                })?;
                Some((magic_ext, data))
            }
        } else {
            None
        };

        let file = File::create(&out_path)
            .map_err(|e| format!("Không thể tạo tệp .aurapack: {:?}", e))?;

        let mut zip = ZipWriter::new(file);
        let options = SimpleFileOptions::default()
            .compression_method(zip::CompressionMethod::Deflated)
            .unix_permissions(0o644);

        // 1. Ghi aurapack.json
        let json_bytes = serde_json::to_vec_pretty(&manifest)
            .map_err(|e| format!("Lỗi serialize manifest: {:?}", e))?;
        zip.start_file("aurapack.json", options)
            .map_err(|e| format!("Lỗi tạo file trong zip: {:?}", e))?;
        zip.write_all(&json_bytes)
            .map_err(|e| format!("Lỗi ghi dữ liệu manifest vào zip: {:?}", e))?;

        // 2. Ghi wallpaper đã xác thực magic bytes
        if let Some((magic_ext, wp_data)) = validated_wp {
            let entry_name = format!("wallpaper.{}", magic_ext);
            zip.start_file(&entry_name, options)
                .map_err(|e| format!("Lỗi tạo file wallpaper trong zip: {:?}", e))?;
            zip.write_all(&wp_data)
                .map_err(|e| format!("Lỗi ghi wallpaper vào zip: {:?}", e))?;
        }

        zip.finish()
            .map_err(|e| format!("Lỗi hoàn tất đóng gói .aurapack: {:?}", e))?;

        Ok(out_path.to_string_lossy().to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng xuất AuraPack: {}", e))?
}

fn import_aurapack_from_path(pack_path: &Path) -> Result<AuraPackImportResult, String> {
    let file =
        File::open(pack_path).map_err(|e| format!("Không thể mở file .aurapack: {:?}", e))?;

    let mut archive = ZipArchive::new(file)
        .map_err(|e| format!("Tệp .aurapack không hợp lệ hoặc bị lỗi nén: {:?}", e))?;

    // 1. Đọc aurapack.json với giới hạn cứng 512 KB (chống Zip Bomb)
    let manifest_bytes = {
        let mut manifest_file = archive
            .by_name("aurapack.json")
            .map_err(|_| "Không tìm thấy aurapack.json trong gói nén".to_string())?;
        read_bounded(&mut manifest_file, MAX_MANIFEST_BYTES, "aurapack.json")?
    };

    let manifest: AuraPackManifest = serde_json::from_slice(&manifest_bytes)
        .map_err(|e| format!("Định dạng aurapack.json không đúng chuẩn: {:?}", e))?;
    validate_pack_id(&manifest.id)?;

    // 2. Trích xuất wallpaper với allowlist đuôi ảnh + đọc giới hạn 50 MB + kiểm tra magic bytes
    let out_dir = get_imported_pack_dir(&manifest.id)?;
    let mut extracted_wallpaper: Option<String> = None;

    for i in 0..archive.len() {
        let mut entry = match archive.by_index(i) {
            Ok(e) => e,
            Err(_) => continue,
        };
        let Ok(raw_name) = entry.name() else {
            continue;
        };
        let entry_name = raw_name.to_string();
        if validate_zip_wallpaper_entry_name(&entry_name).is_none() {
            continue;
        }

        let data = read_bounded(&mut entry, MAX_WALLPAPER_BYTES, &entry_name)?;
        let detected_ext = detect_image_magic(&data).ok_or_else(|| {
            format!(
                "Tệp '{}' trong gói AuraPack không phải hình ảnh hợp lệ (bị chặn vì bảo mật)",
                entry_name
            )
        })?;

        let safe_filename = format!("wallpaper.{}", detected_ext);
        let out_wp_path = out_dir.join(&safe_filename);
        let mut out_file = File::create(&out_wp_path)
            .map_err(|e| format!("Không thể tạo tệp ảnh trích xuất: {}", e))?;
        out_file
            .write_all(&data)
            .map_err(|e| format!("Không thể ghi tệp ảnh trích xuất: {}", e))?;
        extracted_wallpaper = Some(out_wp_path.to_string_lossy().to_string());
        break;
    }

    Ok(AuraPackImportResult {
        manifest,
        extracted_wallpaper_path: extracted_wallpaper,
        pack_file_path: pack_path.to_string_lossy().to_string(),
    })
}

#[tauri::command]
pub async fn aurapack_import(window: WebviewWindow) -> Result<AuraPackImportResult, String> {
    mutation::require_main_window(&window)?;
    let pick_handle = rfd::AsyncFileDialog::new()
        .set_title(crate::commands::settings::l("Chọn gói bộ phối AuraDesk (.aurapack)", "Choose an AuraDesk package (.aurapack)"))
        .add_filter(crate::commands::settings::l("Gói AuraDesk (.aurapack)", "AuraDesk package (.aurapack)"), &["aurapack", "zip"])
        .pick_file()
        .await
        .ok_or_else(|| "Người dùng đã hủy chọn file".to_string())?;

    let pack_path = pick_handle.path().to_path_buf();
    tokio::task::spawn_blocking(move || import_aurapack_from_path(&pack_path))
        .await
        .map_err(|e| format!("Lỗi luồng nhập AuraPack: {}", e))?
}

#[tauri::command]
pub async fn aurapack_apply(
    window: WebviewWindow,
    manifest: AuraPackManifest,
    extracted_wallpaper_path: Option<String>,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    validate_pack_id(&manifest.id)?;
    let _guard = mutation::begin_apply(&state).await?;

    let result: Result<(), String> = async {
        let theme_mode_str = manifest.theme_mode.clone();
        let accent_hex = manifest.accent_hex.clone();
        let wp_path_opt = extracted_wallpaper_path.clone();

        // 1-3. Chạy các tác vụ Win32 blocking trên spawn_blocking
        let verified_wp: Option<String> = tokio::task::spawn_blocking(move || -> Result<Option<String>, String> {
            let theme_mode = if theme_mode_str.eq_ignore_ascii_case("light") {
                AppTheme::Light
            } else {
                AppTheme::Dark
            };
            set_app_theme(theme_mode)
                .map_err(|e| format!("Không đổi được chế độ theme: {}", e))?;

            if accent_hex.trim().is_empty() {
                return Err("Gói không có mã màu nhấn hợp lệ".to_string());
            }
            let (r, g, b) = parse_hex_rgb(&accent_hex)
                .ok_or_else(|| format!("Mã màu Hex không hợp lệ: {}", accent_hex))?;
            let abgr = aura_win32::theme::rgb_to_abgr(r, g, b, 0xFF);
            set_accent_color(abgr, 1)
                .map_err(|e| format!("Không áp dụng được màu nhấn: {}", e))?;

            if let Some(wp_path) = wp_path_opt {
                if wp_path.starts_with(r"\\") || wp_path.starts_with("//") {
                    return Err("Không cho phép đường dẫn mạng UNC".to_string());
                }
                let p = Path::new(&wp_path);
                if !p.exists() || !p.is_file() {
                    return Err(format!("Tệp hình nền không tồn tại: {}", wp_path));
                }
                set_wallpaper(&wp_path)
                    .map_err(|e| format!("Không đặt được hình nền: {}", e))?;
                return Ok(Some(wp_path));
            }
            Ok(None)
        })
        .await
        .map_err(|e| format!("Lỗi luồng áp dụng AuraPack: {}", e))??;

        if let Some(wp_path) = verified_wp {
            apply_lockscreen_winrt(&wp_path).await?;
        }

        // 4. Sound Scheme
        if let Some(sound_id) = manifest.sound_scheme_id.clone() {
            let sound_result = tokio::task::spawn_blocking(move || apply_sound_scheme(&sound_id))
                .await
                .map_err(|e| format!("Lỗi luồng áp dụng âm thanh: {:?}", e))?;
            sound_result?;
        }

        Ok(())
    }
    .await;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi khi áp dụng gói AuraPack ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }

    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_manifest_serialization() {
        let manifest = AuraPackManifest {
            schema_version: "1.0".into(),
            id: "test-pack".into(),
            name: "Test Studio Pack".into(),
            author: "Tester".into(),
            description: "A cool test pack".into(),
            created_at: 123456789,
            theme_mode: "Dark".into(),
            accent_hex: "#8B5CF6".into(),
            sound_scheme_id: Some("retro_8bit".into()),
            cursor_pack_id: None,
            folder_icon_id: None,
            has_wallpaper_asset: true,
        };

        let json = serde_json::to_string(&manifest).unwrap();
        let decoded: AuraPackManifest = serde_json::from_str(&json).unwrap();
        assert_eq!(decoded.name, "Test Studio Pack");
        assert_eq!(decoded.accent_hex, "#8B5CF6");
    }

    #[test]
    fn blocks_executable_and_ads_wallpaper_entries() {
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.jpg"), Some("jpg"));
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.PNG"), Some("png"));
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.exe"), None);
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.bat"), None);
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.lnk"), None);
        assert_eq!(validate_zip_wallpaper_entry_name("wallpaper.jpg:evil.exe"), None);
        assert_eq!(validate_zip_wallpaper_entry_name("../wallpaper.jpg"), None);
    }

    #[test]
    fn rejects_fake_png_with_exe_magic_bytes() {
        let fake_exe = b"MZ\x90\x00\x03\x00\x00\x00";
        assert_eq!(detect_image_magic(fake_exe), None);
        let valid_png = b"\x89PNG\r\n\x1a\n\x00\x00";
        assert_eq!(detect_image_magic(valid_png), Some("png"));
    }

    #[test]
    fn read_bounded_stops_oversized_payload() {
        let data = vec![b'A'; 1024];
        let mut cursor = std::io::Cursor::new(data);
        assert!(read_bounded(&mut cursor, 512, "test").is_err());

        let mut cursor2 = std::io::Cursor::new(vec![b'A'; 512]);
        assert_eq!(read_bounded(&mut cursor2, 512, "test").unwrap().len(), 512);
    }

    #[test]
    fn validate_pack_id_enforces_charset_length_and_windows_reserved_names() {
        assert!(validate_pack_id("chu-de-mua-thu").is_ok());
        assert!(validate_pack_id("aura-pack-1763664000000").is_ok());
        assert!(validate_pack_id(&"a".repeat(64)).is_ok());

        assert!(validate_pack_id("").is_err());
        assert!(validate_pack_id(&"a".repeat(65)).is_err());
        assert!(validate_pack_id("bad.id").is_err());
        assert!(validate_pack_id("../escape").is_err());
        assert!(validate_pack_id("CON").is_err());
        assert!(validate_pack_id("nul").is_err());
        assert!(validate_pack_id("com1").is_err());
        assert!(validate_pack_id("LPT9").is_err());
    }
}
