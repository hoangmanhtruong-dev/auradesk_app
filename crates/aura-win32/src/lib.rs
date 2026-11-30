pub mod backup;
pub mod catalog;
pub mod coordinator;
pub mod cursor;
pub mod error;
pub mod icon;
pub mod registry;
pub mod theme;
pub mod wallpaper;

pub use error::{AuraWin32Error, Result};

/// Phân tích chuỗi màu Hex (`#RRGGBB` hoặc `RRGGBB`) an toàn với UTF-8 (chặn slice theo byte trên ký tự đa byte).
pub fn parse_hex_rgb(hex: &str) -> Option<(u8, u8, u8)> {
    let clean = hex.trim().trim_start_matches('#');
    if !clean.is_ascii() || clean.len() != 6 {
        return None;
    }
    let r = u8::from_str_radix(&clean[0..2], 16).ok()?;
    let g = u8::from_str_radix(&clean[2..4], 16).ok()?;
    let b = u8::from_str_radix(&clean[4..6], 16).ok()?;
    Some((r, g, b))
}

/// Kiểm tra chuỗi đường dẫn thô trước khi truy cập đĩa: chặn UNC (`\\...`, `//...`),
/// ký tự điều khiển (`\r`, `\n`, `\0`) và NTFS Alternate Data Stream (`:` sau ký tự ổ đĩa).
pub fn reject_unc_and_ads(raw: &str) -> Result<()> {
    let trimmed = raw.trim();
    if trimmed.is_empty() {
        return Err(AuraWin32Error::InvalidState("Đường dẫn không được rỗng".into()));
    }
    if trimmed.contains(['\r', '\n', '\0']) {
        return Err(AuraWin32Error::InvalidState(
            "Đường dẫn chứa ký tự điều khiển không hợp lệ".into(),
        ));
    }
    if trimmed.starts_with(r"\\") || trimmed.starts_with("//") {
        return Err(AuraWin32Error::InvalidState(
            "Không cho phép sử dụng đường dẫn mạng UNC".into(),
        ));
    }
    // Chỉ cho phép duy nhất 1 dấu ':' tại vị trí ký tự ổ đĩa (ví dụ "C:\..."), chặn NTFS ADS ("file.exe:safe.txt")
    let after_drive = if trimmed.len() >= 2
        && trimmed.as_bytes()[0].is_ascii_alphabetic()
        && trimmed.as_bytes()[1] == b':'
    {
        &trimmed[2..]
    } else {
        trimmed
    };
    if after_drive.contains(':') {
        return Err(AuraWin32Error::InvalidState(
            "Không cho phép đường dẫn NTFS Alternate Data Stream (chứa ':')".into(),
        ));
    }
    Ok(())
}

/// Bóc tiền tố `\\?\` từ kết quả `canonicalize()` trên Windows một cách an toàn:
/// - Từ chối `\\?\UNC\...` (symlink/junction trỏ sang chia sẻ mạng UNC)
/// - Từ chối mọi đường dẫn sau khi bóc vẫn bắt đầu bằng `\\` hoặc chứa NTFS ADS.
pub fn normalize_canonical_local_path(canonical: &std::path::Path) -> Result<std::path::PathBuf> {
    let raw = canonical.to_string_lossy();
    let lower = raw.to_ascii_lowercase();
    if lower.starts_with(r"\\?\unc\") || lower.starts_with(r"\\.\unc\") {
        return Err(AuraWin32Error::InvalidState(
            "Đường dẫn chuẩn hóa trỏ tới chia sẻ mạng UNC (bị chặn)".into(),
        ));
    }
    let clean = raw
        .strip_prefix(r"\\?\")
        .unwrap_or(&raw)
        .to_string();
    reject_unc_and_ads(&clean)?;
    Ok(std::path::PathBuf::from(clean))
}

#[cfg(test)]
mod tests {
    use super::{normalize_canonical_local_path, parse_hex_rgb, reject_unc_and_ads};
    use std::path::Path;

    #[test]
    fn parse_hex_handles_valid_and_multibyte_utf8_safely() {
        assert_eq!(parse_hex_rgb("#3B82F6"), Some((59, 130, 246)));
        assert_eq!(parse_hex_rgb("4e5d78"), Some((78, 93, 120)));
        assert_eq!(parse_hex_rgb("GGGGGG"), None);
        // 6 bytes of UTF-8 Vietnamese characters must not panic!
        assert_eq!(parse_hex_rgb("đđđ"), None);
        assert_eq!(parse_hex_rgb("áéí"), None);
        assert_eq!(parse_hex_rgb(""), None);
    }

    #[test]
    fn rejects_verbatim_unc_and_ntfs_ads() {
        assert!(normalize_canonical_local_path(Path::new(r"\\?\UNC\attacker\share\doc.txt")).is_err());
        assert!(normalize_canonical_local_path(Path::new(r"\\?\unc\10.0.0.1\c$\file.txt")).is_err());
        assert!(reject_unc_and_ads(r"C:\Temp\evil.exe:safe.txt").is_err());
        assert!(reject_unc_and_ads(r"\\attacker\share\doc.txt").is_err());

        let ok = normalize_canonical_local_path(Path::new(r"\\?\C:\Users\Test\pic.jpg")).unwrap();
        assert_eq!(ok, Path::new(r"C:\Users\Test\pic.jpg"));
    }
}
