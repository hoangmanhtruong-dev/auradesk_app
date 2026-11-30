//! Renderer GDI cho đồng hồ lật.
//!
//! Toàn bộ giao diện được vẽ bằng GDI thuần (không phụ thuộc thư viện UI) để
//! screen saver có thể chạy như một process độc lập, không cần WebView2.
//! Bốn thẻ số được vẽ với bóng đổ, viền, đường gấp giữa thẻ và hai khấc hai bên
//! để tạo cảm giác "flip clock". Màu nhấn lấy từ accent hiện tại của Windows.

use aura_win32::registry::{get_registry_dword, open_hkcu_key};
use windows::Win32::Foundation::{COLORREF, RECT};
use windows::Win32::Graphics::Gdi::*;
use windows::Win32::System::SystemInformation::GetLocalTime;
use windows::core::PCWSTR;

/// Màu nền gần đen, hơi ngả xanh tím.
const BG: COLORREF = rgb(8, 8, 11);
const CARD: COLORREF = rgb(20, 20, 27);
const CARD_SHADOW: COLORREF = rgb(4, 4, 6);
const CARD_BORDER: COLORREF = rgb(42, 42, 55);
const DIGIT: COLORREF = rgb(242, 242, 246);
const DATE: COLORREF = rgb(150, 150, 163);
const FOOTER: COLORREF = rgb(72, 72, 86);
/// Accent dự phòng khi registry không có AccentColor (#8B5CF6).
const FALLBACK_ACCENT: COLORREF = rgb(139, 92, 246);

const WEEKDAYS: [&str; 7] = [
    "Chủ Nhật",
    "Thứ Hai",
    "Thứ Ba",
    "Thứ Tư",
    "Thứ Năm",
    "Thứ Sáu",
    "Thứ Bảy",
];

/// Màu RGB → COLORREF (0x00BBGGRR).
const fn rgb(r: u8, g: u8, b: u8) -> COLORREF {
    COLORREF(r as u32 | ((g as u32) << 8) | ((b as u32) << 16))
}

/// Trộn `fg` vào `bg` theo tỉ lệ `amount` (0.0–1.0), dùng để tạo quầng sáng
/// nhiều lớp cho dấu hai chấm mà không cần alpha blending.
fn blend(fg: COLORREF, bg: COLORREF, amount: f32) -> COLORREF {
    let channel = |shift: u32| {
        let fg_c = ((fg.0 >> shift) & 0xFF) as f32;
        let bg_c = ((bg.0 >> shift) & 0xFF) as f32;
        (bg_c + (fg_c - bg_c) * amount).round().clamp(0.0, 255.0) as u32
    };
    COLORREF(channel(0) | (channel(8) << 8) | (channel(16) << 16))
}

/// Đọc AccentColor từ DWM. Giá trị DWM lưu dạng ABGR (0xAABBGGRR).
fn system_accent() -> COLORREF {
    let Ok(key) = open_hkcu_key(r"Software\Microsoft\Windows\DWM", false) else {
        return FALLBACK_ACCENT;
    };
    let value = get_registry_dword(&key, "AccentColor").unwrap_or(0);

    if value == 0 || value & 0x00FF_FFFF == 0 {
        return FALLBACK_ACCENT;
    }

    let r = (value & 0xFF) as u8;
    let g = ((value >> 8) & 0xFF) as u8;
    let b = ((value >> 16) & 0xFF) as u8;
    rgb(r, g, b)
}

fn format_date(now: &windows::Win32::Foundation::SYSTEMTIME) -> String {
    let weekday = WEEKDAYS
        .get(now.wDayOfWeek as usize)
        .copied()
        .unwrap_or("Hôm nay");
    format!(
        "{} · {} tháng {}, {}",
        weekday, now.wDay, now.wMonth, now.wYear
    )
}

fn create_font(height_px: i32, weight: i32, face: &str) -> HFONT {
    let face: Vec<u16> = face.encode_utf16().chain(std::iter::once(0)).collect();
    unsafe {
        CreateFontW(
            -height_px.max(8),
            0,
            0,
            0,
            weight,
            0,
            0,
            0,
            DEFAULT_CHARSET.0 as u32,
            OUT_TT_PRECIS.0 as u32,
            CLIP_DEFAULT_PRECIS.0 as u32,
            CLEARTYPE_QUALITY.0 as u32,
            (DEFAULT_PITCH.0 | FF_DONTCARE.0) as u32,
            PCWSTR(face.as_ptr()),
        )
    }
}

