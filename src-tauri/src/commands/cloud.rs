use aura_win32::theme::{rgb_to_abgr, set_accent_color, set_app_theme, AppTheme};
use aura_win32::wallpaper::set_wallpaper;
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::collections::HashMap;
use std::path::{Path, PathBuf};
use std::result::Result as StdResult;
use std::sync::Arc;
use std::time::{Duration, SystemTime};
use tauri::{AppHandle, Emitter, State, WebviewWindow};
use tokio::io::AsyncWriteExt;
use tokio::sync::broadcast;
use tokio_stream::StreamExt;

use crate::commands::catalog::{copy_to_active, parse_hex, resolve_library_dir};
use crate::commands::mutation;
use crate::commands::store::license::{effective_tier, LicenseTier};

/// Metadata một file trong cache.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CacheEntry {
    pub object_key: String,
    pub local_path: String,
    pub size: u64,
    pub sha256: String,
    pub cached_at: String,
}

/// Trạng thái cache toàn cục.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CacheStatus {
    pub total_size_mb: f64,
    pub entry_count: u32,
    pub max_cache_size_mb: u64,
    pub entries: Vec<CacheEntry>,
}

/// Sự kiện tiến độ tải (đẩy lên React UI qua Tauri event).
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DownloadProgress {
    pub object_key: String,
    pub downloaded: u64,
    pub total: u64,
    pub percent: f32,
}

/// Client tải từ Cloudflare R2 với streaming + SHA-256 verify + LRU cache.
pub struct R2Client {
    pub endpoint: String,
    pub bucket: String,
    pub public_base_url: Option<String>,
    pub cache_dir: PathBuf,
    pub max_cache_size_mb: u64,
    progress_tx: broadcast::Sender<DownloadProgress>,
}

/// Trạng thái cấu hình R2 hiển thị cho UI.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct R2ConfigStatus {
    pub configured: bool,
    pub endpoint: String,
    pub bucket: String,
    pub public_base_url: Option<String>,
    pub config_path: String,
    pub cache_dir: String,
    pub max_cache_size_mb: u64,
    pub message: String,
}

#[derive(Debug, Default, Deserialize)]
struct R2FileConfig {
    endpoint: Option<String>,
    bucket: Option<String>,
    public_base_url: Option<String>,
    max_cache_size_mb: Option<u64>,
}

fn cache_dir() -> PathBuf {
    let local_app_data = std::env::var("LOCALAPPDATA")
        .unwrap_or_else(|_| std::env::temp_dir().to_string_lossy().to_string());
    Path::new(&local_app_data).join("AuraDesk").join("Cache")
}

fn config_path() -> PathBuf {
    let app_data = std::env::var("APPDATA")
        .unwrap_or_else(|_| std::env::temp_dir().to_string_lossy().to_string());
    Path::new(&app_data).join("AuraDesk").join("r2.json")
}

/// Chuẩn hóa object key từ R2/manifest. Chặn `..`, đường dẫn tuyệt đối,
/// ổ đĩa Windows và ký tự điều khiển để không thể thoát khỏi thư mục cache.
fn normalize_remote_key(object_key: &str) -> StdResult<String, String> {
    let raw = object_key.trim().replace('\\', "/");
    let trimmed = raw.trim_start_matches('/');
    if trimmed.is_empty() {
        return Err("Object key rỗng".to_string());
    }

    let mut parts = Vec::new();
    for part in trimmed.split('/') {
        if part.is_empty() || part == "." {
            continue;
        }
        if part == ".." {
            return Err(format!("Object key chứa '..' không hợp lệ: {}", object_key));
        }
        if part.contains(':') || part.contains('\0') || part.chars().any(|c| c.is_control()) {
            return Err(format!(
                "Object key chứa ký tự không hợp lệ: {}",
                object_key
            ));
        }
        parts.push(part);
    }

    if parts.is_empty() {
        return Err("Object key không có tên tệp hợp lệ".to_string());
    }
    Ok(parts.join("/"))
}

fn cache_key_name(remote_key: &str) -> String {
    remote_key.replace('/', "__")
}

/// Ghép đường dẫn tương đối vào thư mục thư viện (`.../library`) mà không bị nhân đôi `library/library/...`
/// và không cho phép thoát ra ngoài.
fn safe_library_join(base: &Path, relative: &str) -> StdResult<PathBuf, String> {
    let normalized = normalize_remote_key(relative)?;
    let stripped = normalized.strip_prefix("library/").unwrap_or(&normalized);
    let mut path = base.to_path_buf();
    for part in stripped.split('/') {
        if !part.is_empty() {
            path.push(part);
        }
    }
    Ok(path)
}

fn ensure_theme_allowed(tier: LicenseTier, theme: &ThemeEntry) -> StdResult<(), String> {
    if tier.allows(&theme.tier_required) {
        Ok(())
    } else {
        Err(format!(
            "Theme '{}' cần gói {} (hiện tại: {}). Mua bản Pro trong Microsoft Store để mở khóa.",
            theme.name,
            theme.tier_required,
            tier.label()
        ))
    }
}

fn load_file_config() -> R2FileConfig {
    std::fs::read_to_string(config_path())
        .ok()
        .and_then(|json| serde_json::from_str(&json).ok())
        .unwrap_or_default()
}

fn non_empty(value: Option<String>) -> Option<String> {
    value
        .map(|value| value.trim().to_string())
        .filter(|value| !value.is_empty())
}

