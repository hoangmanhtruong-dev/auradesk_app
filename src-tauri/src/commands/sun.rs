//! Giờ mặt trời mọc/lặn tính cục bộ (phương trình mặt trời mọc, độ chính xác ~1–2 phút ở vĩ độ thấp/trung bình).
//! Không gọi mạng; dùng cho Lịch Sáng/Tối và hiển thị thời tiết.

const UNIX_DAYS_AT_J2000: f64 = 10_957.5; // 2000-01-01T12:00Z tính theo ngày Unix

#[derive(Debug, Clone, Copy, PartialEq)]
pub enum SunDay {
    /// Unix giây (UTC) của lúc mọc và lặn trong ngày mặt trời địa phương chứa `at`.
    Normal { sunrise: i64, sunset: i64 },
    PolarDay,
    PolarNight,
}

fn sin_d(x: f64) -> f64 {
    x.to_radians().sin()
}

/// Tính cho ngày mặt trời địa phương (theo kinh độ) chứa thời điểm `at_unix`.
pub fn sun_day(latitude: f64, longitude: f64, at_unix: i64) -> SunDay {
    let days_since_j2000 = at_unix as f64 / 86_400.0 - UNIX_DAYS_AT_J2000;
    // Ngày mặt trời trung bình địa phương gần nhất, rồi trưa trung bình địa phương của ngày đó.
    let n = (days_since_j2000 + longitude / 360.0).round();
    let j_star = n - longitude / 360.0;

    let m = (357.5291 + 0.985_600_28 * j_star).rem_euclid(360.0);
    let c = 1.9148 * sin_d(m) + 0.02 * sin_d(2.0 * m) + 0.0003 * sin_d(3.0 * m);
    let lambda = (m + c + 180.0 + 102.9372).rem_euclid(360.0);
    let transit = j_star + 0.0053 * sin_d(m) - 0.0069 * sin_d(2.0 * lambda);

    let sin_decl = sin_d(lambda) * sin_d(23.4397);
    let cos_decl = (1.0 - sin_decl * sin_decl).sqrt();
    let cos_omega = (sin_d(-0.833) - sin_d(latitude) * sin_decl) / (latitude.to_radians().cos() * cos_decl);

    if cos_omega < -1.0 {
        return SunDay::PolarDay;
    }
    if cos_omega > 1.0 {
        return SunDay::PolarNight;
    }
    let omega_days = cos_omega.acos().to_degrees() / 360.0;
    let to_unix = |j: f64| ((j + UNIX_DAYS_AT_J2000) * 86_400.0).round() as i64;
    SunDay::Normal {
        sunrise: to_unix(transit - omega_days),
        sunset: to_unix(transit + omega_days),
    }
}

/// Mặt trời đang ở trên đường chân trời tại thời điểm `at_unix`.
pub fn is_daylight(latitude: f64, longitude: f64, at_unix: i64) -> bool {
    match sun_day(latitude, longitude, at_unix) {
        SunDay::Normal { sunrise, sunset } => at_unix >= sunrise && at_unix < sunset,
        SunDay::PolarDay => true,
        SunDay::PolarNight => false,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// 2026-11-23T05:00:00Z (12:00 giờ Hà Nội).
    const HANOI_NOON: i64 = 1_795_410_000;

    fn hm_local(unix: i64, offset_hours: i64) -> (i64, i64) {
        let secs = (unix + offset_hours * 3600).rem_euclid(86_400);
        (secs / 3600, (secs % 3600) / 60)
    }

    #[test]
    fn hanoi_late_november() {
        // Tham chiếu: Hà Nội 23/11 mọc ~06:11, lặn ~17:14 (UTC+7).
        let SunDay::Normal { sunrise, sunset } = sun_day(21.0285, 105.8542, HANOI_NOON) else {
            panic!("expected a normal day");
        };
        let (rh, rm) = hm_local(sunrise, 7);
        let (sh, sm) = hm_local(sunset, 7);
        let rise_min = rh * 60 + rm;
        let set_min = sh * 60 + sm;
        assert!((6 * 60 + 6..=6 * 60 + 16).contains(&rise_min), "sunrise {rh}:{rm:02}");
        assert!((17 * 60 + 9..=17 * 60 + 19).contains(&set_min), "sunset {sh}:{sm:02}");
        assert!(is_daylight(21.0285, 105.8542, HANOI_NOON));
        assert!(!is_daylight(21.0285, 105.8542, HANOI_NOON + 9 * 3600));
    }

    #[test]
    fn polar_cases() {
        // Tromsø 23/11 vẫn còn ~2,4 giờ nắng; đêm vùng cực bắt đầu khoảng 27/11.
        let SunDay::Normal { sunrise, sunset } = sun_day(69.65, 18.96, HANOI_NOON) else {
            panic!("Tromsø still has a short day on Nov 23");
        };
        assert!((2 * 3600..3 * 3600).contains(&(sunset - sunrise)));
        // Tromsø 21/12 (2026-12-21T05:00Z): đêm vùng cực.
        assert_eq!(sun_day(69.65, 18.96, HANOI_NOON + 28 * 86_400), SunDay::PolarNight);
        // Tromsø giữa tháng 6: ngày vùng cực.
        assert_eq!(sun_day(69.65, 18.96, 1_781_092_800), SunDay::PolarDay);
    }
}