unsafe fn draw_text_centered(
    hdc: HDC,
    text: &str,
    rect: &mut RECT,
    font: HFONT,
    color: COLORREF,
) {
    let mut wide: Vec<u16> = text.encode_utf16().collect();
    SelectObject(hdc, font);
    SetTextColor(hdc, color);
    DrawTextW(
        hdc,
        &mut wide,
        rect,
        DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX,
    );
}

/// Bộ vẽ đồng hồ. Các GDI object được tạo một lần và tái sử dụng; font được
/// cache theo kích thước thẻ để không phải tạo lại mỗi khung hình.
pub struct ClockRenderer {
    bg_brush: HBRUSH,
    card_brush: HBRUSH,
    shadow_brush: HBRUSH,
    accent_brush: HBRUSH,
    accent_mid_brush: HBRUSH,
    accent_dim_brush: HBRUSH,
    border_pen: HPEN,
    hollow_brush: HBRUSH,
    null_pen: HPEN,
    digit_font: HFONT,
    date_font: HFONT,
    footer_font: HFONT,
    font_key: i32,
}

impl ClockRenderer {
    pub fn new() -> Self {
        let accent = system_accent();
        unsafe {
            Self {
                bg_brush: CreateSolidBrush(BG),
                card_brush: CreateSolidBrush(CARD),
                shadow_brush: CreateSolidBrush(CARD_SHADOW),
                accent_brush: CreateSolidBrush(accent),
                accent_mid_brush: CreateSolidBrush(blend(accent, BG, 0.55)),
                accent_dim_brush: CreateSolidBrush(blend(accent, BG, 0.18)),
                border_pen: CreatePen(PS_SOLID, 1, CARD_BORDER),
                hollow_brush: HBRUSH(GetStockObject(HOLLOW_BRUSH).0),
                null_pen: HPEN(GetStockObject(NULL_PEN).0),
                digit_font: HFONT::default(),
                date_font: HFONT::default(),
                footer_font: HFONT::default(),
                font_key: 0,
            }
        }
    }

    fn ensure_fonts(&mut self, card_h: i32) {
        if self.font_key == card_h && self.digit_font.0 != 0 {
            return;
        }

        unsafe {
            delete_gdi(self.digit_font.0);
            delete_gdi(self.date_font.0);
            delete_gdi(self.footer_font.0);
        }

        self.digit_font = create_font((card_h as f32 * 0.92) as i32, FW_BOLD.0 as i32, "Segoe UI");
        self.date_font = create_font(
            (card_h as f32 * 0.115).max(12.0) as i32,
            FW_NORMAL.0 as i32,
            "Segoe UI",
        );
        self.footer_font = create_font(
            (card_h as f32 * 0.052).max(10.0) as i32,
            FW_SEMIBOLD.0 as i32,
            "Segoe UI",
        );
        self.font_key = card_h;
    }