fn env_or_file(name: &str, fallback: Option<String>) -> Option<String> {
    non_empty(std::env::var(name).ok()).or(fallback)
}

impl R2Client {
    pub fn new(
        endpoint: &str,
        bucket: &str,
        public_base_url: Option<String>,
        cache_dir: &Path,
        max_cache_size_mb: u64,
    ) -> StdResult<Self, String> {
        std::fs::create_dir_all(cache_dir).map_err(|e| e.to_string())?;
        let (tx, _) = broadcast::channel(32);
        Ok(Self {
            endpoint: endpoint.trim_end_matches('/').to_string(),
            bucket: bucket.trim().to_string(),
            public_base_url: non_empty(public_base_url)
                .map(|url| url.trim_end_matches('/').to_string()),
            cache_dir: cache_dir.to_path_buf(),
            max_cache_size_mb,
            progress_tx: tx,
        })
    }

    pub fn from_env() -> StdResult<Self, String> {
        let file = load_file_config();
        let endpoint = env_or_file("AURADESK_R2_ENDPOINT", file.endpoint).unwrap_or_default();
        let bucket = env_or_file("AURADESK_R2_BUCKET", file.bucket).unwrap_or_default();
        let public_base_url = env_or_file("AURADESK_R2_PUBLIC_URL", file.public_base_url);
        let max_cache_size_mb = non_empty(std::env::var("AURADESK_R2_CACHE_MB").ok())
            .and_then(|value| value.parse().ok())
            .or(file.max_cache_size_mb)
            .unwrap_or(5120);

        if public_base_url.is_none() && (endpoint.is_empty() || bucket.is_empty()) {
            return Err(format!(
                "Cloudflare R2 chưa được cấu hình. Đặt AURADESK_R2_ENDPOINT + AURADESK_R2_BUCKET, \
                 hoặc AURADESK_R2_PUBLIC_URL, hoặc tạo file {}.",
                config_path().display()
            ));
        }

        Self::new(
            &endpoint,
            &bucket,
            public_base_url,
            &cache_dir(),
            max_cache_size_mb,
        )
    }

    pub fn config_status() -> R2ConfigStatus {
        let file = load_file_config();
        let endpoint = env_or_file("AURADESK_R2_ENDPOINT", file.endpoint).unwrap_or_default();
        let bucket = env_or_file("AURADESK_R2_BUCKET", file.bucket).unwrap_or_default();
        let public_base_url = env_or_file("AURADESK_R2_PUBLIC_URL", file.public_base_url);
        let max_cache_size_mb = non_empty(std::env::var("AURADESK_R2_CACHE_MB").ok())
            .and_then(|value| value.parse().ok())
            .or(file.max_cache_size_mb)
            .unwrap_or(5120);

        let configured = public_base_url.is_some() || (!endpoint.is_empty() && !bucket.is_empty());
        let message = if configured {
            "R2 đã được cấu hình. Theme pack sẵn sàng tải và lưu vào bộ nhớ đệm (Cache).".to_string()
        } else {
            format!(
                "Chưa cấu hình R2. Đặt AURADESK_R2_ENDPOINT + AURADESK_R2_BUCKET \
                 (hoặc AURADESK_R2_PUBLIC_URL), hay tạo {}.",
                config_path().display()
            )
        };

        R2ConfigStatus {
            configured,
            endpoint,
            bucket,
            public_base_url,
            config_path: config_path().to_string_lossy().to_string(),
            cache_dir: cache_dir().to_string_lossy().to_string(),
            max_cache_size_mb,
            message,
        }
    }

    pub fn subscribe_progress(&self) -> broadcast::Receiver<DownloadProgress> {
        self.progress_tx.subscribe()
    }

