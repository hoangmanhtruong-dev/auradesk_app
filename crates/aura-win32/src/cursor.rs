use crate::icon::validate_safe_local_resource_path;
use crate::registry::*;
use crate::{AuraWin32Error, Result};
use windows::Win32::UI::WindowsAndMessaging::*;

/// 15 khóa con trỏ chuẩn trong `HKCU\Control Panel\Cursors` (khớp 1-1 với `REQUIRED_CURSOR_ROLES`).
pub const CURSOR_KEYS: [&str; 15] = [
    "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No",
    "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand",
];

/// Thông tin một bộ con trỏ (Cursor Pack).
pub struct CursorPack {
    pub name: String,
    pub paths: Vec<(String, String)>, // (registry_value_name, file_path)
}

/// Kiểm tra tên khóa và đường dẫn con trỏ trước khi ghi Registry (chặn UNC/INI injection).
pub fn validate_cursor_pack(pack: &CursorPack) -> Result<()> {
    if pack.paths.is_empty() {
        return Err(AuraWin32Error::InvalidState("Danh sách con trỏ rỗng".into()));
    }
    for (value_name, path) in &pack.paths {
        if !CURSOR_KEYS.contains(&value_name.as_str()) {
            return Err(AuraWin32Error::InvalidState(format!(
                "Khóa con trỏ không hợp lệ: {}",
                value_name
            )));
        }
        // Cho phép chuỗi rỗng (khôi phục con trỏ mặc định Windows), còn lại phải là đường dẫn cục bộ an toàn
        if !path.trim().is_empty() {
            validate_safe_local_resource_path(path)?;
        }
    }
    Ok(())
}

/// Cài đặt bộ con trỏ: xác thực đầu vào, ghi 15 giá trị registry và gọi SPI_SETCURSORS để áp dụng ngay.
pub fn install_cursor_pack(pack: &CursorPack) -> Result<()> {
    validate_cursor_pack(pack)?;
    let key = open_hkcu_key(r"Control Panel\Cursors", true)?;
    for (value_name, path) in &pack.paths {
        set_registry_string(&key, value_name, path.trim())?;
    }
    apply_cursor_change()?;
    Ok(())
}

/// Áp dụng thay đổi con trỏ ngay lập tức mà không cần đăng xuất.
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
    use crate::catalog::REQUIRED_CURSOR_ROLES;

    #[test]
    fn cursor_keys_match_required_roles() {
        assert_eq!(CURSOR_KEYS.len(), REQUIRED_CURSOR_ROLES.len());
        for role in REQUIRED_CURSOR_ROLES {
            assert!(CURSOR_KEYS.contains(role), "CURSOR_KEYS missing role {}", role);
        }
    }

    #[test]
    fn rejects_unc_and_unknown_roles() {
        let unc_pack = CursorPack {
            name: "bad".into(),
            paths: vec![("Arrow".into(), r"\\attacker\share\evil.cur".into())],
        };
        assert!(validate_cursor_pack(&unc_pack).is_err());

        let unknown_role = CursorPack {
            name: "bad".into(),
            paths: vec![("ArbitraryKey".into(), r"C:\valid.cur".into())],
        };
        assert!(validate_cursor_pack(&unknown_role).is_err());

        let newline_pack = CursorPack {
            name: "bad".into(),
            paths: vec![("IBeam".into(), "C:\\valid.cur\r\nInjected=1".into())],
        };
        assert!(validate_cursor_pack(&newline_pack).is_err());
    }
}