    /// Vẽ toàn bộ màn hình với GDI double-buffering chống nhấp nháy. `offset` là độ dịch chống burn-in (pixel).
    /// `preview = true` sẽ ẩn phần chân trang và bỏ ngày tháng khi ô preview quá nhỏ.
    pub fn paint(
        &mut self,
        target_hdc: HDC,
        width: i32,
        height: i32,
        offset: (i32, i32),
        preview: bool,
    ) {
        if width <= 0 || height <= 0 {
            return;
        }

        // Tạo bộ đệm off-screen (double buffer) để tránh flicker khi vẽ đè thẻ số & ngày tháng.
        let (hdc, mem_dc, mem_bmp, old_bmp) = unsafe {
            let mem_dc = CreateCompatibleDC(target_hdc);
            if !mem_dc.is_invalid() {
                let mem_bmp = CreateCompatibleBitmap(target_hdc, width, height);
                if !mem_bmp.is_invalid() {
                    let old_bmp = SelectObject(mem_dc, mem_bmp);
                    (mem_dc, Some(mem_dc), Some(mem_bmp), Some(old_bmp))
                } else {
                    let _ = DeleteDC(mem_dc);
                    (target_hdc, None, None, None)
                }
            } else {
                (target_hdc, None, None, None)
            }
        };

        let now = unsafe { GetLocalTime() };
        let date_text = format_date(&now);

        let card_h = ((height as f32 * 0.52)
            .min(width as f32 * 0.29)
            .max(18.0)) as i32;
        let card_w = (card_h as f32 * 0.70) as i32;
        let gap = (card_h as f32 * 0.055) as i32;
        let colon_w = (card_h as f32 * 0.24) as i32;
        let total_w = card_w * 4 + gap * 2 + colon_w;

        let show_date = !preview || card_h >= 90;
        let date_font_px = ((card_h as f32 * 0.115).max(12.0)) as i32;
        let date_gap = (card_h as f32 * 0.11) as i32;
        let date_h = (date_font_px as f32 * 1.35) as i32;
        let group_h = card_h + if show_date { date_gap + date_h } else { 0 };

        let center_x = width / 2 + offset.0;
        let top = (height - group_h) / 2 + offset.1;

        self.ensure_fonts(card_h);

        let corner = ((card_h as f32 * 0.085) as i32).max(4);
        let shape = corner * 2;
        let seam_h = ((card_h as f32 * 0.007) as i32).max(1);
        let notch_r = ((card_h as f32 * 0.009) as i32).max(2);
        let mid = top + card_h / 2;

        unsafe {
            let background = RECT {
                left: 0,
                top: 0,
                right: width,
                bottom: height,
            };
            FillRect(hdc, &background, self.bg_brush);
            SetBkMode(hdc, TRANSPARENT);

            let digits = [
                now.wHour as u32 / 10,
                now.wHour as u32 % 10,
                now.wMinute as u32 / 10,
                now.wMinute as u32 % 10,
            ];

            let mut x = center_x - total_w / 2;
            let mut colon_center = 0;

            for (index, digit) in digits.iter().enumerate() {
                let left = x;
                let right = x + card_w;

                // Bóng đổ lệch nhẹ xuống dưới.
                let shadow_dy = ((card_h as f32 * 0.012) as i32).max(1);
                SelectObject(hdc, self.shadow_brush);
                SelectObject(hdc, self.null_pen);
                RoundRect(
                    hdc,
                    left + shadow_dy / 2,
                    top + shadow_dy,
                    right + shadow_dy / 2,
                    top + card_h + shadow_dy,
                    shape,
                    shape,
                );

                // Mặt thẻ.
                SelectObject(hdc, self.card_brush);
                RoundRect(hdc, left, top, right, top + card_h, shape, shape);

                // Viền mảnh.
                SelectObject(hdc, self.hollow_brush);
                SelectObject(hdc, self.border_pen);
                RoundRect(hdc, left, top, right, top + card_h, shape, shape);

                // Chữ số.
                let mut digit_rect = RECT {
                    left: left + card_w / 16,
                    top: top + card_h / 32,
                    right: right - card_w / 16,
                    bottom: top + card_h - card_h / 32,
                };
                draw_text_centered(
                    hdc,
                    &digit.to_string(),
                    &mut digit_rect,
                    self.digit_font,
                    DIGIT,
                );

                // Đường gấp giữa thẻ, đè lên chữ số.
                let seam = RECT {
                    left: left + shape / 3,
                    top: mid - seam_h / 2,
                    right: right - shape / 3,
                    bottom: mid - seam_h / 2 + seam_h,
                };
                FillRect(hdc, &seam, self.bg_brush);

                // Hai khấc bán nguyệt ở hai bên thẻ.
                SelectObject(hdc, self.bg_brush);
                SelectObject(hdc, self.null_pen);
                Ellipse(
                    hdc,
                    left - notch_r,
                    mid - notch_r,
                    left + notch_r,
                    mid + notch_r,
                );
                Ellipse(
                    hdc,
                    right - notch_r,
                    mid - notch_r,
                    right + notch_r,
                    mid + notch_r,
                );

                x += card_w;
                if index == 1 {
                    colon_center = x + colon_w / 2;
                    x += colon_w;
                } else {
                    x += gap;
                }
            }

            // Dấu hai chấm với 3 lớp quầng sáng.
            let dot_r = ((card_h as f32 * 0.046) as i32).max(3);
            SelectObject(hdc, self.null_pen);
            for cy in [top + card_h * 37 / 100, top + card_h * 63 / 100] {
                for (brush, radius) in [
                    (self.accent_dim_brush, dot_r * 23 / 10),
                    (self.accent_mid_brush, dot_r * 16 / 10),
                    (self.accent_brush, dot_r),
                ] {
                    SelectObject(hdc, brush);
                    Ellipse(
                        hdc,
                        colon_center - radius,
                        cy - radius,
                        colon_center + radius,
                        cy + radius,
                    );
                }
            }

            // Ngày tháng kiểu Việt Nam.
            if show_date {
                let mut date_rect = RECT {
                    left: 0,
                    top: top + card_h + date_gap,
                    right: width,
                    bottom: top + card_h + date_gap + date_h,
                };
                draw_text_centered(
                    hdc,
                    &date_text,
                    &mut date_rect,
                    self.date_font,
                    DATE,
                );
            }

            // Chân trang: một gạch accent nhỏ và tên sản phẩm.
            let footer_px = ((card_h as f32 * 0.052).max(10.0)) as i32;
            if !preview && height >= 480 {
                let footer_top = height - footer_px * 3 + offset.1;
                let bar_w = (footer_px as f32 * 1.6) as i32;
                let bar_h = (footer_px as f32 * 0.08).max(2.0) as i32;
                let bar = RECT {
                    left: center_x - bar_w / 2,
                    top: footer_top,
                    right: center_x + bar_w / 2,
                    bottom: footer_top + bar_h,
                };
                SelectObject(hdc, self.accent_brush);
                SelectObject(hdc, self.null_pen);
                FillRect(hdc, &bar, self.accent_brush);

                let mut footer_rect = RECT {
                    left: 0,
                    top: footer_top + bar_h * 3,
                    right: width,
                    bottom: footer_top + bar_h * 3 + footer_px * 2,
                };
                draw_text_centered(
                    hdc,
                    "AURAFLIPCLOCK",
                    &mut footer_rect,
                    self.footer_font,
                    FOOTER,
                );
            }

            // Trả các object tạm về stock object để font/brush có thể bị xoá an
            // toàn khi cửa sổ đổi kích thước hoặc process kết thúc.
            SelectObject(hdc, HGDIOBJ(GetStockObject(BLACK_BRUSH).0));
            SelectObject(hdc, HGDIOBJ(GetStockObject(NULL_PEN).0));
            SelectObject(hdc, HGDIOBJ(GetStockObject(SYSTEM_FONT).0));

            // Đẩy toàn bộ khung hình từ off-screen buffer lên DC thật một lần duy nhất.
            if let (Some(mdc), Some(mbmp), Some(obmp)) = (mem_dc, mem_bmp, old_bmp) {
                let _ = BitBlt(target_hdc, 0, 0, width, height, mdc, 0, 0, SRCCOPY);
                SelectObject(mdc, obmp);
                let _ = DeleteObject(mbmp);
                let _ = DeleteDC(mdc);
            }
        }
    }
}

