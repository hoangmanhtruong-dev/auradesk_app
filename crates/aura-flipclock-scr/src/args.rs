//! Parse các tham số dòng lệnh mà Windows Screen Saver truyền vào.
//!
//! Windows gọi `.scr` theo một trong các dạng:
//! - `AuraFlipClock.scr /s`
//! - `AuraFlipClock.scr /c`
//! - `AuraFlipClock.scr /p <HWND>` hoặc `/p:<HWND>`

/// Chế độ chạy của screen saver.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ScrArgs {
    /// Chạy toàn màn hình (`/s`).
    Fullscreen,
    /// Mở hộp thoại cấu hình (`/c`).
    Configure,
    /// Nhúng preview vào HWND của hộp thoại Screen Saver Settings (`/p`).
    Preview { parent_hwnd: isize },
    /// Không nhận diện được tham số.
    Unknown,
}

/// Parse danh sách tham số (không gồm tên chương trình).
pub fn parse<I, S>(args: I) -> ScrArgs
where
    I: IntoIterator<Item = S>,
    S: AsRef<str>,
{
    let mut args = args.into_iter().map(|arg| arg.as_ref().to_string());
    let Some(first) = args.next() else {
        return ScrArgs::Unknown;
    };

    let first = first.trim().to_ascii_lowercase();

    match first.as_str() {
        "/s" | "-s" => ScrArgs::Fullscreen,
        "/c" | "-c" => ScrArgs::Configure,
        _ => {
            if first.starts_with("/c:") || first.starts_with("-c:") {
                return ScrArgs::Configure;
            }

            let Some(rest) = first
                .strip_prefix("/p")
                .or_else(|| first.strip_prefix("-p"))
            else {
                return ScrArgs::Unknown;
            };

            let inline = rest.trim_start_matches(':').trim();
            let value = if inline.is_empty() {
                args.next()
            } else {
                Some(inline.to_string())
            };

            match value.and_then(|value| parse_hwnd(&value)) {
                Some(parent_hwnd) => ScrArgs::Preview { parent_hwnd },
                None => ScrArgs::Unknown,
            }
        }
    }
}

/// HWND có thể được truyền dạng thập phân (`123456`) hoặc hex (`0x1E240`).
/// Parse dưới dạng `usize` trước khi chuyển sang `isize` để không tràn với handle 64-bit lớn.
fn parse_hwnd(value: &str) -> Option<isize> {
    let value = value.trim();
    let parsed = if let Some(hex) = value
        .strip_prefix("0x")
        .or_else(|| value.strip_prefix("0X"))
    {
        usize::from_str_radix(hex, 16).ok()?
    } else {
        value.parse::<usize>().ok()?
    };
    if parsed == 0 {
        return None;
    }
    Some(parsed as isize)
}

#[cfg(test)]
mod tests {
    use super::{parse, ScrArgs};

    #[test]
    fn parses_fullscreen() {
        assert_eq!(parse(["/s"]), ScrArgs::Fullscreen);
        assert_eq!(parse(["/S"]), ScrArgs::Fullscreen);
    }

    #[test]
    fn parses_configure() {
        assert_eq!(parse(["/c"]), ScrArgs::Configure);
        assert_eq!(parse(["/c:1234"]), ScrArgs::Configure);
    }

    #[test]
    fn parses_preview_with_separate_argument() {
        assert_eq!(
            parse(["/p", "12345"]),
            ScrArgs::Preview { parent_hwnd: 12345 }
        );
    }

    #[test]
    fn parses_preview_with_colon() {
        assert_eq!(
            parse(["/p:12345"]),
            ScrArgs::Preview { parent_hwnd: 12345 }
        );
    }

    #[test]
    fn parses_preview_with_compact_argument() {
        assert_eq!(
            parse(["/p12345"]),
            ScrArgs::Preview { parent_hwnd: 12345 }
        );
    }

    #[test]
    fn parses_hex_preview_handle() {
        assert_eq!(
            parse(["/p:0x2A"]),
            ScrArgs::Preview { parent_hwnd: 42 }
        );
    }

    #[test]
    fn rejects_missing_or_invalid_preview_handle() {
        assert_eq!(parse(["/p"]), ScrArgs::Unknown);
        assert_eq!(parse(["/p", "not-a-handle"]), ScrArgs::Unknown);
    }

    #[test]
    fn rejects_unknown_and_empty() {
        assert_eq!(parse(Vec::<String>::new()), ScrArgs::Unknown);
        assert_eq!(parse(["/x"]), ScrArgs::Unknown);
    }
}