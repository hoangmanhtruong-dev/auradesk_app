use crate::registry::*;
use crate::{AuraWin32Error, Result};
use windows::Win32::Foundation::{LPARAM, WPARAM};
use windows::Win32::UI::WindowsAndMessaging::*;

fn to_wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

/// Chế độ giao diện Windows.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum AppTheme {
    Light,
    Dark,
}

/// Chuyển đổi Light/Dark Mode qua registry HKCU.
pub fn set_app_theme(theme: AppTheme) -> Result<()> {
    let value: u32 = match theme {
        AppTheme::Light => 1,
        AppTheme::Dark => 0,
    };
    let key = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        true,
    )?;
    set_registry_dword(&key, "AppsUseLightTheme", value)?;
    set_registry_dword(&key, "SystemUsesLightTheme", value)?;

    // Explorer/DWM đọc lại màu và theme khi nhận hai thông điệp này.
    send_setting_change("ImmersiveColorSet");
    send_setting_change("Environment");
    Ok(())
}

/// Đọc chế độ Light/Dark Mode hiện tại của Windows từ registry HKCU.
pub fn get_app_theme() -> Result<AppTheme> {
    let key = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        false,
    )?;
    let apps_light = get_registry_dword(&key, "AppsUseLightTheme").unwrap_or(0);
    if apps_light == 1 {
        Ok(AppTheme::Light)
    } else {
        Ok(AppTheme::Dark)
    }
}

/// Tính toán DWORD ABGR từ RGBA (Windows DWM lưu dưới dạng ABGR little-endian).
pub fn rgb_to_abgr(r: u8, g: u8, b: u8, a: u8) -> u32 {
    ((a as u32) << 24) | ((b as u32) << 16) | ((g as u32) << 8) | (r as u32)
}

fn abgr_to_rgb(abgr: u32) -> (u8, u8, u8) {
    (
        (abgr & 0xFF) as u8,
        ((abgr >> 8) & 0xFF) as u8,
        ((abgr >> 16) & 0xFF) as u8,
    )
}

/// Ghi màu nhấn vào đủ ba nơi Windows 11 đọc:
/// - `HKCU\Software\Microsoft\Windows\DWM`
/// - `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent`
/// - `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`
///
/// Sau đó broadcast `ImmersiveColorSet` để DWM/Explorer áp dụng ngay, không cần
/// khởi động lại Explorer.
pub fn set_accent_color(abgr: u32, color_prevalence: u32) -> Result<()> {
    let (r, g, b) = abgr_to_rgb(abgr);
    let palette = build_accent_palette(r, g, b);

    let dwm_key = open_hkcu_key(r"Software\Microsoft\Windows\DWM", true)?;
    set_registry_dword(&dwm_key, "AccentColor", abgr)?;
    let _ = set_registry_dword(&dwm_key, "AccentColorInactive", abgr);
    let _ = set_registry_dword(&dwm_key, "ColorPrevalence", color_prevalence);

    if let Ok(key) = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
        true,
    ) {
        let start = palette[4];
        let start_abgr = rgb_to_abgr(start[0], start[1], start[2], 0xFF);
        let _ = set_registry_dword(&key, "AccentColorMenu", abgr);
        let _ = set_registry_dword(&key, "StartColorMenu", start_abgr);

        let mut palette_bytes = Vec::with_capacity(32);
        for color in &palette {
            palette_bytes.extend_from_slice(&[color[0], color[1], color[2], 0]);
        }
        let _ = set_registry_binary(&key, "AccentPalette", &palette_bytes);
    }

    if let Ok(key) = open_hkcu_key(
        r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        true,
    ) {
        let _ = set_registry_dword(&key, "ColorPrevalence", color_prevalence);
    }

    send_setting_change("ImmersiveColorSet");
    send_setting_change("Environment");
    Ok(())
}

/// Đọc màu nhấn hiện tại của Windows.
///
/// `Dwm\AccentColor` là nguồn chính; một số bản Windows chỉ cập nhật
/// `Explorer\Accent\AccentColorMenu` nên dùng nó làm fallback. Trả về
/// `(r, g, b, a, color_prevalence)`.
pub fn get_accent_color() -> Result<(u8, u8, u8, u8, u32)> {
    const DWM: &str = r"Software\Microsoft\Windows\DWM";
    const EXPLORER: &str = r"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    const PERSONALIZE: &str = r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    let accent = read_registry_dword(DWM, "AccentColor")?
        .or(read_registry_dword(EXPLORER, "AccentColorMenu")?)
        .ok_or_else(|| {
            AuraWin32Error::InvalidState("Không tìm thấy màu nhấn trong registry HKCU".into())
        })?;

    let prevalence = read_registry_dword(DWM, "ColorPrevalence")?
        .or(read_registry_dword(PERSONALIZE, "ColorPrevalence")?)
        .unwrap_or(0);

    let (r, g, b) = abgr_to_rgb(accent);
    Ok((r, g, b, ((accent >> 24) & 0xFF) as u8, prevalence))
}

