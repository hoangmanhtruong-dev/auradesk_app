//! Public build stub for AuraDesk licensing.
//!
//! The production build verifies Microsoft Store entitlements and keeps an
//! encrypted offline cache. That implementation is not part of the public
//! source. This stub keeps the same API so the app compiles and runs:
//! every user is on the Free tier, and purchases are unavailable.
//!
//! For local development, debug builds honour `AURADESK_DEV_PRO=1` to unlock
//! Pro content.

use aura_win32::{AuraWin32Error, Result};
use serde::{Deserialize, Serialize};
use windows::Win32::Foundation::HWND;

/// Maximum age of a cached license, in hours (kept for API compatibility).
pub const CACHE_MAX_AGE_HOURS: u64 = 24;
/// Cache format version (kept for API compatibility).
pub const CACHE_FORMAT_VERSION: u32 = 3;

/// License tier of the app.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum LicenseTier {
    Free,
    Trial,
    Subscription,
    ProLifetime,
}

impl LicenseTier {
    /// Vietnamese label used in error messages.
    pub fn label(&self) -> &'static str {
        match self {
            Self::Free => "Miễn phí",
            Self::Trial => "Dùng thử",
            Self::Subscription => "Đăng ký",
            Self::ProLifetime => "Pro trọn đời",
        }
    }

    /// Whether this tier may use content that requires `required_tier`.
    /// Unknown tiers are rejected.
    pub fn allows(&self, required_tier: &str) -> bool {
        match required_tier.trim().to_ascii_lowercase().as_str() {
            "" | "free" => true,
            "pro" | "prolifetime" | "pro_lifetime" | "subscription" | "sub" => {
                matches!(self, Self::Trial | Self::ProLifetime | Self::Subscription)
            }
            _ => false,
        }
    }
}

/// License state of a single add-on.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AddOnLicense {
    pub product_id: String,
    pub is_active: bool,
    pub expires_at: Option<String>,
}

/// Overall license state of the user.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct LicenseInfo {
    pub tier: LicenseTier,
    pub is_active: bool,
    pub expires_at: Option<String>,
    pub add_ons: Vec<AddOnLicense>,
}

impl LicenseInfo {
    pub fn free() -> Self {
        Self {
            tier: LicenseTier::Free,
            is_active: true,
            expires_at: None,
            add_ons: Vec::new(),
        }
    }

    fn with_tier(tier: LicenseTier) -> Self {
        Self { tier, ..Self::free() }
    }
}

/// Result of a purchase request.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct PurchaseResult {
    pub status: String,
    pub product_id: String,
}

/// Durable add-on offered on the Store.
#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct StoreOffer {
    pub store_id: String,
    pub product_id: String,
    pub title: String,
    pub formatted_price: String,
}

fn dev_pro_enabled() -> bool {
    cfg!(debug_assertions) && std::env::var("AURADESK_DEV_PRO").as_deref() == Ok("1")
}

fn current_tier() -> LicenseTier {
    if dev_pro_enabled() {
        LicenseTier::ProLifetime
    } else {
        LicenseTier::Free
    }
}

/// Store license manager. The public build never contacts the Store.
pub struct StoreLicenseManager {
    _hwnd_raw: isize,
}

impl StoreLicenseManager {
    pub fn new(hwnd: HWND) -> Self {
        Self { _hwnd_raw: hwnd.0 }
    }

    pub fn update_hwnd(&mut self, hwnd: HWND) {
        if hwnd.0 != 0 {
            self._hwnd_raw = hwnd.0;
        }
    }

    pub async fn get_app_license(&self) -> Result<LicenseInfo> {
        Ok(LicenseInfo::with_tier(current_tier()))
    }

    pub async fn find_offer(&self, _product_id: &str) -> Result<Option<StoreOffer>> {
        Ok(None)
    }

    pub async fn request_purchase(&self, _product_id: &str) -> Result<PurchaseResult> {
        Err(AuraWin32Error::InvalidState(
            "Microsoft Store purchases are not available in the public build".into(),
        ))
    }

    pub async fn get_add_on_licenses(&self) -> Result<Vec<AddOnLicense>> {
        Ok(Vec::new())
    }
}

/// Offline license cache. The public build stores nothing.
#[derive(Debug, Default)]
pub struct LicenseCache;

impl LicenseCache {
    pub fn new() -> Result<Self> {
        Ok(Self)
    }

    pub fn save(&self, _info: &LicenseInfo) -> Result<()> {
        Ok(())
    }

    pub fn load_fresh(&self) -> Result<Option<LicenseInfo>> {
        Ok(None)
    }

    pub fn is_fresh(&self, _max_age_hours: u64) -> Result<bool> {
        Ok(false)
    }

    pub fn clear(&self) -> Result<()> {
        Ok(())
    }
}

/// Tier used to gate content.
pub fn effective_tier(_cache: &LicenseCache) -> LicenseTier {
    current_tier()
}

/// License check used by the `store_*` commands.
pub async fn check_license_with_offline_fallback(
    manager: &StoreLicenseManager,
    _cache: &LicenseCache,
) -> Result<LicenseInfo> {
    manager.get_app_license().await
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn free_tier_only_allows_free_content() {
        assert!(LicenseTier::Free.allows("free"));
        assert!(LicenseTier::Free.allows(""));
        assert!(!LicenseTier::Free.allows("pro"));
    }

    #[test]
    fn paid_tiers_allow_pro_and_reject_unknown() {
        assert!(LicenseTier::ProLifetime.allows("pro"));
        assert!(LicenseTier::Trial.allows("subscription"));
        assert!(!LicenseTier::ProLifetime.allows("enterprise"));
    }
}
