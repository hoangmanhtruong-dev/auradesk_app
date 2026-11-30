//! Tiện ích dùng chung cho screen saver: chuỗi UTF-16, tách toạ độ LPARAM,
//! đăng ký window class và chuyển lỗi Win32.

use aura_win32::{AuraWin32Error, Result};
use windows::core::PCWSTR;
use windows::Win32::Foundation::{GetLastError, HINSTANCE};
use windows::Win32::Graphics::Gdi::{GetStockObject, BLACK_BRUSH, HBRUSH};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::System::SystemInformation::GetLocalTime;
use windows::Win32::UI::WindowsAndMessaging::{
    LoadCursorW, RegisterClassW, CS_HREDRAW, CS_VREDRAW, IDC_ARROW, WNDCLASSW, WNDPROC,
};

/// Chuyển `&str` thành chuỗi UTF-16 có ký tự NUL kết thúc — yêu cầu bắt buộc
/// của mọi API Win32 nhận `LPCWSTR`.
pub fn to_wide(value: &str) -> Vec<u16> {
    value.encode_utf16().chain(std::iter::once(0)).collect()
}

/// Lấy 16 bit thấp của LPARAM dưới dạng số có dấu (toạ độ X của chuột).
pub fn loword_signed(value: isize) -> i32 {
    (value as i32 & 0xFFFF) as i16 as i32
}

/// Lấy 16 bit cao của LPARAM dưới dạng số có dấu (toạ độ Y của chuột).
pub fn hiword_signed(value: isize) -> i32 {
    ((value as i32 >> 16) & 0xFFFF) as i16 as i32
}

/// Ảnh chụp thời gian hiện tại dùng để quyết định có cần vẽ lại hay không.
/// Trả về (năm, tháng, ngày, giờ, phút).
pub fn current_stamp() -> (u16, u16, u16, u16, u16) {
    let now = unsafe { GetLocalTime() };
    (now.wYear, now.wMonth, now.wDay, now.wHour, now.wMinute)
}

/// Chuyển lỗi Win32 gần nhất thành `AuraWin32Error`.
pub fn last_error(context: &str) -> AuraWin32Error {
    match unsafe { GetLastError() } {
        Ok(()) => AuraWin32Error::Win32(0, format!("{context}: no error reported")),
        Err(error) => AuraWin32Error::Win32(error.code().0, format!("{context}: {error}")),
    }
}

/// Đăng ký một window class với cursor mũi tên mặc định.
///
/// `WNDCLASSW` được điền đầy đủ; class name là chuỗi UTF-16 có NUL kết thúc.
pub unsafe fn register_window_class(name: &str, proc: WNDPROC) -> Result<()> {
    let instance: HINSTANCE = GetModuleHandleW(None)
        .map_err(|error| AuraWin32Error::Win32(error.code().0, "GetModuleHandleW".into()))?
        .into();

    let class_name = to_wide(name);
    let window_class = WNDCLASSW {
        style: CS_HREDRAW | CS_VREDRAW,
        lpfnWndProc: proc,
        hInstance: instance,
        hCursor: LoadCursorW(HINSTANCE::default(), IDC_ARROW).unwrap_or_default(),
        hbrBackground: HBRUSH(GetStockObject(BLACK_BRUSH).0),
        lpszClassName: PCWSTR(class_name.as_ptr()),
        ..Default::default()
    };

    if RegisterClassW(&window_class) == 0 {
        return Err(last_error("RegisterClassW"));
    }

    Ok(())
}