    pub async fn download_to_cache(
        &self,
        object_key: &str,
        expected_sha256: Option<&str>,
    ) -> StdResult<PathBuf, String> {
        const MAX_CLOUD_ASSET_BYTES: u64 = 100 * 1024 * 1024; // 100 MB safety cap

        let object_key = normalize_remote_key(object_key)?;
        let url = match &self.public_base_url {
            Some(base) => format!("{}/{}", base, object_key),
            None => format!("{}/{}/{}", self.endpoint, self.bucket, object_key),
        };
        if !url.starts_with("https://") {
            return Err("Vì lý do bảo mật, Cloudflare R2 endpoint/public URL phải dùng HTTPS (https://)".to_string());
        }
        let client = reqwest::Client::builder()
            .timeout(Duration::from_secs(30))
            .build()
            .map_err(|e| e.to_string())?;

        let resp = client
            .get(&url)
            .send()
            .await
            .map_err(|e| format!("Lỗi kết nối R2 GET ({}): {}", url, e))?;

        if !resp.status().is_success() {
            return Err(format!(
                "R2 trả về mã lỗi HTTP {} cho {}",
                resp.status(),
                url
            ));
        }

        let total = resp.content_length().unwrap_or(0);
        if total > MAX_CLOUD_ASSET_BYTES {
            return Err("Tệp trên R2 vượt quá giới hạn dung lượng 100MB".to_string());
        }
        let mut downloaded: u64 = 0;
        let mut hasher = Sha256::new();

        let safe_key = cache_key_name(&object_key);
        let dest = self.cache_dir.join(&safe_key);
        if dest.parent() != Some(self.cache_dir.as_path()) {
            return Err("Đường dẫn cache không hợp lệ".to_string());
        }
        if let Some(parent) = dest.parent() {
            tokio::fs::create_dir_all(parent)
                .await
                .map_err(|e| e.to_string())?;
        }

        let mut file = tokio::fs::File::create(&dest)
            .await
            .map_err(|e| e.to_string())?;
        let mut stream = resp.bytes_stream();

        while let Some(chunk) = stream.next().await {
            let chunk = chunk.map_err(|e| format!("Stream error: {}", e))?;
            downloaded = downloaded.saturating_add(chunk.len() as u64);
            if downloaded > MAX_CLOUD_ASSET_BYTES {
                drop(file);
                let _ = tokio::fs::remove_file(&dest).await;
                return Err("Tệp tải về vượt quá giới hạn dung lượng 100MB".to_string());
            }
            hasher.update(&chunk);
            file.write_all(&chunk).await.map_err(|e| e.to_string())?;

            let percent = if total > 0 {
                ((downloaded as f64 / total as f64) * 100.0).min(100.0)
            } else {
                0.0
            };
            let _ = self.progress_tx.send(DownloadProgress {
                object_key: object_key.clone(),
                downloaded,
                total,
                percent: percent as f32,
            });
        }

        file.flush().await.map_err(|e| e.to_string())?;
        drop(file);

        let hash = format!("{:x}", hasher.finalize());
        if let Some(expected) = expected_sha256 {
            if !expected.is_empty() && !hash.eq_ignore_ascii_case(expected) {
                let _ = tokio::fs::remove_file(&dest).await;
                return Err(format!(
                    "Lệch mã SHA-256 cho {}: kỳ vọng {}, thực tế {}",
                    object_key, expected, hash
                ));
            }
        }

        // Gửi sự kiện 100% hoàn tất
        let _ = self.progress_tx.send(DownloadProgress {
            object_key: object_key.clone(),
            downloaded,
            total: total.max(downloaded),
            percent: 100.0,
        });

        let cache_dir_clone = self.cache_dir.clone();
        let max_mb = self.max_cache_size_mb;
        let _ = tokio::task::spawn_blocking(move || enforce_cache_quota_at(&cache_dir_clone, max_mb))
            .await;

        Ok(dest)
    }

    #[allow(dead_code)]
    pub fn cache_status(&self) -> StdResult<CacheStatus, String> {
        cache_status_at(&self.cache_dir, self.max_cache_size_mb)
    }

    #[allow(dead_code)]
    fn enforce_cache_quota(&self) -> StdResult<(), String> {
        enforce_cache_quota_at(&self.cache_dir, self.max_cache_size_mb)
    }
}

/// Dọn dần các tệp cũ nhất (LRU theo thời gian sửa đổi) cho tới khi tổng dung lượng <= `max_cache_size_mb`.
/// Khắc phục lỗi cũ không trừ dung lượng đã xóa khiến toàn bộ cache bị xóa sạch.
fn enforce_cache_quota_at(cache_dir: &Path, max_cache_size_mb: u64) -> StdResult<(), String> {
    let status = cache_status_at(cache_dir, max_cache_size_mb)?;
    let max_bytes = max_cache_size_mb.saturating_mul(1024 * 1024);
    let mut current_bytes: u64 = status.entries.iter().map(|e| e.size).sum();

    if current_bytes <= max_bytes {
        return Ok(());
    }

    // `entries` đã được sắp xếp mới nhất -> cũ nhất, nên duyệt `.rev()` sẽ xóa tệp cũ nhất trước
    for entry in status.entries.iter().rev() {
        if current_bytes <= max_bytes {
            break;
        }
        if std::fs::remove_file(&entry.local_path).is_ok() {
            current_bytes = current_bytes.saturating_sub(entry.size);
        }
    }
    Ok(())
}

/// Đọc trạng thái cache bao gồm danh sách tệp.
fn cache_status_at(cache_dir: &Path, max_cache_size_mb: u64) -> StdResult<CacheStatus, String> {
    let mut entries: Vec<CacheEntry> = Vec::new();
    let mut total_size: u64 = 0;

    if cache_dir.exists() {
        for entry in std::fs::read_dir(cache_dir).map_err(|e| e.to_string())? {
            let entry = entry.map_err(|e| e.to_string())?;
            let path = entry.path();
            if path.is_file() {
                let filename = path
                    .file_name()
                    .unwrap_or_default()
                    .to_string_lossy()
                    .to_string();
                if filename == "manifest.json" {
                    continue;
                }
                let metadata = entry.metadata().map_err(|e| e.to_string())?;
                let size = metadata.len();
                total_size += size;

                let modified_time = metadata.modified().unwrap_or(SystemTime::now());
                let millis = modified_time
                    .duration_since(SystemTime::UNIX_EPOCH)
                    .unwrap_or_default()
                    .as_millis();

                entries.push(CacheEntry {
                    object_key: filename.replace("__", "/"),
                    local_path: path.to_string_lossy().to_string(),
                    size,
                    sha256: String::new(),
                    cached_at: millis.to_string(),
                });
            }
        }
    }

    // Sắp xếp theo mili-giây giảm dần (mới nhất trước) để tránh trùng timestamp trong cùng 1 giây
    entries.sort_by(|a, b| {
        let a_ts = a.cached_at.parse::<u128>().unwrap_or(0);
        let b_ts = b.cached_at.parse::<u128>().unwrap_or(0);
        b_ts.cmp(&a_ts)
    });

    Ok(CacheStatus {
        total_size_mb: total_size as f64 / (1024.0 * 1024.0),
        entry_count: entries.len() as u32,
        max_cache_size_mb,
        entries,
    })
}