/// Sinh bảng 8 màu accent theo kiểu Windows 11: 7 sắc độ quanh màu gốc và 1 màu bù.
pub fn build_accent_palette(r: u8, g: u8, b: u8) -> [[u8; 3]; 8] {
    let (hue, saturation, lightness) = rgb_to_hsl(r, g, b);
    let lightness = lightness * 100.0;

    let specs = [
        (hue - 15.0, saturation, (lightness + 38.0).min(94.0)),
        (hue - 6.0, saturation, (lightness + 23.0).min(86.0)),
        (hue - 1.0, saturation, (lightness + 7.0).min(66.0)),
        (hue, saturation, lightness),
        (hue + 2.0, saturation, (lightness - 4.0).max(8.0)),
        (hue + 9.0, saturation, (lightness - 13.0).max(6.0)),
        (hue + 19.0, saturation, (lightness - 21.0).max(5.0)),
        (hue + 180.0, saturation.max(0.55), 50.0),
    ];

    specs.map(|(h, s, l)| hsl_to_rgb(normalize_hue(h), s.clamp(0.0, 1.0), (l / 100.0).clamp(0.0, 1.0)))
}

fn normalize_hue(hue: f64) -> f64 {
    ((hue % 360.0) + 360.0) % 360.0
}

fn rgb_to_hsl(r: u8, g: u8, b: u8) -> (f64, f64, f64) {
    let r = r as f64 / 255.0;
    let g = g as f64 / 255.0;
    let b = b as f64 / 255.0;
    let max = r.max(g).max(b);
    let min = r.min(g).min(b);
    let lightness = (max + min) / 2.0;

    if (max - min).abs() < f64::EPSILON {
        return (0.0, 0.0, lightness);
    }

    let delta = max - min;
    let saturation = if lightness > 0.5 {
        delta / (2.0 - max - min)
    } else {
        delta / (max + min)
    };

    let hue = if (max - r).abs() < f64::EPSILON {
        ((g - b) / delta + if g < b { 6.0 } else { 0.0 }) * 60.0
    } else if (max - g).abs() < f64::EPSILON {
        ((b - r) / delta + 2.0) * 60.0
    } else {
        ((r - g) / delta + 4.0) * 60.0
    };

    (hue, saturation, lightness)
}

fn hsl_to_rgb(hue: f64, saturation: f64, lightness: f64) -> [u8; 3] {
    let chroma = (1.0 - (2.0 * lightness - 1.0).abs()) * saturation;
    let hp = hue / 60.0;
    let x = chroma * (1.0 - ((hp % 2.0) - 1.0).abs());
    let (r1, g1, b1) = match hp as i32 {
        0 => (chroma, x, 0.0),
        1 => (x, chroma, 0.0),
        2 => (0.0, chroma, x),
        3 => (0.0, x, chroma),
        4 => (x, 0.0, chroma),
        _ => (chroma, 0.0, x),
    };
    let m = lightness - chroma / 2.0;
    [
        ((r1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
        ((g1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
        ((b1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
    ]
}

/// Gửi WM_SETTINGCHANGE tới mọi cửa sổ. Đây là best-effort: một số cửa sổ
/// treo không được phép làm hỏng thao tác ghi registry đã thành công.
pub fn send_setting_change(param: &str) {
    let wide = to_wide(param);
    let mut result: usize = 0;
    unsafe {
        let _ = SendMessageTimeoutW(
            HWND_BROADCAST,
            WM_SETTINGCHANGE,
            WPARAM(0),
            LPARAM(wide.as_ptr() as isize),
            SMTO_ABORTIFHUNG,
            500,
            Some(&mut result),
        );
    }
}

#[cfg(test)]
mod tests {
    use super::{build_accent_palette, rgb_to_abgr, rgb_to_hsl};

    #[test]
    fn abgr_matches_windows_blue_layout() {
        assert_eq!(rgb_to_abgr(0, 120, 212, 255), 0xFFD47800);
    }

    fn assert_close(actual: [u8; 3], expected: [u8; 3], tolerance: i16) {
        for (actual, expected) in actual.iter().zip(expected.iter()) {
            let diff = (*actual as i16 - *expected as i16).abs();
            assert!(
                diff <= tolerance,
                "expected {expected:?}, got {actual:?} (lệch {diff})"
            );
        }
    }

    #[test]
    fn palette_anchors_on_base_color() {
        let palette = build_accent_palette(0, 120, 212);
        assert_eq!(palette.len(), 8);
        // Màu gốc phải trùng tuyệt đối; các sắc độ còn lại là xấp xỉ HSL nên
        // chấp nhận sai số làm tròn so với bảng palette thật của Windows 11.
        assert_eq!(palette[3], [0, 120, 212]);
        assert_close(palette[4], [0, 103, 192], 3);
        assert_close(palette[0], [153, 235, 255], 4);
    }

    #[test]
    fn hsl_round_trip_for_primary_colors() {
        let (h, s, l) = rgb_to_hsl(255, 0, 0);
        assert!((h - 0.0).abs() < 0.01);
        assert!((s - 1.0).abs() < 0.01);
        assert!((l - 0.5).abs() < 0.01);
    }

    #[test]
    fn test_get_app_theme_reads_hkcu() {
        // Chỉ đọc trạng thái HKCU hiện tại (không ghi Registry hay broadcast WM_SETTINGCHANGE trong unit test CI).
        let current = super::get_app_theme();
        assert!(current.is_ok(), "get_app_theme failed: {:?}", current.err());
    }

    #[test]
    #[ignore = "Broadcasts WM_SETTINGCHANGE to live Windows desktop; run manually with --ignored"]
    fn test_set_and_get_theme_live() {
        let orig = super::get_app_theme().expect("get_app_theme failed");
        let res = super::set_app_theme(orig);
        assert!(res.is_ok(), "set_app_theme failed: {:?}", res.err());
        assert_eq!(super::get_app_theme().unwrap(), orig);
    }
}
