use aura_win32::theme::{build_accent_palette, rgb_to_abgr, set_accent_color};
use aura_win32::wallpaper::get_wallpaper;
use aura_win32::{normalize_canonical_local_path, reject_unc_and_ads};
use serde::{Deserialize, Serialize};
use std::path::Path;
use tauri::WebviewWindow;

use crate::commands::mutation;
use crate::state::AppStateHandle;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ChameleonPalette {
    pub dominant_hex: String,
    pub dominant_rgb: [u8; 3],
    pub dominant_abgr: u32,
    pub colors: Vec<String>,
    pub accent_palette_hex: Vec<String>,
    pub is_dark_image: bool,
    pub source_path: String,
}

pub fn hex_to_rgb(hex: &str) -> Option<(u8, u8, u8)> {
    aura_win32::parse_hex_rgb(hex)
}

pub fn rgb_to_hex(r: u8, g: u8, b: u8) -> String {
    format!("#{:02X}{:02X}{:02X}", r, g, b)
}

/// Thuật toán K-Means Color Quantization tối ưu hiệu năng cao
pub fn extract_palette_from_pixels(pixels: &[[u8; 3]], k: usize) -> (Option<[u8; 3]>, Vec<[u8; 3]>, bool) {
    if pixels.is_empty() {
        return (None, Vec::new(), false);
    }

    // Tính toán độ sáng trung bình toàn ảnh
    let mut total_luminance = 0.0;
    for &[r, g, b] in pixels {
        total_luminance += 0.299 * (r as f64) + 0.587 * (g as f64) + 0.114 * (b as f64);
    }
    let is_dark = (total_luminance / (pixels.len() as f64)) < 128.0;

    // Lọc bớt các điểm ảnh quá tối (<15) hoặc quá chói trắng (>245) để tìm màu nhấn đẹp
    let filtered_pixels: Vec<[u8; 3]> = pixels
        .iter()
        .copied()
        .filter(|&[r, g, b]| {
            let max = r.max(g).max(b);
            let min = r.min(g).min(b);
            // Giữ lại nếu không phải cực tối và không phải cực sáng
            max > 25 && min < 240
        })
        .collect();

    let sample_pool = if filtered_pixels.len() >= k * 5 {
        &filtered_pixels
    } else {
        pixels
    };

    let k = k.clamp(1, sample_pool.len());

    // Khởi tạo centroid bằng cách lấy mẫu cách đều
    let step = sample_pool.len() / k;
    let mut centroids: Vec<[f64; 3]> = (0..k)
        .map(|i| {
            let p = sample_pool[(i * step).min(sample_pool.len() - 1)];
            [p[0] as f64, p[1] as f64, p[2] as f64]
        })
        .collect();

    // 8 vòng lặp K-Means (đủ hội tụ với downsampled image mà chỉ mất vài ms)
    let iterations = 8;
    for _ in 0..iterations {
        let mut cluster_sums = vec![[0.0, 0.0, 0.0]; k];
        let mut cluster_counts = vec![0usize; k];

        for &[r, g, b] in sample_pool {
            let rf = r as f64;
            let gf = g as f64;
            let bf = b as f64;

            let mut best_dist = f64::MAX;
            let mut best_idx = 0;

            for (idx, c) in centroids.iter().enumerate() {
                let dr = rf - c[0];
                let dg = gf - c[1];
                let db = bf - c[2];
                let dist = dr * dr + dg * dg + db * db;
                if dist < best_dist {
                    best_dist = dist;
                    best_idx = idx;
                }
            }

            cluster_sums[best_idx][0] += rf;
            cluster_sums[best_idx][1] += gf;
            cluster_sums[best_idx][2] += bf;
            cluster_counts[best_idx] += 1;
        }

        for i in 0..k {
            if cluster_counts[i] > 0 {
                centroids[i][0] = cluster_sums[i][0] / cluster_counts[i] as f64;
                centroids[i][1] = cluster_sums[i][1] / cluster_counts[i] as f64;
                centroids[i][2] = cluster_sums[i][2] / cluster_counts[i] as f64;
            }
        }
    }

    // Đếm số lượng và tính điểm cho từng cluster (kết hợp độ phổ biến và độ bão hòa màu)
    let mut scored_clusters = Vec::new();
    for c in &centroids {
        let r = c[0].round().clamp(0.0, 255.0) as u8;
        let g = c[1].round().clamp(0.0, 255.0) as u8;
        let b = c[2].round().clamp(0.0, 255.0) as u8;

        let max = r.max(g).max(b) as f64;
        let min = r.min(g).min(b) as f64;
        let saturation = if max > 0.0 { (max - min) / max } else { 0.0 };

        // Ưu tiên các màu có độ bão hòa sắc độ để làm Accent Color đẹp trên Windows
        let vibrancy_score = 0.3 + 0.7 * saturation;
        scored_clusters.push(([r, g, b], vibrancy_score));
    }

    // Sắp xếp theo độ nổi bật
    scored_clusters.sort_by(|a, b| b.1.partial_cmp(&a.1).unwrap_or(std::cmp::Ordering::Equal));

    let dominant = scored_clusters.first().map(|(rgb, _)| *rgb);
    let palette_colors = scored_clusters.into_iter().map(|(rgb, _)| rgb).collect();

    (dominant, palette_colors, is_dark)
}

