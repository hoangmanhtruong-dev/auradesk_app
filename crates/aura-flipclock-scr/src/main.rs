#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

//! AuraFlipClock — screen saver đồng hồ lật của AuraDesk.
//!
//! Windows gọi file `.scr` với các tham số:
//! - `/s` — chạy toàn màn hình,
//! - `/c` (hoặc `/c:...`) — mở hộp thoại cấu hình,
//! - `/p <HWND>` — nhúng preview vào hộp thoại Screen Saver Settings.
//!
//! Không có WebView2, không phụ thuộc Tauri: toàn bộ giao diện vẽ bằng GDI để
//! process khởi động nhanh và giữ mức RAM/CPU thấp.

mod args;
mod burnin;
mod clock;
mod input;
mod preview;
mod util;

use std::process::exit;

use aura_win32::{AuraWin32Error, Result};
use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, RECT, WPARAM};
use windows::Win32::Graphics::Gdi::{
    BeginPaint, EndPaint, InvalidateRect, PAINTSTRUCT, UpdateWindow,
};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::UI::WindowsAndMessaging::*;
use windows::core::PCWSTR;

use args::ScrArgs;
use burnin::PixelShifter;
use clock::ClockRenderer;
use input::{InputGuard, DEFAULT_THRESHOLD_PX};
use util::{
    current_stamp, hiword_signed, last_error, loword_signed, register_window_class, to_wide,
};

const FULLSCREEN_CLASS: &str = "AuraFlipClockFullscreen";
const TIMER_ID: usize = 1;

struct FullscreenState {
    renderer: ClockRenderer,
    guard: InputGuard,
    shifter: PixelShifter,
    offset: (i32, i32),
    last_stamp: (u16, u16, u16, u16, u16),
}

impl FullscreenState {
    fn new() -> Self {
        Self {
            renderer: ClockRenderer::new(),
            guard: InputGuard::new(DEFAULT_THRESHOLD_PX),
            shifter: PixelShifter::new(),
            offset: (0, 0),
            last_stamp: current_stamp(),
        }
    }
}

fn state_ptr(hwnd: HWND) -> *mut FullscreenState {
    unsafe { GetWindowLongPtrW(hwnd, GWLP_USERDATA) as *mut FullscreenState }
}

unsafe fn virtual_screen() -> (i32, i32, i32, i32) {
    (
        GetSystemMetrics(SM_XVIRTUALSCREEN),
        GetSystemMetrics(SM_YVIRTUALSCREEN),
        GetSystemMetrics(SM_CXVIRTUALSCREEN).max(1),
        GetSystemMetrics(SM_CYVIRTUALSCREEN).max(1),
    )
}

unsafe fn resize_to_virtual_screen(hwnd: HWND) {
    let (x, y, width, height) = virtual_screen();
    let _ = SetWindowPos(
        hwnd,
        HWND_TOPMOST,
        x,
        y,
        width,
        height,
        SWP_NOACTIVATE,
    );
}

unsafe fn request_exit(hwnd: HWND) {
    let _ = DestroyWindow(hwnd);
}

unsafe extern "system" fn fullscreen_wndproc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    match msg {
        WM_CREATE => {
            let state = Box::new(FullscreenState::new());
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, Box::into_raw(state) as isize);
            LRESULT(0)
        }
        WM_ERASEBKGND => LRESULT(1),
        WM_PAINT => {
            let mut paint = PAINTSTRUCT::default();
            let hdc = BeginPaint(hwnd, &mut paint);
            let state = state_ptr(hwnd);
            if !state.is_null() {
                let mut client = RECT::default();
                if GetClientRect(hwnd, &mut client).is_ok() {
                    let offset = (*state).offset;
                    (*state).renderer.paint(
                        hdc,
                        client.right - client.left,
                        client.bottom - client.top,
                        offset,
                        false,
                    );
                }
            }
            let _ = EndPaint(hwnd, &paint);
            LRESULT(0)
        }
        WM_TIMER => {
            let state = state_ptr(hwnd);
            if !state.is_null() {
                let offset = (*state).shifter.offset();
                let stamp = current_stamp();
                if offset != (*state).offset || stamp != (*state).last_stamp {
                    (*state).offset = offset;
                    (*state).last_stamp = stamp;
                    let _ = InvalidateRect(hwnd, None, false);
                }
            }
            LRESULT(0)
        }
        WM_MOUSEMOVE => {
            let state = state_ptr(hwnd);
            if !state.is_null()
                && (*state)
                    .guard
                    .on_mouse_move(loword_signed(lparam.0), hiword_signed(lparam.0))
            {
                request_exit(hwnd);
            }
            LRESULT(0)
        }
        WM_LBUTTONDOWN
        | WM_RBUTTONDOWN
        | WM_MBUTTONDOWN
        | WM_XBUTTONDOWN
        | WM_MOUSEWHEEL => {
            let state = state_ptr(hwnd);
            if !state.is_null() {
                (*state).guard.request_exit();
                if (*state).guard.should_exit() {
                    request_exit(hwnd);
                }
            }
            LRESULT(0)
        }
        WM_KEYDOWN | WM_SYSKEYDOWN => {
            let state = state_ptr(hwnd);
            if !state.is_null() {
                (*state).guard.on_key_down();
                if (*state).guard.should_exit() {
                    request_exit(hwnd);
                }
            }
            LRESULT(0)
        }
        WM_SETCURSOR => {
            let _ = SetCursor(HCURSOR::default());
            LRESULT(1)
        }
        WM_DISPLAYCHANGE => {
            resize_to_virtual_screen(hwnd);
            let _ = InvalidateRect(hwnd, None, false);
            LRESULT(0)
        }
        WM_CLOSE => {
            request_exit(hwnd);
            LRESULT(0)
        }
        WM_DESTROY => {
            let _ = KillTimer(hwnd, TIMER_ID);
            let state = state_ptr(hwnd);
            if !state.is_null() {
                SetWindowLongPtrW(hwnd, GWLP_USERDATA, 0);
                drop(Box::from_raw(state));
            }
            ShowCursor(true);
            PostQuitMessage(0);
            LRESULT(0)
        }
        _ => DefWindowProcW(hwnd, msg, wparam, lparam),
    }
}

