//! Phát hiện người dùng muốn thoát screen saver.
//!
//! Chỉ thoát khi chuột di chuyển vượt ngưỡng hoặc có phím/nút chuột.
//! Ngưỡng giúp bỏ qua rung chuột rất nhỏ và sự kiện di chuyển đầu tiên khi
//! cửa sổ vừa hiện ra.

/// Ngưỡng mặc định (px). Đủ nhỏ để phản hồi tức thì, đủ lớn để bỏ qua jitter.
pub const DEFAULT_THRESHOLD_PX: i32 = 14;

pub struct InputGuard {
    /// Vị trí chuột đầu tiên nhận được. So sánh với mốc này (thay vì vị trí
    /// trước đó) để chuột di chuyển chậm nhưng đủ xa vẫn thoát screen saver.
    origin_mouse_pos: Option<(i32, i32)>,
    threshold_px: i32,
    exit_requested: bool,
}

impl InputGuard {
    pub fn new(threshold_px: i32) -> Self {
        Self {
            origin_mouse_pos: None,
            threshold_px: threshold_px.max(0),
            exit_requested: false,
        }
    }

    /// Ghi nhận vị trí chuột; trả về `true` nếu đã vượt ngưỡng thoát.
    pub fn on_mouse_move(&mut self, x: i32, y: i32) -> bool {
        if let Some((origin_x, origin_y)) = self.origin_mouse_pos {
            if (x - origin_x).abs() > self.threshold_px
                || (y - origin_y).abs() > self.threshold_px
            {
                self.exit_requested = true;
            }
        } else {
            self.origin_mouse_pos = Some((x, y));
        }
        self.exit_requested
    }

    pub fn on_key_down(&mut self) {
        self.exit_requested = true;
    }

    pub fn request_exit(&mut self) {
        self.exit_requested = true;
    }

    pub fn should_exit(&self) -> bool {
        self.exit_requested
    }
}

impl Default for InputGuard {
    fn default() -> Self {
        Self::new(DEFAULT_THRESHOLD_PX)
    }
}

#[cfg(test)]
mod tests {
    use super::InputGuard;

    #[test]
    fn first_mouse_move_is_ignored() {
        let mut guard = InputGuard::new(10);
        assert!(!guard.on_mouse_move(500, 500));
        assert!(!guard.should_exit());
    }

    #[test]
    fn small_jitter_does_not_exit() {
        let mut guard = InputGuard::new(10);
        guard.on_mouse_move(500, 500);
        assert!(!guard.on_mouse_move(505, 503));
        assert!(!guard.on_mouse_move(507, 504));
        assert!(!guard.should_exit());
    }

    #[test]
    fn movement_beyond_threshold_exits() {
        let mut guard = InputGuard::new(10);
        guard.on_mouse_move(500, 500);
        assert!(guard.on_mouse_move(520, 500));
        assert!(guard.should_exit());
    }

    #[test]
    fn slow_movement_still_exits_eventually() {
        let mut guard = InputGuard::new(10);
        guard.on_mouse_move(500, 500);
        // Chuột đi chậm từng pixel: từng bước không vượt ngưỡng, nhưng tổng
        // quãng đường so với mốc ban đầu thì có.
        for x in 501..=515 {
            let _ = guard.on_mouse_move(x, 500);
        }
        assert!(guard.should_exit());
    }

    #[test]
    fn any_key_exits() {
        let mut guard = InputGuard::new(10);
        guard.on_key_down();
        assert!(guard.should_exit());
    }
}