impl Default for ClockRenderer {
    fn default() -> Self {
        Self::new()
    }
}

impl Drop for ClockRenderer {
    fn drop(&mut self) {
        unsafe {
            delete_gdi(self.digit_font.0);
            delete_gdi(self.date_font.0);
            delete_gdi(self.footer_font.0);
            delete_gdi(self.bg_brush.0);
            delete_gdi(self.card_brush.0);
            delete_gdi(self.shadow_brush.0);
            delete_gdi(self.accent_brush.0);
            delete_gdi(self.accent_mid_brush.0);
            delete_gdi(self.accent_dim_brush.0);
            delete_gdi(self.border_pen.0);
        }
    }
}

unsafe fn delete_gdi(handle: isize) {
    if handle != 0 {
        let _ = DeleteObject(HGDIOBJ(handle));
    }
}

#[cfg(test)]
mod tests {
    use super::{format_date, WEEKDAYS};
    use windows::Win32::Foundation::SYSTEMTIME;

    #[test]
    fn formats_vietnamese_date() {
        let time = SYSTEMTIME {
            wYear: 2026,
            wMonth: 11,
            wDay: 14,
            wDayOfWeek: 6,
            ..Default::default()
        };
        assert_eq!(format_date(&time), "Thứ Bảy · 14 tháng 11, 2026");
    }

    #[test]
    fn weekday_names_cover_full_week() {
        assert_eq!(WEEKDAYS.len(), 7);
        assert_eq!(WEEKDAYS[0], "Chủ Nhật");
        assert_eq!(WEEKDAYS[6], "Thứ Bảy");
    }
}