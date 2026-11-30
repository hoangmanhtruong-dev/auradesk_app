use crate::{AuraWin32Error, Result};
use serde::{Deserialize, Serialize};
use windows::Win32::Storage::FileSystem::{
    GetFileAttributesW, SetFileAttributesW, FILE_ATTRIBUTE_HIDDEN, FILE_ATTRIBUTE_NORMAL,
    FILE_ATTRIBUTE_READONLY, FILE_ATTRIBUTE_SYSTEM, FILE_FLAGS_AND_ATTRIBUTES,
    INVALID_FILE_ATTRIBUTES,
};
use windows::Win32::UI::Shell::{SHChangeNotify, SHCNE_ID, SHCNF_FLAGS};
use windows::core::PCWSTR;

fn to_wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

const SHCNE_ATTRIBUTES: u32 = 0x00000008;
const SHCNF_PATHW: u32 = 0x00000005;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct FolderBackupEntry {
    pub folder_path: String,
    pub ini_existed: bool,
    pub ini_content: Option<String>,
    #[serde(default)]
    pub ini_raw_bytes: Option<Vec<u8>>,
    pub ini_attributes: u32,
    pub folder_attributes: u32,
}

/// Kiểm tra đường dẫn icon hợp lệ: chặn INI injection (`\r`, `\n`, `\0`) và đường dẫn UNC (`\\server\...`).
pub fn validate_safe_local_resource_path(path: &str) -> Result<()> {
    let trimmed = path.trim();
    if trimmed.is_empty() {
        return Err(AuraWin32Error::InvalidState("Đường dẫn tài nguyên không được rỗng".into()));
    }
    if trimmed.contains(['\r', '\n', '\0']) {
        return Err(AuraWin32Error::InvalidState(
            "Đường dẫn tài nguyên chứa ký tự điều khiển hoặc xuống dòng không hợp lệ".into(),
        ));
    }
    if trimmed.starts_with(r"\\") || trimmed.starts_with("//") {
        return Err(AuraWin32Error::InvalidState(
            "Không cho phép sử dụng đường dẫn mạng UNC làm tài nguyên hệ thống".into(),
        ));
    }
    Ok(())
}

/// Giải mã nội dung `desktop.ini` hỗ trợ UTF-16 LE BOM (chuẩn Explorer), UTF-16 BE BOM, UTF-8 BOM và UTF-8/ANSI.
pub fn decode_desktop_ini_bytes(bytes: &[u8]) -> String {
    if bytes.len() >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE {
        let u16s: Vec<u16> = bytes[2..]
            .chunks_exact(2)
            .map(|c| u16::from_le_bytes([c[0], c[1]]))
            .collect();
        return String::from_utf16_lossy(&u16s);
    }
    if bytes.len() >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF {
        let u16s: Vec<u16> = bytes[2..]
            .chunks_exact(2)
            .map(|c| u16::from_be_bytes([c[0], c[1]]))
            .collect();
        return String::from_utf16_lossy(&u16s);
    }
    if bytes.len() >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF {
        return String::from_utf8_lossy(&bytes[3..]).into_owned();
    }
    String::from_utf8_lossy(bytes).into_owned()
}

/// Mã hóa chuỗi `desktop.ini` sang UTF-16 LE có BOM (định dạng chuẩn của Windows Explorer để hỗ trợ đường dẫn Unicode).
pub fn encode_desktop_ini_utf16le(content: &str) -> Vec<u8> {
    let mut out = Vec::with_capacity(2 + content.len() * 2);
    out.extend_from_slice(&[0xFF, 0xFE]);
    for code_unit in content.encode_utf16() {
        out.extend_from_slice(&code_unit.to_le_bytes());
    }
    out
}

