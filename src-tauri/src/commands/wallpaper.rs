use aura_win32::wallpaper::{get_wallpaper, set_wallpaper};
use aura_win32::{normalize_canonical_local_path, reject_unc_and_ads};
use serde::{Deserialize, Serialize};
use std::net::{IpAddr, SocketAddr};
use std::path::Path;
use std::time::{SystemTime, UNIX_EPOCH};
use tauri::{AppHandle, Manager, WebviewWindow};
use tokio_stream::StreamExt;
use url::Url;

use crate::commands::aurapack::detect_image_magic;
use crate::commands::catalog::shared_shell_assets_root;
use crate::commands::mutation;
use crate::state::AppStateHandle;

const MAX_WALLPAPER_DOWNLOAD_BYTES: usize = 50 * 1024 * 1024; // 50 MB
const MAX_REDIRECT_HOPS: usize = 3;

#[derive(Debug, Serialize, Deserialize)]
pub struct WallpaperResponse {
    pub path: String,
}

#[tauri::command]
pub async fn theme_set_wallpaper(
    window: WebviewWindow,
    path: String,
    state: AppStateHandle<'_>,
) -> Result<bool, String> {
    mutation::require_main_window(&window)?;
    reject_unc_and_ads(&path).map_err(|e| e.to_string())?;
    let raw = Path::new(path.trim());
    if !raw.exists() || !raw.is_file() {
        return Err("Tệp hình nền không tồn tại trên đĩa".to_string());
    }
    let canonical = raw
        .canonicalize()
        .map_err(|e| format!("Không chuẩn hóa được đường dẫn hình nền: {}", e))?;
    let safe_path = normalize_canonical_local_path(&canonical)
        .map_err(|e| e.to_string())?
        .to_string_lossy()
        .to_string();

    let _guard = mutation::begin_apply(&state).await?;
    let result = tokio::task::spawn_blocking(move || {
        set_wallpaper(&safe_path).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng đặt hình nền: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi đặt hình nền ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(true)
}

#[tauri::command]
pub fn wallpaper_get_current(app: AppHandle) -> Result<WallpaperResponse, String> {
    let path = get_wallpaper().map_err(|e| e.to_string())?;
    allow_preview_of(&app, &path);
    Ok(WallpaperResponse { path })
}

/// Cho phép WebView xem trước đúng một tệp ảnh (hình nền hiện tại có thể nằm ở bất kỳ đâu),
/// thay vì mở `asset://` cho toàn bộ ổ đĩa.
fn allow_preview_of(app: &AppHandle, path: &str) {
    let file = std::path::Path::new(path);
    let is_image = file
        .extension()
        .and_then(|e| e.to_str())
        .map(|e| matches!(e.to_ascii_lowercase().as_str(), "jpg" | "jpeg" | "png" | "webp" | "bmp"))
        .unwrap_or(false);
    if is_image && file.is_file() {
        if let Err(err) = app.asset_protocol_scope().allow_file(file) {
            tracing::warn!("Không cấp được quyền xem trước hình nền: {err}");
        }
    }
}

/// Mở cửa sổ chọn file ảnh của Windows và tự động áp dụng làm hình nền
#[tauri::command]
pub async fn wallpaper_pick_file(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> Result<Option<String>, String> {
    mutation::require_main_window(&window)?;
    let file = rfd::AsyncFileDialog::new()
        .add_filter(crate::commands::settings::l("Hình ảnh", "Images"), &["jpg", "jpeg", "png", "webp", "bmp"])
        .set_title(crate::commands::settings::l("Chọn hình nền desktop", "Choose a desktop wallpaper"))
        .pick_file()
        .await;

    if let Some(handle) = file {
        let path = handle.path().to_string_lossy().to_string();
        let _guard = mutation::begin_apply(&state).await?;
        let path_for_win32 = path.clone();
        let result = tokio::task::spawn_blocking(move || {
            set_wallpaper(&path_for_win32).map_err(|e| e.to_string())
        })
        .await
        .map_err(|e| format!("Lỗi luồng cài hình nền: {}", e))?;

        if let Err(err) = result {
            let rolled = mutation::rollback_last(&state).await;
            return Err(format!(
                "Lỗi khi cài hình nền ({}): {}",
                mutation::rollback_status_suffix(rolled),
                err
            ));
        }
        Ok(Some(path))
    } else {
        Ok(None)
    }
}

fn extract_image_url(raw: &str) -> String {
    let trimmed = raw.trim();
    // Bóc tách tham số imgurl= nếu người dùng copy link chuyển hướng từ Google Images hoặc Cốc Cốc
    if let Some(idx) = trimmed.find("imgurl=") {
        let after = &trimmed[idx + 7..];
        let end_idx = after.find('&').unwrap_or(after.len());
        let encoded_part = &after[..end_idx];
        if let Ok(decoded) = urlencoding::decode(encoded_part) {
            return decoded.into_owned();
        }
    }
    trimmed.to_string()
}

/// Kiểm tra địa chỉ IP có thuộc dải nội bộ, loopback, link-local (AWS/Azure metadata) hay đa hướng không.
fn is_forbidden_ip(ip: IpAddr) -> bool {
    match ip {
        IpAddr::V4(v4) => {
            let octets = v4.octets();
            v4.is_loopback()
                || v4.is_private()
                || v4.is_link_local()
                || v4.is_broadcast()
                || v4.is_documentation()
                || v4.is_unspecified()
                || v4.is_multicast()
                // CGNAT 100.64.0.0/10
                || (octets[0] == 100 && (octets[1] & 0b1100_0000) == 64)
                // Benchmark 198.18.0.0/15
                || (octets[0] == 198 && (octets[1] == 18 || octets[1] == 19))
        }
        IpAddr::V6(v6) => {
            if let Some(mapped) = v6.to_ipv4_mapped() {
                return is_forbidden_ip(IpAddr::V4(mapped));
            }
            let seg0 = v6.segments()[0];
            v6.is_loopback()
                || v6.is_unspecified()
                || v6.is_multicast()
                // Unique local fc00::/7
                || (seg0 & 0xfe00) == 0xfc00
                // Link-local fe80::/10
                || (seg0 & 0xffc0) == 0xfe80
        }
    }
}

/// Xác thực URL tải ảnh an toàn chống SSRF + chống DNS Rebinding:
/// - Chỉ cho phép HTTPS
/// - Chặn credentials nhúng trong URL
/// - Chặn localhost/tên miền nội bộ và mọi IP private/loopback/link-local sau khi phân giải DNS
/// - Trả về `(Url, host, SocketAddr)` đã kiểm định để ghim cứng địa chỉ kết nối cho reqwest.
async fn validate_public_https_url(raw_url: &str) -> Result<(Url, String, SocketAddr), String> {
    let parsed = Url::parse(raw_url).map_err(|e| format!("URL không hợp lệ: {}", e))?;
    if parsed.scheme() != "https" {
        return Err("Vì lý do bảo mật, chỉ hỗ trợ tải hình nền qua giao thức HTTPS (https://)".to_string());
    }
    if !parsed.username().is_empty() || parsed.password().is_some() {
        return Err("Không cho phép thông tin đăng nhập nhúng trong URL".to_string());
    }
    let host = parsed
        .host_str()
        .ok_or_else(|| "URL thiếu tên máy chủ".to_string())?
        .to_string();
    let host_lower = host.to_ascii_lowercase();
    if host_lower == "localhost"
        || host_lower.ends_with(".localhost")
        || host_lower.ends_with(".local")
        || host_lower.ends_with(".internal")
    {
        return Err("Không cho phép tải ảnh từ máy chủ nội bộ".to_string());
    }

    let port = parsed.port_or_known_default().unwrap_or(443);
    if let Ok(ip) = host.trim_matches(['[', ']']).parse::<IpAddr>() {
        if is_forbidden_ip(ip) {
            return Err("Bị chặn vì địa chỉ IP thuộc mạng nội bộ / loopback / metadata".to_string());
        }
        return Ok((parsed, host, SocketAddr::new(ip, port)));
    }

    let addrs = tokio::net::lookup_host((host.as_str(), port))
        .await
        .map_err(|e| format!("Không phân giải được tên miền '{}': {}", host, e))?;

    let mut pinned: Option<SocketAddr> = None;
    for addr in addrs {
        if is_forbidden_ip(addr.ip()) {
            return Err(format!(
                "Máy chủ '{}' trỏ tới địa chỉ IP nội bộ bị chặn vì an toàn SSRF",
                host
            ));
        }
        if pinned.is_none() {
            pinned = Some(addr);
        }
    }
    let pinned_addr = pinned
        .ok_or_else(|| format!("Không tìm thấy địa chỉ IP công khai cho '{}'", host))?;

    Ok((parsed, host, pinned_addr))
}

/// Tải ảnh từ Web (HTTPS công khai), kiểm tra SSRF + ghim DNS + streaming cap 50 MB + magic bytes,
/// lưu vào `%USERPROFILE%\.auradesk\wallpapers` (MSIX-safe) và áp dụng làm hình nền.
#[tauri::command]
pub async fn wallpaper_set_from_url(
    window: WebviewWindow,
    url: String,
    state: AppStateHandle<'_>,
) -> Result<String, String> {
    mutation::require_main_window(&window)?;
    let actual_url = extract_image_url(&url);
    let (mut current_url, mut current_host, mut current_addr) =
        validate_public_https_url(&actual_url).await?;

    let mut response = None;
    for hop in 0..=MAX_REDIRECT_HOPS {
        // Tắt auto-redirect và ghim địa chỉ IP đã kiểm định trên từng hop để chống DNS rebinding
        let client = reqwest::Client::builder()
            .user_agent("AuraDesk/1.0 (Windows Desktop Personalization)")
            .redirect(reqwest::redirect::Policy::none())
            .resolve(&current_host, current_addr)
            .timeout(std::time::Duration::from_secs(20))
            .build()
            .map_err(|e| format!("Không khởi tạo được bộ tải mạng: {}", e))?;

        let resp = client
            .get(current_url.as_str())
            .header("Accept", "image/webp,image/png,image/jpeg,image/bmp,*/*;q=0.5")
            .send()
            .await
            .map_err(|e| format!("Không thể kết nối đến máy chủ ảnh: {}", e))?;

        if resp.status().is_redirection() {
            if hop == MAX_REDIRECT_HOPS {
                return Err("Quá nhiều lần chuyển hướng HTTP khi tải hình nền".to_string());
            }
            let loc = resp
                .headers()
                .get(reqwest::header::LOCATION)
                .and_then(|v| v.to_str().ok())
                .ok_or_else(|| "Máy chủ chuyển hướng nhưng thiếu header Location".to_string())?;
            let next_url = current_url
                .join(loc)
                .map_err(|e| format!("URL chuyển hướng không hợp lệ: {}", e))?;
            let (u, h, a) = validate_public_https_url(next_url.as_str()).await?;
            current_url = u;
            current_host = h;
            current_addr = a;
            continue;
        }

        response = Some(resp);
        break;
    }

    let response = response.ok_or_else(|| "Không nhận được phản hồi từ máy chủ ảnh".to_string())?;
    if !response.status().is_success() {
        return Err(format!(
            "Máy chủ ảnh từ chối tải (Mã HTTP: {})",
            response.status()
        ));
    }

    if let Some(cl) = response.content_length() {
        if cl as usize > MAX_WALLPAPER_DOWNLOAD_BYTES {
            return Err("Kích thước tệp vượt quá giới hạn an toàn (tối đa 50MB)".to_string());
        }
    }

    // Đọc streaming với giới hạn cứng 50 MB (chống OOM khi server gửi chunked không có Content-Length)
    let mut bytes: Vec<u8> = Vec::new();
    let mut stream = response.bytes_stream();
    while let Some(chunk_res) = stream.next().await {
        let chunk = chunk_res.map_err(|e| format!("Lỗi khi đọc dữ liệu ảnh: {}", e))?;
        if bytes.len().saturating_add(chunk.len()) > MAX_WALLPAPER_DOWNLOAD_BYTES {
            return Err("Dữ liệu ảnh vượt quá giới hạn an toàn 50MB (đã hủy tải)".to_string());
        }
        bytes.extend_from_slice(&chunk);
    }

    if bytes.len() < 1024 {
        return Err("Tệp tải về quá nhỏ hoặc không phải hình ảnh hợp lệ".to_string());
    }

    // Chỉ chấp nhận định dạng ảnh khớp magic bytes thực tế (không fallback sang Content-Type dễ giả mạo)
    let ext = detect_image_magic(&bytes).ok_or_else(|| {
        "Tệp tải về không phải định dạng ảnh hợp lệ (chỉ chấp nhận JPG, PNG, WebP, BMP)".to_string()
    })?;

    // Lưu vào %USERPROFILE%\.auradesk\wallpapers để Windows ngoài MSIX đọc được ổn định
    let wallpaper_dir = shared_shell_assets_root()?.join("wallpapers");
    tokio::fs::create_dir_all(&wallpaper_dir)
        .await
        .map_err(|e| format!("Không tạo được thư mục lưu ảnh: {}", e))?;

    let timestamp = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default()
        .as_millis();
    let file_path = wallpaper_dir.join(format!("web_{}.{}", timestamp, ext));

    tokio::fs::write(&file_path, &bytes)
        .await
        .map_err(|e| format!("Không ghi được tệp ảnh vào đĩa: {}", e))?;

    let abs_path = file_path.to_string_lossy().to_string();
    let _guard = mutation::begin_apply(&state).await?;
    let path_for_win32 = abs_path.clone();
    let result = tokio::task::spawn_blocking(move || {
        set_wallpaper(&path_for_win32).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| format!("Lỗi luồng đặt hình nền: {}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Không áp dụng được hình nền vào Windows ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }

    Ok(abs_path)
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::net::{Ipv4Addr, Ipv6Addr};

    #[test]
    fn ssrf_blocks_private_loopback_and_metadata_ips() {
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(127, 0, 0, 1))));
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(10, 0, 0, 5))));
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(172, 16, 0, 1))));
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(192, 168, 1, 10))));
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(169, 254, 169, 254))));
        assert!(is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(100, 64, 0, 1))));
        assert!(is_forbidden_ip(IpAddr::V6(Ipv6Addr::LOCALHOST)));
        assert!(!is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(1, 1, 1, 1))));
        assert!(!is_forbidden_ip(IpAddr::V4(Ipv4Addr::new(8, 8, 8, 8))));
    }

    #[tokio::test]
    async fn rejects_http_and_localhost_urls() {
        assert!(validate_public_https_url("http://example.com/a.jpg").await.is_err());
        assert!(validate_public_https_url("https://localhost/a.jpg").await.is_err());
        assert!(validate_public_https_url("https://127.0.0.1/a.jpg").await.is_err());
        assert!(validate_public_https_url("https://169.254.169.254/latest/meta-data").await.is_err());
        assert!(validate_public_https_url("https://user:pass@example.com/a.jpg").await.is_err());
    }
}
