use aura_win32::registry::{open_hkcu_key, read_registry_string, set_registry_string};
use serde::{Deserialize, Serialize};
use std::f32::consts::PI;
use std::fs::{create_dir_all, File};
use std::io::Write;
use std::path::{Path, PathBuf};

use crate::commands::mutation;
use crate::state::AppStateHandle;

const SAMPLE_RATE: u32 = 44100;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SoundSchemeInfo {
    pub id: String,
    pub name: String,
    pub description: String,
    pub is_active: bool,
    pub event_count: usize,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SoundEventStatus {
    pub event_id: String,
    pub event_name: String,
    pub current_path: String,
}

/// Các sự kiện âm thanh hệ thống chính trên Windows
pub const SUPPORTED_EVENTS: &[(&str, &str)] = &[
    ("DeviceConnect", "Cắm thiết bị (USB / Sạc)"),
    ("DeviceDisconnect", "Rút thiết bị (USB / Sạc)"),
    ("Notification.Default", "Thông báo ứng dụng"),
    ("EmptyRecycleBin", "Dọn sạch Thùng rác"),
    ("SystemAsterisk", "Thông tin & Chú ý"),
    ("SystemHand", "Lỗi nghiêm trọng"),
];

/// Sinh header và dữ liệu WAV chuẩn 16-bit Mono 44.1kHz
pub fn create_wav_buffer(samples: &[i16], sample_rate: u32) -> Vec<u8> {
    let mut buf = Vec::with_capacity(44 + samples.len() * 2);
    let data_len = (samples.len() * 2) as u32;
    let file_len = 36 + data_len;

    buf.extend_from_slice(b"RIFF");
    buf.extend_from_slice(&file_len.to_le_bytes());
    buf.extend_from_slice(b"WAVE");

    buf.extend_from_slice(b"fmt ");
    buf.extend_from_slice(&16u32.to_le_bytes());
    buf.extend_from_slice(&1u16.to_le_bytes());
    buf.extend_from_slice(&1u16.to_le_bytes());
    buf.extend_from_slice(&sample_rate.to_le_bytes());
    buf.extend_from_slice(&(sample_rate * 2).to_le_bytes());
    buf.extend_from_slice(&2u16.to_le_bytes());
    buf.extend_from_slice(&16u16.to_le_bytes());

    buf.extend_from_slice(b"data");
    buf.extend_from_slice(&data_len.to_le_bytes());
    for &sample in samples {
        buf.extend_from_slice(&sample.to_le_bytes());
    }

    buf
}

/// Bộ tổng hợp âm thanh Procedural cho 3 chủ đề độc quyền
pub fn generate_sound_samples(scheme: &str, event: &str) -> Vec<i16> {
    let mut samples = Vec::new();
    match scheme {
        "retro_8bit" => {
            match event {
                "DeviceConnect" => {
                    // Arpeggio 4 nốt tăng dần (C5 -> E5 -> G5 -> C6)
                    let notes = [523.25, 659.25, 783.99, 1046.50];
                    let note_samples = (SAMPLE_RATE as f32 * 0.045) as usize; // 45ms mỗi nốt
                    for (_i, &freq) in notes.iter().enumerate() {
                        for s in 0..note_samples {
                            let t = s as f32 / SAMPLE_RATE as f32;
                            let phase = (t * freq).fract();
                            // Sóng vuông 8-bit (square wave) với decay nhẹ
                            let amp = (1.0 - (s as f32 / note_samples as f32) * 0.3) * 0.45;
                            let val = if phase < 0.5 { amp } else { -amp };
                            samples.push((val * 32767.0) as i16);
                        }
                    }
                }
                "DeviceDisconnect" => {
                    // Arpeggio 3 nốt giảm dần (G5 -> E5 -> C5)
                    let notes = [783.99, 659.25, 523.25];
                    let note_samples = (SAMPLE_RATE as f32 * 0.05) as usize;
                    for &freq in &notes {
                        for s in 0..note_samples {
                            let t = s as f32 / SAMPLE_RATE as f32;
                            let phase = (t * freq).fract();
                            let amp = (1.0 - (s as f32 / note_samples as f32) * 0.4) * 0.4;
                            let val = if phase < 0.5 { amp } else { -amp };
                            samples.push((val * 32767.0) as i16);
                        }
                    }
                }
                "Notification.Default" => {
                    // Dual-tone 8-bit Ping vui nhộn
                    let total = (SAMPLE_RATE as f32 * 0.22) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 12.0).exp();
                        let wave1 = if (t * 880.0).fract() < 0.5 { 0.3 } else { -0.3 };
                        let wave2 = if (t * 1320.0).fract() < 0.5 { 0.2 } else { -0.2 };
                        let val = (wave1 + wave2) * decay;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "EmptyRecycleBin" => {
                    // 8-bit Noise crunch quét từ cao xuống thấp
                    let total = (SAMPLE_RATE as f32 * 0.28) as usize;
                    let mut rng_state: u32 = 12345;
                    for s in 0..total {
                        let t = s as f32 / total as f32;
                        let decay = (1.0 - t).powf(1.8);
                        // LCG noise
                        rng_state = rng_state.wrapping_mul(1664525).wrapping_add(1013904223);
                        let noise = ((rng_state & 0xFFFF) as f32 / 32768.0) - 1.0;
                        let val = noise * decay * 0.4;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "SystemAsterisk" => {
                    // Nhảy âm 8-bit
                    let total = (SAMPLE_RATE as f32 * 0.12) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let freq = 440.0 + (s as f32 / total as f32) * 500.0;
                        let val = if (t * freq).fract() < 0.5 { 0.35 } else { -0.35 };
                        samples.push((val * 32767.0) as i16);
                    }
                }
                _ => {
                    // SystemHand: Âm trầm buzz cảnh báo
                    let total = (SAMPLE_RATE as f32 * 0.24) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 8.0).exp();
                        let val = if (t * 140.0).fract() < 0.5 { 0.4 } else { -0.4 };
                        samples.push((val * decay * 32767.0) as i16);
                    }
                }
            }
        }
        "matcha_pastel" => {
            match event {
                "DeviceConnect" => {
                    // Giọt nước thanh tịnh: sine wave trượt tần số 1250Hz -> 850Hz
                    let total = (SAMPLE_RATE as f32 * 0.24) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let progress = s as f32 / total as f32;
                        let freq = 1250.0 - progress * 400.0;
                        let decay = (-progress * 6.0).exp();
                        let val = (2.0 * PI * freq * t).sin() * decay * 0.55;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "DeviceDisconnect" => {
                    // Tiếng gõ tre thanh mảnh (bamboo click)
                    let total = (SAMPLE_RATE as f32 * 0.14) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let progress = s as f32 / total as f32;
                        let decay = (-progress * 15.0).exp();
                        let val = (2.0 * PI * 480.0 * t).sin() * decay * 0.5;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "Notification.Default" => {
                    // Hợp âm Kalimba 3 nốt ngân vang
                    let total = (SAMPLE_RATE as f32 * 0.42) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 4.5).exp();
                        let n1 = (2.0 * PI * 1046.50 * t).sin(); // C6
                        let n2 = (2.0 * PI * 1318.51 * t).sin(); // E6
                        let n3 = (2.0 * PI * 1567.98 * t).sin(); // G6
                        let val = (n1 * 0.3 + n2 * 0.2 + n3 * 0.15) * decay;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "EmptyRecycleBin" => {
                    // Suối róc rách nhẹ
                    let total = (SAMPLE_RATE as f32 * 0.35) as usize;
                    let mut rng: u32 = 54321;
                    for s in 0..total {
                        let p = s as f32 / total as f32;
                        let envelope = (p * PI).sin();
                        rng = rng.wrapping_mul(1103515245).wrapping_add(12345);
                        let noise = ((rng & 0xFFFF) as f32 / 32768.0) - 1.0;
                        let tone = (2.0 * PI * 680.0 * (s as f32 / SAMPLE_RATE as f32)).sin() * 0.2;
                        let val = (noise * 0.2 + tone) * envelope * 0.35;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "SystemAsterisk" => {
                    // Chuông gõ thiền
                    let total = (SAMPLE_RATE as f32 * 0.32) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 5.0).exp();
                        let val = ((2.0 * PI * 880.0 * t).sin() * 0.4 + (2.0 * PI * 1760.0 * t).sin() * 0.15) * decay;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                _ => {
                    // SystemHand: Tiếng gỗ trầm
                    let total = (SAMPLE_RATE as f32 * 0.2) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 9.0).exp();
                        let val = (2.0 * PI * 220.0 * t).sin() * decay * 0.5;
                        samples.push((val * 32767.0) as i16);
                    }
                }
            }
        }
        _ => {
            // "cyber_neon"
            match event {
                "DeviceConnect" => {
                    // Laser rise quét nhanh 300Hz -> 1800Hz
                    let total = (SAMPLE_RATE as f32 * 0.18) as usize;
                    for s in 0..total {
                        let p = s as f32 / total as f32;
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let freq = 300.0 + p * p * 1500.0;
                        let envelope = (1.0 - p).powf(0.5);
                        let val = (2.0 * PI * freq * t).sin() * envelope * 0.45;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "DeviceDisconnect" => {
                    // Power down 1400Hz -> 220Hz
                    let total = (SAMPLE_RATE as f32 * 0.20) as usize;
                    for s in 0..total {
                        let p = s as f32 / total as f32;
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let freq = 1400.0 - p * 1180.0;
                        let envelope = 1.0 - p;
                        let val = (2.0 * PI * freq * t).sin() * envelope * 0.45;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "Notification.Default" => {
                    // Sonar sonar cyber ping
                    let total = (SAMPLE_RATE as f32 * 0.28) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let decay = (-t * 9.0).exp();
                        let val = ((2.0 * PI * 1760.0 * t).sin() * 0.45 + (2.0 * PI * 3520.0 * t).sin() * 0.1) * decay;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                "EmptyRecycleBin" => {
                    // Phân rã dữ liệu số
                    let total = (SAMPLE_RATE as f32 * 0.25) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let p = s as f32 / total as f32;
                        let freq = 2200.0 - p * 1800.0;
                        let saw = ((t * freq).fract() * 2.0 - 1.0) * (1.0 - p);
                        samples.push((saw * 0.35 * 32767.0) as i16);
                    }
                }
                "SystemAsterisk" => {
                    // Console accept
                    let total = (SAMPLE_RATE as f32 * 0.12) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let val = (2.0 * PI * 1320.0 * t).sin() * 0.4;
                        samples.push((val * 32767.0) as i16);
                    }
                }
                _ => {
                    // Warning buzzer
                    let total = (SAMPLE_RATE as f32 * 0.22) as usize;
                    for s in 0..total {
                        let t = s as f32 / SAMPLE_RATE as f32;
                        let val = if (t * 330.0).fract() < 0.5 { 0.45 } else { -0.45 };
                        samples.push((val * 32767.0) as i16);
                    }
                }
            }
        }
    }

    samples
}

/// Thư mục lưu các file âm thanh đã sinh (`%USERPROFILE%\.auradesk\sound_schemes`, ngoài MSIX VFS)
fn get_sound_scheme_dir(scheme_id: &str) -> Result<PathBuf, String> {
    let base = crate::commands::catalog::shared_shell_assets_root()?
        .join("sound_schemes")
        .join(scheme_id);
    create_dir_all(&base).map_err(|e| format!("Không tạo được thư mục âm thanh: {}", e))?;
    Ok(base)
}

/// Mã bộ âm thanh chỉ được chứa ký tự an toàn vì nó trở thành tên thư mục.
fn validate_scheme_id(scheme_id: &str) -> Result<(), String> {
    if scheme_id.is_empty()
        || scheme_id.len() > 64
        || !scheme_id
            .chars()
            .all(|c| c.is_ascii_alphanumeric() || c == '-' || c == '_')
    {
        return Err("Mã bộ âm thanh không hợp lệ: chỉ cho phép chữ, số, '-' và '_'".to_string());
    }
    Ok(())
}

/// Chuẩn bị các file WAV trên ổ cứng cho 1 scheme
pub fn ensure_scheme_wav_files(scheme_id: &str) -> Result<Vec<(String, PathBuf)>, String> {
    validate_scheme_id(scheme_id)?;
    let dir = get_sound_scheme_dir(scheme_id)?;
    let mut results = Vec::new();

    for &(event_id, _) in SUPPORTED_EVENTS {
        let file_path = dir.join(format!("{}.wav", event_id));
        if !file_path.exists() {
            let samples = generate_sound_samples(scheme_id, event_id);
            let wav_bytes = create_wav_buffer(&samples, SAMPLE_RATE);
            let mut file = File::create(&file_path)
                .map_err(|e| format!("Không thể tạo tệp âm thanh: {:?}", e))?;
            file.write_all(&wav_bytes)
                .map_err(|e| format!("Không thể ghi dữ liệu âm thanh: {:?}", e))?;
        }
        results.push((event_id.to_string(), file_path));
    }

    Ok(results)
}

/// Đọc đường dẫn âm thanh mặc định của Windows
fn get_windows_default_sound(event: &str) -> &'static str {
    match event {
        "DeviceConnect" => r"C:\Windows\media\Windows Hardware Insert.wav",
        "DeviceDisconnect" => r"C:\Windows\media\Windows Hardware Remove.wav",
        "Notification.Default" => r"C:\Windows\media\Windows Notify System.wav",
        "EmptyRecycleBin" => r"C:\Windows\media\Windows Recycle.wav",
        "SystemAsterisk" => r"C:\Windows\media\Windows Background.wav",
        "SystemHand" => r"C:\Windows\media\Windows Foreground.wav",
        _ => "",
    }
}

#[tauri::command]
pub async fn sound_scheme_get_list() -> Result<Vec<SoundSchemeInfo>, String> {
    let current_connect = read_registry_string(
        r"AppEvents\Schemes\Apps\.Default\DeviceConnect\.Current",
        "",
    )
    .unwrap_or_default()
    .unwrap_or_default();

    let is_retro = current_connect.contains("retro_8bit");
    let is_matcha = current_connect.contains("matcha_pastel");
    let is_cyber = current_connect.contains("cyber_neon");
    let is_default = !is_retro && !is_matcha && !is_cyber;

    Ok(vec![
        SoundSchemeInfo {
            id: "retro_8bit".into(),
            name: "Retro Pixel Chiptune".into(),
            description: "Âm thanh máy chơi game cổ điển 8-bit rực rỡ và vui tươi".into(),
            is_active: is_retro,
            event_count: SUPPORTED_EVENTS.len(),
        },
        SoundSchemeInfo {
            id: "matcha_pastel".into(),
            name: "Matcha Zen & Water Drops".into(),
            description: "Âm thanh giọt nước và đàn Kalimba thư giãn, giảm mệt mỏi".into(),
            is_active: is_matcha,
            event_count: SUPPORTED_EVENTS.len(),
        },
        SoundSchemeInfo {
            id: "cyber_neon".into(),
            name: "Cyberpunk Tech Pulse".into(),
            description: "Âm thanh xung laser công nghệ cao tương lai".into(),
            is_active: is_cyber,
            event_count: SUPPORTED_EVENTS.len(),
        },
        SoundSchemeInfo {
            id: "windows_default".into(),
            name: "Windows 11 Gốc (Mặc định)".into(),
            description: "Khôi phục bộ âm thanh chuẩn ban đầu của hệ điều hành".into(),
            is_active: is_default,
            event_count: SUPPORTED_EVENTS.len(),
        },
    ])
}

/// Áp dụng sound scheme vào HKCU. Hàm thuần blocking, dùng chung cho command
/// và AuraPack để không phải acquire Coordinator hai lần.
pub fn apply_sound_scheme(scheme_id: &str) -> Result<(), String> {
    if scheme_id == "windows_default" {
        // Khôi phục âm thanh gốc
        for &(event_id, _) in SUPPORTED_EVENTS {
            let default_path = get_windows_default_sound(event_id);
            let reg_path = format!(r"AppEvents\Schemes\Apps\.Default\{}\.Current", event_id);
            let key = open_hkcu_key(&reg_path, true)
                .map_err(|e| format!("Không mở được Registry âm thanh {}: {}", event_id, e))?;
            set_registry_string(&key, "", default_path)
                .map_err(|e| format!("Không ghi được âm thanh mặc định {}: {}", event_id, e))?;
        }
        return Ok(());
    }

    // Tạo file WAV nếu chưa có
    let wav_files = ensure_scheme_wav_files(scheme_id)?;

    // Cập nhật Registry HKCU cho từng event (không nuốt lỗi ghi)
    for (event_id, path) in wav_files {
        let reg_path = format!(r"AppEvents\Schemes\Apps\.Default\{}\.Current", event_id);
        let key = open_hkcu_key(&reg_path, true)
            .map_err(|e| format!("Không mở được Registry âm thanh {}: {}", event_id, e))?;
        let path_str = path.to_string_lossy().to_string();
        set_registry_string(&key, "", &path_str)
            .map_err(|e| format!("Không ghi được âm thanh {}: {}", event_id, e))?;
    }

    Ok(())
}

#[tauri::command]
pub async fn sound_scheme_apply(
    window: tauri::WebviewWindow,
    scheme_id: String,
    state: AppStateHandle<'_>,
) -> Result<(), String> {
    mutation::require_main_window(&window)?;
    let _guard = mutation::begin_apply(&state).await?;

    let result = tokio::task::spawn_blocking(move || apply_sound_scheme(&scheme_id))
        .await
        .map_err(|e| format!("Lỗi tiến trình áp dụng âm thanh: {:?}", e))?;

    if let Err(err) = result {
        let rolled = mutation::rollback_last(&state).await;
        return Err(format!(
            "Lỗi áp dụng âm thanh ({}): {}",
            mutation::rollback_status_suffix(rolled),
            err
        ));
    }
    Ok(())
}

#[tauri::command]
pub async fn sound_scheme_get_events() -> Result<Vec<SoundEventStatus>, String> {
    let mut list = Vec::new();
    for &(event_id, event_name) in SUPPORTED_EVENTS {
        let reg_path = format!(r"AppEvents\Schemes\Apps\.Default\{}\.Current", event_id);
        let current_path = read_registry_string(&reg_path, "")
            .unwrap_or_default()
            .unwrap_or_default();
        list.push(SoundEventStatus {
            event_id: event_id.to_string(),
            event_name: event_name.to_string(),
            current_path,
        });
    }
    Ok(list)
}

#[tauri::command]
pub async fn sound_scheme_get_preview_data(
    scheme_id: String,
    event_id: String,
) -> Result<Vec<u8>, String> {
    tokio::task::spawn_blocking(move || {
        if scheme_id == "windows_default" {
            let default_path = get_windows_default_sound(&event_id);
            let p = Path::new(default_path);
            if p.exists() {
                return std::fs::read(p).map_err(|e| format!("Không đọc được âm thanh Windows gốc: {:?}", e));
            }
        }

        let samples = generate_sound_samples(&scheme_id, &event_id);
        let wav_bytes = create_wav_buffer(&samples, SAMPLE_RATE);
        Ok(wav_bytes)
    })
    .await
    .map_err(|e| format!("Lỗi tạo dữ liệu âm thanh: {:?}", e))?
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_wav_buffer_header_structure() {
        let samples = vec![0i16; 100];
        let bytes = create_wav_buffer(&samples, 44100);
        assert_eq!(&bytes[0..4], b"RIFF");
        assert_eq!(&bytes[8..12], b"WAVE");
        assert_eq!(&bytes[12..16], b"fmt ");
        assert_eq!(&bytes[36..40], b"data");
        assert_eq!(bytes.len(), 44 + 200);
    }

    #[test]
    fn test_generate_samples_non_empty() {
        for scheme in &["retro_8bit", "matcha_pastel", "cyber_neon"] {
            for &(event_id, _) in SUPPORTED_EVENTS {
                let samples = generate_sound_samples(scheme, event_id);
                assert!(!samples.is_empty(), "Samples should not be empty for {}:{}", scheme, event_id);
            }
        }
    }
}