/// Lấy thuộc tính hiện tại của file hoặc thư mục
pub fn get_file_attributes(path: &str) -> Result<u32> {
    let wide = to_wide(path);
    let attr = unsafe { GetFileAttributesW(PCWSTR::from_raw(wide.as_ptr())) };
    if attr == INVALID_FILE_ATTRIBUTES {
        let code = windows::core::Error::from_win32().code().0;
        return Err(AuraWin32Error::Win32(
            code,
            format!("GetFileAttributesW failed for {}", path),
        ));
    }
    Ok(attr)
}

/// Thiết lập thuộc tính file/thư mục qua Win32 SetFileAttributesW.
pub fn set_file_attributes(path: &str, attrs: FILE_FLAGS_AND_ATTRIBUTES) -> Result<()> {
    let wide = to_wide(path);
    unsafe {
        SetFileAttributesW(PCWSTR::from_raw(wide.as_ptr()), attrs).map_err(|e| {
            AuraWin32Error::Win32(
                e.code().0 as i32,
                format!("SetFileAttributesW failed for {}", path),
            )
        })?;
    }
    Ok(())
}

/// Chụp snapshot hiện trạng của thư mục trước khi can thiệp đổi icon
pub fn capture_folder_state(folder_path: &str) -> Result<FolderBackupEntry> {
    let trimmed = folder_path.trim_end_matches('\\');
    let folder_attrs = get_file_attributes(trimmed)?;
    let desktop_ini = format!("{}\\desktop.ini", trimmed);

    if std::path::Path::new(&desktop_ini).exists() {
        let ini_attrs = get_file_attributes(&desktop_ini).unwrap_or(0);
        let raw_bytes = std::fs::read(&desktop_ini).ok();
        let content = raw_bytes.as_deref().map(decode_desktop_ini_bytes);
        Ok(FolderBackupEntry {
            folder_path: trimmed.to_string(),
            ini_existed: true,
            ini_content: content,
            ini_raw_bytes: raw_bytes,
            ini_attributes: ini_attrs,
            folder_attributes: folder_attrs,
        })
    } else {
        Ok(FolderBackupEntry {
            folder_path: trimmed.to_string(),
            ini_existed: false,
            ini_content: None,
            ini_raw_bytes: None,
            ini_attributes: 0,
            folder_attributes: folder_attrs,
        })
    }
}

/// Trộn thông tin IconResource vào [.ShellClassInfo] (chuẩn Windows Explorer), giữ nguyên các section khác trong desktop.ini
pub fn merge_shell_class_info(existing_ini: Option<&str>, icon_path: &str, icon_index: u32) -> String {
    let icon_resource_line = format!("IconResource={},{}", icon_path, icon_index);
    let Some(content) = existing_ini else {
        return format!("[.ShellClassInfo]\r\n{}\r\n", icon_resource_line);
    };

    let mut result = Vec::new();
    let mut in_shell_class_info = false;
    let mut shell_class_info_found = false;
    let mut icon_resource_set = false;

    for line in content.lines() {
        let trimmed = line.trim();
        if trimmed.starts_with('[') && trimmed.ends_with(']') {
            if in_shell_class_info {
                if !icon_resource_set {
                    result.push(icon_resource_line.clone());
                    icon_resource_set = true;
                }
                in_shell_class_info = false;
            }
            if trimmed.eq_ignore_ascii_case("[.ShellClassInfo]")
                || trimmed.eq_ignore_ascii_case("[ShellClassInfo]")
            {
                in_shell_class_info = true;
                shell_class_info_found = true;
                // Chuẩn hóa header về [.ShellClassInfo] đúng chuẩn Windows Explorer
                result.push("[.ShellClassInfo]".to_string());
                continue;
            }
        }

        if in_shell_class_info {
            let lower = trimmed.to_ascii_lowercase();
            if lower.starts_with("iconresource=")
                || lower.starts_with("iconfile=")
                || lower.starts_with("iconindex=")
            {
                if !icon_resource_set {
                    result.push(icon_resource_line.clone());
                    icon_resource_set = true;
                }
                continue;
            }
        }

        result.push(line.to_string());
    }

    if in_shell_class_info && !icon_resource_set {
        result.push(icon_resource_line.clone());
    }

    if !shell_class_info_found {
        if !result.is_empty() && !result.last().unwrap().is_empty() {
            result.push("".to_string());
        }
        result.push("[.ShellClassInfo]".to_string());
        result.push(icon_resource_line);
    }

    result.join("\r\n") + "\r\n"
}

