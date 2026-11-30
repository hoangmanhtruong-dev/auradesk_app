use crate::registry::{get_registry_string, open_hkcu_key};
use crate::{AuraWin32Error, Result};
use std::path::PathBuf;
use windows::Win32::UI::WindowsAndMessaging::*;

fn to_wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

fn normalize(path: &str) -> String {
    path.trim().trim_matches('"').to_string()
}

/// Thiết lập hình nền desktop bằng SystemParametersInfoW (SPI_SETDESKWALLPAPER).
pub fn set_wallpaper(path: &str) -> Result<()> {
    let path = normalize(path);
    if path.is_empty() {
        return Err(AuraWin32Error::InvalidState(
            "Đường dẫn hình nền rỗng".into(),
        ));
    }
    let wide = to_wide(&path);
    unsafe {
        SystemParametersInfoW(
            SPI_SETDESKWALLPAPER,
            0,
            Some(wide.as_ptr() as *mut std::ffi::c_void),
            SPIF_UPDATEINIFILE | SPIF_SENDCHANGE,
        )
        .map_err(|e| {
            AuraWin32Error::Win32(
                e.code().0 as i32,
                "SystemParametersInfoW SPI_SETDESKWALLPAPER".into(),
            )
        })?;
    }
    Ok(())
}

/// Đọc đường dẫn hình nền desktop hiện tại.
///
/// `SPI_GETDESKWALLPAPER` là nguồn chính. Một số cấu hình (slideshow, ảnh do
/// app khác đặt, Windows Spotlight) trả về chuỗi rỗng, nên có thêm fallback
/// sang registry `Control Panel\Desktop\WallPaper` và file TranscodedWallpaper.
pub fn get_wallpaper() -> Result<String> {
    // 32K ký tự đủ cho hầu hết đường dẫn dài, kể cả thư mục OneDrive lồng nhau.
    let mut buffer = vec![0u16; 32768];
    let spi = unsafe {
        SystemParametersInfoW(
            SPI_GETDESKWALLPAPER,
            buffer.len() as u32,
            Some(buffer.as_mut_ptr() as *mut std::ffi::c_void),
            SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0),
        )
    };

    if spi.is_ok() {
        let len = buffer
            .iter()
            .position(|&c| c == 0)
            .unwrap_or(buffer.len());
        let path = normalize(&String::from_utf16_lossy(&buffer[..len]));
        if !path.is_empty() {
            return Ok(path);
        }
    }

    if let Ok(key) = open_hkcu_key(r"Control Panel\Desktop", false) {
        if let Ok(path) = get_registry_string(&key, "WallPaper") {
            let path = normalize(&path);
            if !path.is_empty() {
                return Ok(path);
            }
        }
    }

    if let Some(path) = transcoded_wallpaper() {
        return Ok(path);
    }

    Ok(String::new())
}

fn transcoded_wallpaper() -> Option<String> {
    let app_data = std::env::var("APPDATA").ok()?;
    let path = PathBuf::from(app_data)
        .join("Microsoft")
        .join("Windows")
        .join("Themes")
        .join("TranscodedWallpaper");
    if path.exists() {
        Some(path.to_string_lossy().to_string())
    } else {
        None
    }
}

#[cfg(test)]
mod tests {
    use super::normalize;

    #[test]
    fn trims_quotes_and_whitespace() {
        assert_eq!(normalize("  \"C:\\Wallpapers\\a.jpg\"  "), "C:\\Wallpapers\\a.jpg");
        assert_eq!(normalize("C:\\Wallpapers\\a.jpg"), "C:\\Wallpapers\\a.jpg");
    }
}
