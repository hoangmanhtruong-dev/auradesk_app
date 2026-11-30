use serde::{Deserialize, Serialize};
use windows::Win32::UI::Input::KeyboardAndMouse::{
    keybd_event, KEYEVENTF_KEYUP, VIRTUAL_KEY, VK_MEDIA_NEXT_TRACK, VK_MEDIA_PLAY_PAUSE,
    VK_MEDIA_PREV_TRACK, VK_VOLUME_DOWN, VK_VOLUME_MUTE, VK_VOLUME_UP,
};
use windows::Media::Control::{
    GlobalSystemMediaTransportControlsSessionManager,
    GlobalSystemMediaTransportControlsSessionPlaybackStatus,
};

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct MediaStateDto {
    pub is_playing: bool,
    pub title: String,
    pub artist: String,
    pub album: String,
    pub has_session: bool,
}

fn send_key(key: VIRTUAL_KEY) {
    unsafe {
        keybd_event(key.0 as u8, 0, Default::default(), 0);
        keybd_event(key.0 as u8, 0, KEYEVENTF_KEYUP, 0);
    }
}

/// Lấy thông tin phiên phát media hiện tại từ Windows SMTC
#[tauri::command]
pub async fn media_get_state() -> Result<MediaStateDto, String> {
    tokio::task::spawn_blocking(|| {
        let fallback = MediaStateDto {
            is_playing: false,
            title: String::new(),
            artist: String::new(),
            album: String::new(),
            has_session: false,
        };

        let manager = match GlobalSystemMediaTransportControlsSessionManager::RequestAsync() {
            Ok(op) => match op.get() {
                Ok(m) => m,
                Err(_) => return Ok(fallback),
            },
            Err(_) => return Ok(fallback),
        };

        let session = match manager.GetCurrentSession() {
            Ok(s) => s,
            Err(_) => return Ok(fallback),
        };

        let playback_info = session.GetPlaybackInfo().ok();
        let is_playing = if let Some(info) = playback_info {
            info.PlaybackStatus().unwrap_or(GlobalSystemMediaTransportControlsSessionPlaybackStatus::Closed)
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus::Playing
        } else {
            false
        };

        let (title, artist, album) = if let Ok(op) = session.TryGetMediaPropertiesAsync() {
            if let Ok(props) = op.get() {
                let t = props.Title().map(|h| h.to_string()).unwrap_or_default();
                let a = props.Artist().map(|h| h.to_string()).unwrap_or_default();
                let al = props.AlbumTitle().map(|h| h.to_string()).unwrap_or_default();
                (t, a, al)
            } else {
                (String::new(), String::new(), String::new())
            }
        } else {
            (String::new(), String::new(), String::new())
        };

        let has_session = !title.is_empty() || is_playing;

        Ok(MediaStateDto {
            is_playing,
            title,
            artist,
            album,
            has_session,
        })
    })
    .await
    .map_err(|e| e.to_string())?
}

/// Điều khiển phát media toàn cục trên Windows
#[tauri::command]
pub async fn media_control(action: String) -> Result<bool, String> {
    tokio::task::spawn_blocking(move || {
        match action.as_str() {
            "play_pause" => send_key(VK_MEDIA_PLAY_PAUSE),
            "next" => send_key(VK_MEDIA_NEXT_TRACK),
            "prev" => send_key(VK_MEDIA_PREV_TRACK),
            "volume_up" => send_key(VK_VOLUME_UP),
            "volume_down" => send_key(VK_VOLUME_DOWN),
            "volume_mute" => send_key(VK_VOLUME_MUTE),
            _ => return Err(format!("Hành động media không hợp lệ: {}", action)),
        }
        Ok(true)
    })
    .await
    .map_err(|e| e.to_string())?
}