/// Tạo/cập nhật file `desktop.ini` cho thư mục an toàn, giữ lại các section khác và thuộc tính thư mục sẵn có
pub fn apply_folder_icon(folder_path: &str, icon_path: &str, icon_index: u32) -> Result<()> {
    validate_safe_local_resource_path(icon_path)?;
    let trimmed = folder_path.trim_end_matches(['\\', '/']);
    let desktop_ini = format!("{}\\desktop.ini", trimmed);

    let existing_content = if std::path::Path::new(&desktop_ini).exists() {
        // Gỡ bỏ tạm thuộc tính READONLY / SYSTEM nếu có để có thể ghi đè
        let _ = set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_NORMAL);
        std::fs::read(&desktop_ini)
            .ok()
            .map(|b| decode_desktop_ini_bytes(&b))
    } else {
        None
    };

    let merged_content = merge_shell_class_info(existing_content.as_deref(), icon_path.trim(), icon_index);

    // Ghi file desktop.ini theo định dạng UTF-16 LE BOM chuẩn Explorer
    let encoded = encode_desktop_ini_utf16le(&merged_content);
    std::fs::write(&desktop_ini, encoded).map_err(AuraWin32Error::Io)?;

    // Thiết lập thuộc tính HIDDEN | SYSTEM cho file desktop.ini
    set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_SYSTEM)?;

    // Bổ sung thuộc tính READONLY cho thư mục cha mà vẫn giữ nguyên các cờ sẵn có (HIDDEN/SYSTEM/...)
    let current_folder_attrs = get_file_attributes(trimmed).unwrap_or(0);
    set_file_attributes(
        trimmed,
        FILE_FLAGS_AND_ATTRIBUTES(current_folder_attrs | FILE_ATTRIBUTE_READONLY.0),
    )?;

    // Làm mới khung nhìn Explorer qua SHChangeNotify (Unicode)
    notify_shell(trimmed);

    Ok(())
}

/// Khôi phục trạng thái ban đầu của thư mục từ snapshot
pub fn restore_folder_icon(backup: &FolderBackupEntry) -> Result<()> {
    let trimmed = backup.folder_path.trim_end_matches(['\\', '/']);
    let desktop_ini = format!("{}\\desktop.ini", trimmed);

    if backup.ini_existed {
        if let Some(raw_bytes) = &backup.ini_raw_bytes {
            if std::path::Path::new(&desktop_ini).exists() {
                let _ = set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_NORMAL);
            }
            std::fs::write(&desktop_ini, raw_bytes).map_err(AuraWin32Error::Io)?;
            let attrs = FILE_FLAGS_AND_ATTRIBUTES(backup.ini_attributes);
            let _ = set_file_attributes(&desktop_ini, attrs);
        } else if let Some(content) = &backup.ini_content {
            if std::path::Path::new(&desktop_ini).exists() {
                let _ = set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_NORMAL);
            }
            std::fs::write(&desktop_ini, encode_desktop_ini_utf16le(content))
                .map_err(AuraWin32Error::Io)?;
            let attrs = FILE_FLAGS_AND_ATTRIBUTES(backup.ini_attributes);
            let _ = set_file_attributes(&desktop_ini, attrs);
        }
    } else if std::path::Path::new(&desktop_ini).exists() {
        let _ = set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_NORMAL);
        let _ = std::fs::remove_file(&desktop_ini);
    }

    // Khôi phục thuộc tính ban đầu của thư mục
    let _ = set_file_attributes(trimmed, FILE_FLAGS_AND_ATTRIBUTES(backup.folder_attributes));

    notify_shell(trimmed);
    Ok(())
}

