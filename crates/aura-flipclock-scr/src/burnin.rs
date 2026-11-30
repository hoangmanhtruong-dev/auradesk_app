//! Chống burn-in OLED bằng cách dịch chuyển đồng hồ theo một đường tròn nhỏ.
//!
//! Đồng hồ dịch tối đa `radius` pixel theo cả hai trục, mỗi `interval` giây.
//! Nhờ vậy không có pixel nào giữ nguyên một nội dung sáng trong thời gian dài.

use std::f64::consts::TAU;
use std::time::{Duration, Instant};

/// Khoảng dịch chuyển mặc định: 20 giây, bán kính 6 px.
const DEFAULT_INTERVAL: Duration = Duration::from_secs(20);
const DEFAULT_RADIUS: i32 = 6;
/// Mỗi bước xoay khoảng 22.5° để đi hết một vòng sau 16 bước (~5 phút 20 giây).
const ANGLE_STEP: f64 = TAU / 16.0;

pub struct PixelShifter {
    radius: i32,
    angle: f64,
    last_shift: Instant,
    interval: Duration,
    current: (i32, i32),
}

impl PixelShifter {
    pub fn new() -> Self {
        Self::with_interval(DEFAULT_RADIUS, DEFAULT_INTERVAL)
    }

    pub fn with_interval(radius: i32, interval: Duration) -> Self {
        Self {
            radius: radius.max(0),
            angle: 0.0,
            last_shift: Instant::now(),
            interval,
            current: (0, 0),
        }
    }

    /// Trả về offset hiện tại, tự động sang bước mới khi đủ thời gian.
    pub fn offset(&mut self) -> (i32, i32) {
        if self.last_shift.elapsed() >= self.interval {
            self.advance();
        }
        self.current
    }

    fn advance(&mut self) {
        self.last_shift = Instant::now();
        self.angle = (self.angle + ANGLE_STEP) % TAU;
        self.current = (
            (self.angle.cos() * self.radius as f64).round() as i32,
            (self.angle.sin() * self.radius as f64).round() as i32,
        );
    }

    #[cfg(test)]
    fn advance_for_test(&mut self) {
        self.advance();
    }
}

impl Default for PixelShifter {
    fn default() -> Self {
        Self::new()
    }
}

#[cfg(test)]
mod tests {
    use super::PixelShifter;
    use std::time::Duration;

    #[test]
    fn offset_never_exceeds_radius() {
        let mut shifter = PixelShifter::with_interval(6, Duration::ZERO);
        for _ in 0..64 {
            shifter.advance_for_test();
            let (dx, dy) = shifter.offset();
            assert!(dx.abs() <= 6);
            assert!(dy.abs() <= 6);
        }
    }

    #[test]
    fn offset_changes_after_advance() {
        let mut shifter = PixelShifter::with_interval(8, Duration::ZERO);
        let first = shifter.offset();
        shifter.advance_for_test();
        let second = shifter.offset();
        assert_ne!(first, second);
    }

    #[test]
    fn zero_radius_is_stable() {
        let mut shifter = PixelShifter::with_interval(0, Duration::ZERO);
        for _ in 0..8 {
            shifter.advance_for_test();
            assert_eq!(shifter.offset(), (0, 0));
        }
    }
}