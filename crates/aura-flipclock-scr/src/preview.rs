//! Chế độ `/p <HWND>`: nhúng đồng hồ vào ô preview của hộp thoại
//! "Screen Saver Settings".
//!
//! Windows tạo một cửa sổ cha nhỏ và truyền HWND của nó qua dòng lệnh. Ta tạo
//! một cửa sổ con `WS_CHILD` lấp đầy vùng client của cửa sổ cha, vẽ đồng hồ
//! bằng cùng renderer với chế độ toàn màn hình và tự thoát khi cửa sổ cha đóng.

use aura_win32::{AuraWin32Error, Result};
use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, WPARAM};
use windows::Win32::Graphics::Gdi::{
    BeginPaint, EndPaint, InvalidateRect, PAINTSTRUCT, UpdateWindow,
};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::core::PCWSTR;

use crate::clock::ClockRenderer;
use crate::util::{current_stamp, last_error, register_window_class, to_wide};

const PREVIEW_CLASS: &str = "AuraFlipClockPreview";
const TIMER_ID: usize = 1;

struct PreviewState {
    renderer: ClockRenderer,
    last_stamp: (u16, u16, u16, u16, u16),
    parent: HWND,
}

impl PreviewState {
    fn new(parent: HWND) -> Self {
        Self {
            renderer: ClockRenderer::new(),
            last_stamp: current_stamp(),
            parent,
        }
    }
}

fn state_ptr(hwnd: HWND) -> *mut PreviewState {
    unsafe { GetWindowLongPtrW(hwnd, GWLP_USERDATA) as *mut PreviewState }
}

unsafe extern "system" fn preview_wndproc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    match msg {
        WM_CREATE => {
            let parent = GetParent(hwnd);
            let state = Box::new(PreviewState::new(parent));
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, Box::into_raw(state) as isize);
            LRESULT(0)
        }
        WM_ERASEBKGND => LRESULT(1),
        WM_PAINT => {
            let mut paint = PAINTSTRUCT::default();
            let hdc = BeginPaint(hwnd, &mut paint);
            let state = state_ptr(hwnd);
            if !state.is_null() {
                let mut client = windows::Win32::Foundation::RECT::default();
                if GetClientRect(hwnd, &mut client).is_ok() {
                    (*state).renderer.paint(
                        hdc,
                        client.right - client.left,
                        client.bottom - client.top,
                        (0, 0),
                        true,
                    );
                }
            }
            let _ = EndPaint(hwnd, &paint);
            LRESULT(0)
        }
        WM_SIZE => {
            let _ = InvalidateRect(hwnd, None, false);
            LRESULT(0)
        }
        WM_TIMER => {
            let state = state_ptr(hwnd);
            if !state.is_null() {
                if (*state).parent.0 != 0 && !IsWindow((*state).parent).as_bool() {
                    let _ = DestroyWindow(hwnd);
                    return LRESULT(0);
                }
                let stamp = current_stamp();
                if stamp != (*state).last_stamp {
                    (*state).last_stamp = stamp;
                    let _ = InvalidateRect(hwnd, None, false);
                }
            }
            LRESULT(0)
        }
        WM_DESTROY => {
            let _ = KillTimer(hwnd, TIMER_ID);
            let state = state_ptr(hwnd);
            if !state.is_null() {
                SetWindowLongPtrW(hwnd, GWLP_USERDATA, 0);
                drop(Box::from_raw(state));
            }
            PostQuitMessage(0);
            LRESULT(0)
        }
        _ => DefWindowProcW(hwnd, msg, wparam, lparam),
    }
}

/// Tạo cửa sổ preview trong `parent_hwnd` và chạy message loop cho đến khi
/// hộp thoại Screen Saver Settings đóng cửa sổ.
pub fn run(parent_hwnd: isize) -> Result<()> {
    if parent_hwnd == 0 {
        return Err(AuraWin32Error::InvalidState(
            "missing parent HWND for /p".into(),
        ));
    }

    let parent = HWND(parent_hwnd);
    let class_name = to_wide(PREVIEW_CLASS);

    unsafe {
        register_window_class(PREVIEW_CLASS, Some(preview_wndproc))?;

        let instance = GetModuleHandleW(None).map_err(|error| {
            AuraWin32Error::Win32(error.code().0, "GetModuleHandleW preview".into())
        })?;

        let mut client = windows::Win32::Foundation::RECT::default();
        GetClientRect(parent, &mut client).map_err(|error| {
            AuraWin32Error::Win32(
                error.code().0,
                format!("GetClientRect preview: {error}"),
            )
        })?;

        let width = (client.right - client.left).max(1);
        let height = (client.bottom - client.top).max(1);

        let hwnd = CreateWindowExW(
            WINDOW_EX_STYLE::default(),
            PCWSTR(class_name.as_ptr()),
            PCWSTR::null(),
            WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN,
            0,
            0,
            width,
            height,
            parent,
            HMENU::default(),
            instance,
            None,
        );

        if hwnd.0 == 0 {
            return Err(last_error("CreateWindowExW preview"));
        }

        let _ = ShowWindow(hwnd, SW_SHOW);
        let _ = UpdateWindow(hwnd);

        if SetTimer(hwnd, TIMER_ID, 1000, None) == 0 {
            let _ = DestroyWindow(hwnd);
            return Err(last_error("SetTimer preview"));
        }

        let mut msg = MSG::default();
        while GetMessageW(&mut msg, HWND::default(), 0, 0).0 > 0 {
            let _ = TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }

    Ok(())
}