// ===== Schema Theme Manifest =====

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ThemeFile {
    pub kind: String,
    pub path: String,
    pub size: u64,
    pub sha256: String,
    pub mime: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ThemeEntry {
    pub id: String,
    pub name: String,
    pub author: String,
    pub version: String,
    pub r#type: String,
    pub preview_url: String,
    pub mode: Option<String>,
    pub accent: Option<String>,
    pub category: Option<String>,
    pub category_title: Option<String>,
    pub files: Vec<ThemeFile>,
    pub tier_required: String,
    pub price_cents: u32,
    pub currency: String,
    pub is_downloaded: bool,
    #[serde(default)]
    pub is_locked: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ThemeManifest {
    pub version: u32,
    pub generated_at: String,
    pub themes: Vec<ThemeEntry>,
}

fn sha256_file(path: &Path) -> String {
    match std::fs::read(path) {
        Ok(bytes) => format!("{:x}", Sha256::digest(&bytes)),
        Err(_) => String::new(),
    }
}

fn generate_seed_manifest(app: &AppHandle) -> ThemeManifest {
    let lib_dir = resolve_library_dir(app);
    let catalog_path = lib_dir.join("catalog.json");
    let mut themes = Vec::new();

    if let Ok(content) = std::fs::read_to_string(&catalog_path) {
        if let Ok(manifest) = serde_json::from_str::<serde_json::Value>(&content) {
            if let Some(collections) = manifest.get("collections").and_then(|c| c.as_array()) {
                for col in collections {
                    let id = col
                        .get("id")
                        .and_then(|v| v.as_str())
                        .unwrap_or("")
                        .to_string();
                    let name = col
                        .get("name")
                        .and_then(|v| v.as_str())
                        .unwrap_or("")
                        .to_string();
                    let subtitle = col.get("subtitle").and_then(|v| v.as_str()).unwrap_or("");
                    let display_name = if subtitle.is_empty() {
                        name.clone()
                    } else {
                        format!("{} — {}", name, subtitle)
                    };
                    let mode = col
                        .get("mode")
                        .and_then(|v| v.as_str())
                        .unwrap_or("dark")
                        .to_string();
                    let accent = col
                        .get("color")
                        .or_else(|| col.get("accent"))
                        .and_then(|v| v.as_str())
                        .unwrap_or("#0078D7")
                        .to_string();
                    let category = col
                        .get("category")
                        .and_then(|v| v.as_str())
                        .map(|s| s.to_string());
                    let category_title = col
                        .get("category_title")
                        .and_then(|v| v.as_str())
                        .map(|s| s.to_string());

                    let wp_id = col.get("wallpaper").and_then(|v| v.as_str()).unwrap_or("");
                    let wp_filename = format!("{}.jpg", wp_id);

                    let wp_path = lib_dir.join("wallpapers").join(&wp_filename);
                    let wp_size = wp_path.metadata().map(|m| m.len()).unwrap_or(1024 * 500);

                    let preview_url = col
                        .get("preview")
                        .and_then(|v| v.as_str())
                        .map(|p| format!("library/{}", p.trim_start_matches('/')))
                        .unwrap_or_else(|| format!("library/previews/{}.jpg", wp_id));

                    let files = vec![ThemeFile {
                        kind: "wallpaper".to_string(),
                        path: format!("library/wallpapers/{}", wp_filename),
                        size: wp_size,
                        sha256: sha256_file(&wp_path),
                        mime: "image/jpeg".to_string(),
                    }];

                    let is_cloud = col
                        .get("tags")
                        .and_then(|t| t.as_array())
                        .map(|arr| {
                            arr.iter()
                                .any(|v| v.as_str().map(|s| s.eq_ignore_ascii_case("cloud")).unwrap_or(false))
                        })
                        .unwrap_or(false);
                    let tier_required = if is_cloud { "pro" } else { "free" };

                    themes.push(ThemeEntry {
                        id,
                        name: display_name,
                        author: "AuraDesk Cloud Library".to_string(),
                        version: "1.0.0".to_string(),
                        r#type: "collection".to_string(),
                        preview_url,
                        mode: Some(mode),
                        accent: Some(accent),
                        category,
                        category_title,
                        files,
                        tier_required: tier_required.to_string(),
                        price_cents: 0,
                        currency: "USD".to_string(),
                        is_downloaded: false,
                        is_locked: false,
                    });
                }
            }
        }
    }

    ThemeManifest {
        version: 2,
        generated_at: "2026-11-20T00:00:00Z".to_string(),
        themes,
    }
}

/// Áp đặt `tier_required` và danh sách tệp (`files`) chuẩn từ `catalog.json` đóng gói
/// để không thể sửa `%LOCALAPPDATA%\AuraDesk\Cache\manifest.json` nhằm bẻ khóa Pro hoặc tráo tệp.
fn apply_authoritative_tiers(app: &AppHandle, manifest: &mut ThemeManifest) {
    let seed = generate_seed_manifest(app);
    let seed_map: HashMap<String, (String, Vec<ThemeFile>)> = seed
        .themes
        .into_iter()
        .map(|t| (t.id, (t.tier_required, t.files)))
        .collect();

    for theme in &mut manifest.themes {
        if let Some((auth_tier, auth_files)) = seed_map.get(&theme.id) {
            theme.tier_required = auth_tier.clone();
            theme.files = auth_files.clone();
        } else {
            // Theme mới từ R2 không nằm trong gói cơ bản luôn yêu cầu Pro
            theme.tier_required = "pro".to_string();
        }
    }
}

fn ensure_manifest(app: &AppHandle) -> ThemeManifest {
    let manifest_path = cache_dir().join("manifest.json");
    if manifest_path.exists() {
        if let Ok(json) = std::fs::read_to_string(&manifest_path) {
            if let Ok(mut manifest) = serde_json::from_str::<ThemeManifest>(&json) {
                if manifest.themes.len() >= 30 {
                    apply_authoritative_tiers(app, &mut manifest);
                    return manifest;
                }
            }
        }
    }

    let manifest = generate_seed_manifest(app);
    let _ = std::fs::create_dir_all(cache_dir());
    if let Ok(json) = serde_json::to_string_pretty(&manifest) {
        let _ = std::fs::write(&manifest_path, json);
    }
    manifest
}

async fn current_tier(state: &crate::state::AppState) -> LicenseTier {
    let cache = state.license_cache.lock().await;
    effective_tier(&cache)
}

async fn get_or_init_r2_client(state: &crate::state::AppState) -> StdResult<Arc<R2Client>, String> {
    let mut client_lock = state.r2_client.lock().await;
    if let Some(client) = client_lock.as_ref() {
        return Ok(Arc::clone(client));
    }
    let created = Arc::new(R2Client::from_env()?);
    *client_lock = Some(Arc::clone(&created));
    Ok(created)
}

// ===== Tauri Commands =====

#[derive(Debug, Serialize, Deserialize)]
pub struct CacheStatusResponse {
    pub total_size_mb: f64,
    pub entry_count: u32,
    pub max_cache_size_mb: u64,
    pub entries: Vec<CacheEntry>,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct DownloadRequest {
    pub object_key: String,
    pub expected_sha256: Option<String>,
}

/// Trả về cấu hình R2 hiện tại.
#[tauri::command]
pub async fn cloud_get_status() -> StdResult<R2ConfigStatus, String> {
    Ok(R2Client::config_status())
}

/// Xem trạng thái cache local chi tiết (%LocalAppData%\AuraDesk\Cache).
#[tauri::command]
pub async fn cloud_cache_status() -> StdResult<CacheStatusResponse, String> {
    tokio::task::spawn_blocking(|| {
        let config = R2Client::config_status();
        let status = cache_status_at(&cache_dir(), config.max_cache_size_mb)?;
        Ok(CacheStatusResponse {
            total_size_mb: status.total_size_mb,
            entry_count: status.entry_count,
            max_cache_size_mb: status.max_cache_size_mb,
            entries: status.entries,
        })
    })
    .await
    .map_err(|e| format!("Lỗi đọc trạng thái cache: {}", e))?
}

/// Xóa toàn bộ file trong thư mục Cache.
#[tauri::command]
pub async fn cloud_clear_cache(window: WebviewWindow) -> StdResult<CacheStatusResponse, String> {
    mutation::require_main_window(&window)?;
    tokio::task::spawn_blocking(|| -> StdResult<(), String> {
        let dir = cache_dir();
        if dir.exists() {
            for entry in std::fs::read_dir(&dir).map_err(|e| e.to_string())? {
                let entry = entry.map_err(|e| e.to_string())?;
                let path = entry.path();
                if path.is_file()
                    && path.file_name().and_then(|n| n.to_str()) != Some("manifest.json")
                {
                    let _ = std::fs::remove_file(&path);
                }
            }
        }
        Ok(())
    })
    .await
    .map_err(|e| format!("Lỗi xóa cache: {}", e))??;
    cloud_cache_status().await
}

/// Xóa một tệp cụ thể khỏi cache.
#[tauri::command]
pub async fn cloud_delete_cache_entry(
    window: WebviewWindow,
    object_key: String,
) -> StdResult<CacheStatusResponse, String> {
    mutation::require_main_window(&window)?;
    let normalized = normalize_remote_key(&object_key)?;
    tokio::task::spawn_blocking(move || {
        let dir = cache_dir();
        let target = dir.join(cache_key_name(&normalized));
        if target.parent() == Some(dir.as_path()) && target.exists() && target.is_file() {
            let _ = std::fs::remove_file(&target);
        }
    })
    .await
    .map_err(|e| format!("Lỗi xóa mục cache: {}", e))?;
    cloud_cache_status().await
}

/// Mở thư mục Cache trong Windows File Explorer.
#[tauri::command]
pub async fn cloud_open_cache_dir(window: WebviewWindow) -> StdResult<(), String> {
    mutation::require_main_window(&window)?;
    let dir = cache_dir();
    tokio::fs::create_dir_all(&dir)
        .await
        .map_err(|e| e.to_string())?;
    std::process::Command::new("explorer")
        .arg(&dir)
        .spawn()
        .map_err(|e| format!("Không mở được Explorer: {}", e))?;
    Ok(())
}

/// Tải object từ R2 về cache local với streaming + SHA-256 verify.
/// Chỉ cho phép tải các key tồn tại trong manifest hợp lệ và được phép theo hạng bản quyền.
#[tauri::command]
pub async fn cloud_download(
    window: WebviewWindow,
    app: tauri::AppHandle,
    state: State<'_, crate::state::AppState>,
    req: DownloadRequest,
) -> StdResult<PathBuf, String> {
    mutation::require_main_window(&window)?;
    let normalized_key = normalize_remote_key(&req.object_key)?;
    let app_clone = app.clone();
    let manifest = tokio::task::spawn_blocking(move || ensure_manifest(&app_clone))
        .await
        .map_err(|e| format!("Lỗi đọc manifest: {}", e))?;

    // Chỉ cho phép tải object_key có khai báo trong manifest (chặn tải tự do key R2 bất kỳ)
    let (matched_theme, matched_file) = manifest
        .themes
        .iter()
        .find_map(|t| {
            t.files
                .iter()
                .find(|f| {
                    normalize_remote_key(&f.path).ok().as_deref() == Some(normalized_key.as_str())
                })
                .map(|f| (t, f))
        })
        .ok_or_else(|| {
            format!(
                "Tài nguyên '{}' không tồn tại trong manifest hợp lệ",
                normalized_key
            )
        })?;

    let tier = current_tier(state.inner()).await;
    ensure_theme_allowed(tier, matched_theme)?;

    // Luôn ưu tiên SHA-256 từ manifest chuẩn thay vì tin `req.expected_sha256` từ IPC
    let authoritative_sha256 = if !matched_file.sha256.trim().is_empty() {
        Some(matched_file.sha256.as_str())
    } else {
        req.expected_sha256.as_deref()
    };

    // Clone Arc<R2Client> và nhả khóa Mutex NGAY trước khi tải mạng
    let client = get_or_init_r2_client(state.inner()).await?;

    let mut rx = client.subscribe_progress();
    let app_handle = app.clone();
    let target_key = normalized_key.clone();

    let progress_task = tokio::spawn(async move {
        while let Ok(progress) = rx.recv().await {
            if progress.object_key == target_key {
                let _ = app_handle.emit("download-progress", &progress);
                if progress.percent >= 100.0 {
                    break;
                }
            }
        }
    });

    let download_res = client
        .download_to_cache(&normalized_key, authoritative_sha256)
        .await;

    // Đảm bảo dọn task nghe tiến trình ngay cả khi tải lỗi hoặc server thiếu Content-Length
    progress_task.abort();

    download_res
}

/// Tải trọn bộ tất cả các tệp của một theme từ R2.
#[tauri::command]
pub async fn cloud_download_theme(
    window: WebviewWindow,
    theme_id: String,
    app: tauri::AppHandle,
    state: State<'_, crate::state::AppState>,
) -> StdResult<Vec<String>, String> {
    mutation::require_main_window(&window)?;
    let app_clone = app.clone();
    let manifest = tokio::task::spawn_blocking(move || ensure_manifest(&app_clone))
        .await
        .map_err(|e| format!("Lỗi đọc manifest: {}", e))?;
    let theme = manifest
        .themes
        .iter()
        .find(|t| t.id == theme_id)
        .ok_or_else(|| format!("Theme {} không có trong manifest", theme_id))?;

    let tier = current_tier(state.inner()).await;
    ensure_theme_allowed(tier, theme)?;

    let mut downloaded_keys = Vec::new();
    for file in &theme.files {
        let req = DownloadRequest {
            object_key: file.path.clone(),
            expected_sha256: if file.sha256.is_empty() {
                None
            } else {
                Some(file.sha256.clone())
            },
        };
        cloud_download(window.clone(), app.clone(), state.clone(), req).await?;
        downloaded_keys.push(file.path.clone());
    }

    Ok(downloaded_keys)
}

/// Liệt kê các theme trên Cloud và trạng thái đã tải về Cache hay chưa.
#[tauri::command]
pub async fn cloud_list_themes(
    app: tauri::AppHandle,
    state: State<'_, crate::state::AppState>,
) -> StdResult<Vec<ThemeEntry>, String> {
    let tier = current_tier(state.inner()).await;
    let app_clone = app.clone();
    tokio::task::spawn_blocking(move || {
        let mut manifest = ensure_manifest(&app_clone);
        let cache = cache_dir();
        let lib_dir = resolve_library_dir(&app_clone);

        for theme in &mut manifest.themes {
            let all_files_cached = !theme.files.is_empty()
                && theme.files.iter().all(|f| {
                    let cache_name = normalize_remote_key(&f.path)
                        .map(|key| cache_key_name(&key))
                        .unwrap_or_default();
                    let local_path = safe_library_join(&lib_dir, &f.path).ok();
                    cache.join(&cache_name).exists()
                        || local_path.map(|p| p.exists()).unwrap_or(false)
                });
            theme.is_downloaded = all_files_cached;
            theme.is_locked = !tier.allows(&theme.tier_required);
        }

        Ok(manifest.themes)
    })
    .await
    .map_err(|e| format!("Lỗi nạp danh sách theme cloud: {}", e))?
}

/// Tải lại file `theme_manifest.json` từ Cloudflare R2 bucket.
#[tauri::command]
pub async fn cloud_fetch_manifest(
    window: WebviewWindow,
    app: tauri::AppHandle,
    state: State<'_, crate::state::AppState>,
) -> StdResult<ThemeManifest, String> {
    mutation::require_main_window(&window)?;
    let client = get_or_init_r2_client(state.inner()).await?;

    let url = match &client.public_base_url {
        Some(base) => format!("{}/theme_manifest.json", base),
        None => format!("{}/{}/theme_manifest.json", client.endpoint, client.bucket),
    };
    if !url.starts_with("https://") {
        return Err("Vì lý do bảo mật, địa chỉ R2 manifest phải dùng HTTPS (https://)".to_string());
    }

    let req_client = reqwest::Client::builder()
        .timeout(Duration::from_secs(10))
        .build()
        .map_err(|e| e.to_string())?;

    let resp = req_client
        .get(&url)
        .send()
        .await
        .map_err(|e| format!("Không thể kết nối tới R2: {}", e))?;

    if !resp.status().is_success() {
        return Err(format!("R2 trả về mã lỗi HTTP {}: {}", resp.status(), url));
    }

    const MAX_MANIFEST_BYTES: usize = 5 * 1024 * 1024;
    if let Some(cl) = resp.content_length() {
        if cl as usize > MAX_MANIFEST_BYTES {
            return Err("Tệp theme_manifest.json vượt quá giới hạn an toàn 5MB".to_string());
        }
    }
    let mut body = Vec::new();
    let mut stream = resp.bytes_stream();
    while let Some(chunk) = stream.next().await {
        let chunk = chunk.map_err(|e| format!("Lỗi đọc theme_manifest.json: {}", e))?;
        if body.len().saturating_add(chunk.len()) > MAX_MANIFEST_BYTES {
            return Err("Tệp theme_manifest.json vượt quá giới hạn an toàn 5MB".to_string());
        }
        body.extend_from_slice(&chunk);
    }

    let mut manifest: ThemeManifest = serde_json::from_slice(&body)
        .map_err(|e| format!("Lỗi phân tích theme_manifest.json từ R2: {}", e))?;

    let app_clone = app.clone();
    manifest = tokio::task::spawn_blocking(move || {
        apply_authoritative_tiers(&app_clone, &mut manifest);
        manifest
    })
    .await
    .map_err(|e| format!("Lỗi xác thực manifest: {}", e))?;

    let cache = cache_dir();
    tokio::fs::create_dir_all(&cache)
        .await
        .map_err(|e| e.to_string())?;
    let path = cache.join("manifest.json");
    let json = serde_json::to_string_pretty(&manifest).map_err(|e| e.to_string())?;
    tokio::fs::write(&path, json)
        .await
        .map_err(|e| e.to_string())?;

    Ok(manifest)
}

/// Áp dụng trực tiếp một theme đã tải trong Cache vào Windows thật.
#[tauri::command]
pub async fn cloud_apply_theme_from_cache(
    window: WebviewWindow,
    theme_id: String,
    app: tauri::AppHandle,
    state: State<'_, crate::state::AppState>,
) -> StdResult<Vec<String>, String> {
    mutation::require_main_window(&window)?;
    let app_clone = app.clone();
    let manifest = tokio::task::spawn_blocking(move || ensure_manifest(&app_clone))
        .await
        .map_err(|e| format!("Lỗi đọc manifest: {}", e))?;

    let theme = manifest
        .themes
        .into_iter()
        .find(|t| t.id == theme_id)
        .ok_or_else(|| format!("Theme {} không tồn tại trong manifest", theme_id))?;

    let tier = current_tier(state.inner()).await;
    ensure_theme_allowed(tier, &theme)?;

    let _guard = mutation::begin_apply_on(state.inner(), None).await?;
    let lib_dir = resolve_library_dir(&app);

    let result = tokio::task::spawn_blocking(move || -> StdResult<Vec<String>, String> {
        let cache = cache_dir();
        let mut applied_items = Vec::new();

        if let Some(mode) = &theme.mode {
            let app_theme = match mode.to_lowercase().as_str() {
                "light" => AppTheme::Light,
                _ => AppTheme::Dark,
            };
            set_app_theme(app_theme).map_err(|e| e.to_string())?;
            applied_items.push("theme".to_string());
        }

        if let Some(accent) = &theme.accent {
            if let Some((r, g, b)) = parse_hex(accent) {
                let abgr = rgb_to_abgr(r, g, b, 255);
                set_accent_color(abgr, 0).map_err(|e| e.to_string())?;
                applied_items.push("accent".to_string());
            }
        }

        if let Some(wp_file) = theme.files.iter().find(|f| f.kind == "wallpaper") {
            let normalized = normalize_remote_key(&wp_file.path)?;
            let cache_name = cache_key_name(&normalized);
            let cached_path = cache.join(&cache_name);
            let local_path = safe_library_join(&lib_dir, &wp_file.path)?;

            let src_path = if cached_path.exists() {
                cached_path
            } else if local_path.exists() {
                local_path
            } else {
                return Err(format!(
                    "Tệp hình nền {} chưa được tải về cache. Hãy bấm Tải về trước.",
                    wp_file.path
                ));
            };

            let file_name = Path::new(&normalized)
                .file_name()
                .ok_or_else(|| "Tên tệp hình nền không hợp lệ".to_string())?;
            let rel_dest = PathBuf::from("wallpapers").join(file_name);
            let dest = copy_to_active(&src_path, &rel_dest)?;
            set_wallpaper(&dest.to_string_lossy()).map_err(|e| e.to_string())?;
            applied_items.push("wallpaper".to_string());
        }

        Ok(applied_items)
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng theme đám mây: {}", e))?;

    match result {
        Ok(applied_items) => Ok(applied_items),
        Err(err) => {
            let rolled = mutation::rollback_last_on(state.inner()).await;
            Err(format!(
                "Lỗi khi áp dụng theme đám mây ({}): {}",
                mutation::rollback_status_suffix(rolled),
                err
            ))
        }
    }
}

/// Xuất toàn bộ gói theme mẫu kèm theme_manifest.json và mở thư mục để người dùng kéo thả lên Cloudflare R2 bucket.
#[tauri::command]
pub async fn cloud_export_upload_package(
    window: WebviewWindow,
    app: tauri::AppHandle,
) -> StdResult<String, String> {
    mutation::require_main_window(&window)?;
    let app_clone = app.clone();
    tokio::task::spawn_blocking(move || {
        let local = std::env::var("LOCALAPPDATA").unwrap_or_else(|_| ".".into());
        let pkg_dir = PathBuf::from(local)
            .join("AuraDesk")
            .join("R2_Upload_Package");
        std::fs::create_dir_all(&pkg_dir).map_err(|e| e.to_string())?;

        let lib_dir = resolve_library_dir(&app_clone);
        let library_dest = pkg_dir.join("library");
        let wp_dest = library_dest.join("wallpapers");
        std::fs::create_dir_all(&wp_dest).map_err(|e| e.to_string())?;
        let lib_wp = lib_dir.join("wallpapers");
        if lib_wp.exists() {
            for entry in std::fs::read_dir(&lib_wp).map_err(|e| e.to_string())? {
                let entry = entry.map_err(|e| e.to_string())?;
                if entry.path().is_file() {
                    let _ = std::fs::copy(entry.path(), wp_dest.join(entry.file_name()));
                }
            }
        }

        let preview_dest = library_dest.join("previews");
        std::fs::create_dir_all(&preview_dest).map_err(|e| e.to_string())?;
        let lib_preview = lib_dir.join("previews");
        if lib_preview.exists() {
            for entry in std::fs::read_dir(&lib_preview).map_err(|e| e.to_string())? {
                let entry = entry.map_err(|e| e.to_string())?;
                if entry.path().is_file() {
                    let _ = std::fs::copy(entry.path(), preview_dest.join(entry.file_name()));
                }
            }
        }

        let manifest = generate_seed_manifest(&app_clone);
        let manifest_json =
            serde_json::to_string_pretty(&manifest).map_err(|e| e.to_string())?;
        std::fs::write(pkg_dir.join("theme_manifest.json"), manifest_json)
            .map_err(|e| e.to_string())?;

        let readme = r#"HƯỚNG DẪN ĐƯA THEME LÊN CLOUDFLARE R2 BUCKET 'auradesk-themes'
======================================================================
1. Mở trang quản trị Cloudflare R2: https://dash.cloudflare.com/
2. Chọn bucket 'auradesk-themes' -> chuyển sang tab 'Objects'.
3. Kéo 'theme_manifest.json' và TOÀN BỘ thư mục 'library' trong thư mục này
   thả vào tab Objects của Cloudflare (giữ nguyên cấu trúc library/wallpapers/...).
4. Trên ứng dụng AuraDesk, bấm 'Đồng bộ từ R2'.
Toàn bộ theme đám mây sẽ sẵn sàng để tải về và áp dụng tức thì!
"#;
        std::fs::write(pkg_dir.join("README.txt"), readme).map_err(|e| e.to_string())?;

        let _ = std::process::Command::new("explorer").arg(&pkg_dir).spawn();

        Ok(pkg_dir.to_string_lossy().to_string())
    })
    .await
    .map_err(|e| format!("Lỗi xuất gói tải lên R2: {}", e))?
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn safe_library_join_strips_duplicate_library_prefix() {
        let base = Path::new(r"C:\AuraDesk\library");
        let joined = safe_library_join(base, "library/wallpapers/wp1.jpg").unwrap();
        assert_eq!(joined, base.join("wallpapers").join("wp1.jpg"));

        let joined2 = safe_library_join(base, "wallpapers/wp2.jpg").unwrap();
        assert_eq!(joined2, base.join("wallpapers").join("wp2.jpg"));

        assert!(safe_library_join(base, "../secret.txt").is_err());
    }

    #[test]
    fn enforce_cache_quota_only_evicts_excess_not_entire_cache() {
        let dir = std::env::temp_dir().join(format!(
            "auradesk_cache_quota_test_{}",
            std::process::id()
        ));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(&dir).unwrap();

        // Tạo 3 tệp, mỗi tệp 1 MB (tổng 3 MB), quota = 2 MB -> chỉ xóa 1 tệp cũ nhất, giữ lại 2 tệp!
        let one_mb = vec![0u8; 1024 * 1024];
        std::fs::write(dir.join("file_1.bin"), &one_mb).unwrap();
        std::thread::sleep(Duration::from_millis(20));
        std::fs::write(dir.join("file_2.bin"), &one_mb).unwrap();
        std::thread::sleep(Duration::from_millis(20));
        std::fs::write(dir.join("file_3.bin"), &one_mb).unwrap();

        enforce_cache_quota_at(&dir, 2).unwrap();

        let status = cache_status_at(&dir, 2).unwrap();
        assert_eq!(
            status.entry_count, 2,
            "Quota eviction must keep 2 files (2MB <= 2MB) instead of wiping all 3"
        );

        let _ = std::fs::remove_dir_all(&dir);
    }
}