/// Xoá tùy chỉnh icon thư mục (xóa desktop.ini, gỡ bỏ cờ READONLY nhưng giữ các cờ khác).
pub fn remove_folder_icon(folder_path: &str) -> Result<()> {
    let trimmed = folder_path.trim_end_matches(['\\', '/']);
    let desktop_ini = format!("{}\\desktop.ini", trimmed);

    if std::path::Path::new(&desktop_ini).exists() {
        let _ = set_file_attributes(&desktop_ini, FILE_ATTRIBUTE_NORMAL);
        std::fs::remove_file(&desktop_ini).map_err(AuraWin32Error::Io)?;
    }

    let current_attrs = get_file_attributes(trimmed).unwrap_or(0);
    let next_attrs = current_attrs & !FILE_ATTRIBUTE_READONLY.0;
    let final_attrs = if next_attrs == 0 {
        FILE_ATTRIBUTE_NORMAL
    } else {
        FILE_FLAGS_AND_ATTRIBUTES(next_attrs)
    };
    set_file_attributes(trimmed, final_attrs)?;
    notify_shell(trimmed);

    Ok(())
}

fn notify_shell(folder_path: &str) {
    let wide_folder = to_wide(folder_path);
    unsafe {
        SHChangeNotify(
            SHCNE_ID(SHCNE_ATTRIBUTES),
            SHCNF_FLAGS(SHCNF_PATHW),
            Some(wide_folder.as_ptr() as *const std::ffi::c_void),
            None,
        );
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_merge_shell_class_info_new_file() {
        let res = merge_shell_class_info(None, "C:\\test\\icon.ico", 0);
        assert!(res.contains("[.ShellClassInfo]"));
        assert!(res.contains("IconResource=C:\\test\\icon.ico,0"));
    }

    #[test]
    fn test_merge_shell_class_info_preserves_other_sections() {
        let existing = "[LocalizedFileNames]\r\nDocument.txt=MyDoc\r\n\r\n[.ShellClassInfo]\r\nLocalizedResourceName=@shell32.dll,-21770\r\nIconResource=old.ico,1\r\n";
        let res = merge_shell_class_info(Some(existing), "new.ico", 2);
        assert!(res.contains("[LocalizedFileNames]"));
        assert!(res.contains("Document.txt=MyDoc"));
        assert!(res.contains("[.ShellClassInfo]"));
        assert!(res.contains("LocalizedResourceName=@shell32.dll,-21770"));
        assert!(res.contains("IconResource=new.ico,2"));
        assert!(!res.contains("old.ico"));
    }

    #[test]
    fn test_utf16le_desktop_ini_roundtrip() {
        let original = "[.ShellClassInfo]\r\nLocalizedResourceName=Thư mục Tiếng Việt\r\n[ShellClassInfo]\r\nIconResource=C:\\Icons\\test.ico,0\r\n";
        let bytes = encode_desktop_ini_utf16le(original);
        assert_eq!(&bytes[..2], &[0xFF, 0xFE]);
        let decoded = decode_desktop_ini_bytes(&bytes);
        assert_eq!(decoded, original);
    }

    #[test]
    fn test_validate_safe_local_resource_path_blocks_unc_and_newlines() {
        assert!(validate_safe_local_resource_path(r"\\evil.host\share\icon.ico").is_err());
        assert!(validate_safe_local_resource_path("//evil.host/share/icon.ico").is_err());
        assert!(validate_safe_local_resource_path("C:\\icon.ico\r\n[Bad]").is_err());
        assert!(validate_safe_local_resource_path("C:\\icon.ico\nBad=1").is_err());
        assert!(validate_safe_local_resource_path(r"C:\Users\Test\.auradesk\icon.ico").is_ok());
    }
}