#[tauri::command]
pub async fn chameleon_extract_colors(
    image_path: Option<String>,
) -> Result<ChameleonPalette, String> {
    tokio::task::spawn_blocking(move || {
        let path_str = match image_path {
            Some(p) if !p.trim().is_empty() => p.trim().to_string(),
            _ => get_wallpaper().map_err(|e| format!("Không đọc được hình nền Windows: {:?}", e))?,
        };

        reject_unc_and_ads(&path_str).map_err(|e| e.to_string())?;
        let raw_p = Path::new(&path_str);
        if !raw_p.exists() || !raw_p.is_file() {
            return Err(format!("Tệp ảnh không tồn tại: {}", path_str));
        }
        let canonical = raw_p
            .canonicalize()
            .map_err(|e| format!("Không chuẩn hóa được đường dẫn ảnh: {}", e))?;
        let safe_path = normalize_canonical_local_path(&canonical).map_err(|e| e.to_string())?;
        let p = safe_path.as_path();
        // Chống decompression bomb: kiểm tra dung lượng tệp & kích thước pixel trước khi giải mã toàn bộ
        let meta = std::fs::metadata(p).map_err(|e| format!("Không đọc được thông tin tệp ảnh: {}", e))?;
        if meta.len() > 50 * 1024 * 1024 {
            return Err("Tệp ảnh vượt quá giới hạn 50MB để phân tích màu".to_string());
        }
        let reader = image::ImageReader::open(p)
            .map_err(|e| format!("Không thể mở tệp ảnh: {:?}", e))?
            .with_guessed_format()
            .map_err(|e| format!("Không nhận diện được định dạng ảnh: {:?}", e))?;
        let (width, height) = reader
            .into_dimensions()
            .map_err(|e| format!("Không đọc được kích thước ảnh: {:?}", e))?;
        if width == 0 || height == 0 || width > 16_384 || height > 16_384 || (width as u64 * height as u64) > 80_000_000 {
            return Err(format!(
                "Kích thước ảnh {}x{} vượt quá giới hạn an toàn cho phân tích màu",
                width, height
            ));
        }

        // Đọc ảnh và thu nhỏ kích thước để phân tích tốc độ cao < 15ms
        let img = image::open(p).map_err(|e| format!("Không thể giải mã ảnh: {:?}", e))?;
        let resized = img.resize_exact(96, 96, image::imageops::FilterType::Nearest);
        let rgb_img = resized.to_rgb8();

        let pixels: Vec<[u8; 3]> = rgb_img.pixels().map(|p| [p[0], p[1], p[2]]).collect();

        let (dominant_opt, palette_rgbs, is_dark) = extract_palette_from_pixels(&pixels, 5);

        let dominant_rgb = dominant_opt.unwrap_or([59, 130, 246]); // Mặc định xanh lam Windows
        let dominant_hex = rgb_to_hex(dominant_rgb[0], dominant_rgb[1], dominant_rgb[2]);
        let dominant_abgr = rgb_to_abgr(dominant_rgb[0], dominant_rgb[1], dominant_rgb[2], 0xFF);

        let colors: Vec<String> = palette_rgbs
            .iter()
            .map(|&[r, g, b]| rgb_to_hex(r, g, b))
            .collect();

        // Xây dựng 8 sắc thái Windows 11 Accent Palette
        let accent_palette = build_accent_palette(dominant_rgb[0], dominant_rgb[1], dominant_rgb[2]);
        let accent_palette_hex: Vec<String> = accent_palette
            .iter()
            .map(|&[r, g, b]| rgb_to_hex(r, g, b))
            .collect();

        Ok(ChameleonPalette {
            dominant_hex,
            dominant_rgb,
            dominant_abgr,
            colors,
            accent_palette_hex,
            is_dark_image: is_dark,
            source_path: path_str,
        })
    })
    .await
    .map_err(|e| format!("Lỗi luồng phân tích màu: {:?}", e))?
}

#[tauri::command]
pub async fn chameleon_apply_accent(
    window: WebviewWindow,
    hex: String,
    color_prevalence: Option<u32>,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || -> Result<(), String> {
        let (r, g, b) = hex_to_rgb(&hex)
            .ok_or_else(|| format!("Mã màu Hex không hợp lệ: {}", hex))?;
        let abgr = rgb_to_abgr(r, g, b, 0xFF);
        let prevalence = color_prevalence.unwrap_or(1);
        set_accent_color(abgr, prevalence)
            .map_err(|e| format!("Không thể áp dụng màu nhấn Windows: {:?}", e))?;
        Ok(())
    })
    .await
    .map_err(|e| format!("Lỗi luồng áp dụng màu: {:?}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi áp dụng màu nhấn ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_hex_conversion_roundtrip() {
        let hex = "#3B82F6";
        let (r, g, b) = hex_to_rgb(hex).unwrap();
        assert_eq!((r, g, b), (59, 130, 246));
        let converted = rgb_to_hex(r, g, b);
        assert_eq!(converted, hex);
    }

    #[test]
    fn test_extract_palette_vibrant() {
        let mut pixels = Vec::new();
        // 500 pixels xanh dương rực rỡ
        for _ in 0..500 {
            pixels.push([30, 144, 255]);
        }
        // 200 pixels màu cam
        for _ in 0..200 {
            pixels.push([255, 140, 0]);
        }
        // 100 pixels màu xám tối
        for _ in 0..100 {
            pixels.push([50, 50, 50]);
        }

        let (dominant, palette, _is_dark) = extract_palette_from_pixels(&pixels, 3);
        assert!(dominant.is_some());
        assert!(!palette.is_empty());
    }
}