fn run_fullscreen() -> Result<()> {
    let class_name = to_wide(FULLSCREEN_CLASS);

    unsafe {
        register_window_class(FULLSCREEN_CLASS, Some(fullscreen_wndproc))?;

        let instance = GetModuleHandleW(None).map_err(|error| {
            AuraWin32Error::Win32(error.code().0, "GetModuleHandleW fullscreen".into())
        })?;

        let (x, y, width, height) = virtual_screen();
        let hwnd = CreateWindowExW(
            WS_EX_TOPMOST,
            PCWSTR(class_name.as_ptr()),
            PCWSTR::null(),
            WS_POPUP | WS_VISIBLE,
            x,
            y,
            width,
            height,
            HWND::default(),
            HMENU::default(),
            instance,
            None,
        );

        if hwnd.0 == 0 {
            return Err(last_error("CreateWindowExW fullscreen"));
        }

        let _ = ShowWindow(hwnd, SW_SHOW);
        let _ = UpdateWindow(hwnd);
        let _ = SetForegroundWindow(hwnd);

        // Ẩn con trỏ trong suốt thời gian screen saver chạy.
        ShowCursor(false);

        if SetTimer(hwnd, TIMER_ID, 1000, None) == 0 {
            let _ = DestroyWindow(hwnd);
            return Err(last_error("SetTimer fullscreen"));
        }

        let mut msg = MSG::default();
        while GetMessageW(&mut msg, HWND::default(), 0, 0).0 > 0 {
            let _ = TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }

    Ok(())
}

fn run_configure() {
    let text = to_wide(
        "AuraFlipClock là screen saver đồng hồ lật của AuraDesk.\n\n\
         • Màu nhấn lấy theo accent hiện tại của Windows.\n\
         • Đặt làm screen saver: Settings → Personalization → Lock screen \
         → Screen saver → chọn AuraFlipClock.\n\
         • Chống burn-in: đồng hồ tự dịch chuyển nhẹ mỗi 20 giây.\n\n\
         Nhấn OK để đóng.",
    );
    let caption = to_wide("AuraFlipClock");

    unsafe {
        MessageBoxW(
            HWND::default(),
            PCWSTR(text.as_ptr()),
            PCWSTR(caption.as_ptr()),
            MB_OK | MB_ICONINFORMATION,
        );
    }
}

fn report_error(error: &AuraWin32Error) {
    let text = to_wide(&format!("AuraFlipClock gặp lỗi:\n\n{error}"));
    let caption = to_wide("AuraFlipClock");

    unsafe {
        MessageBoxW(
            HWND::default(),
            PCWSTR(text.as_ptr()),
            PCWSTR(caption.as_ptr()),
            MB_OK | MB_ICONERROR,
        );
    }
}

fn main() {
    // Cần gọi trước khi tạo cửa sổ để chữ và layout sắc nét trên màn hình HiDPI.
    unsafe {
        let _ = SetProcessDPIAware();
    }

    let mode = args::parse(std::env::args().skip(1));

    let result = match mode {
        ScrArgs::Fullscreen => run_fullscreen(),
        ScrArgs::Preview { parent_hwnd } => preview::run(parent_hwnd),
        // `/c`, không tham số hoặc tham số lạ đều mở hộp thoại hướng dẫn.
        ScrArgs::Configure | ScrArgs::Unknown => {
            run_configure();
            Ok(())
        }
    };

    if let Err(error) = result {
        eprintln!("AuraFlipClock: {error}");
        report_error(&error);
        exit(1);
    }
}