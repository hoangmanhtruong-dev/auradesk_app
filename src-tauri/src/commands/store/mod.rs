pub mod license;

use crate::commands::mutation;
use crate::commands::store::license::{
    check_license_with_offline_fallback, LicenseTier, StoreLicenseManager, StoreOffer,
};
use crate::state::AppStateHandle;
use serde::{Deserialize, Serialize};
use std::result::Result as StdResult;
use tauri::WebviewWindow;
use windows::Win32::Foundation::HWND;

#[derive(Debug, Serialize, Deserialize)]
pub enum StoreLicenseTier {
    Free,
    Trial,
    Subscription,
    ProLifetime,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct StoreAddOnLicense {
    pub product_id: String,
    pub is_active: bool,
    pub expires_at: Option<String>,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct StoreLicenseResponse {
    pub tier: StoreLicenseTier,
    pub is_active: bool,
    pub expires_at: Option<String>,
    pub add_ons: Vec<StoreAddOnLicense>,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct StorePurchaseRequest {
    pub product_id: String,
}

#[derive(Debug, Serialize, Deserialize)]
pub struct StorePurchaseResponse {
    pub status: String,
    pub product_id: String,
}

impl From<&crate::commands::store::license::LicenseInfo> for StoreLicenseResponse {
    fn from(info: &crate::commands::store::license::LicenseInfo) -> Self {
        Self {
            tier: match info.tier {
                LicenseTier::Free => StoreLicenseTier::Free,
                LicenseTier::Trial => StoreLicenseTier::Trial,
                LicenseTier::Subscription => StoreLicenseTier::Subscription,
                LicenseTier::ProLifetime => StoreLicenseTier::ProLifetime,
            },
            is_active: info.is_active,
            expires_at: info.expires_at.clone(),
            add_ons: info
                .add_ons
                .iter()
                .map(|a| StoreAddOnLicense {
                    product_id: a.product_id.clone(),
                    is_active: a.is_active,
                    expires_at: a.expires_at.clone(),
                })
                .collect(),
        }
    }
}

/// Product ID (InAppOfferToken) của add-on "Pro trọn đời" trên Partner Center.
pub const PRO_PRODUCT_ID: &str = "auradesk_pro_lifetime";

fn extract_window_hwnd(window: &WebviewWindow) -> HWND {
    window
        .hwnd()
        .map(|h| HWND(h.0 as isize))
        .unwrap_or(HWND(0))
}

/// Lấy (hoặc khởi tạo) StoreLicenseManager và gắn HWND mới nhất của cửa sổ chính.
fn ensure_manager(slot: &mut Option<StoreLicenseManager>, hwnd: HWND) -> &mut StoreLicenseManager {
    let manager = slot.get_or_insert_with(|| StoreLicenseManager::new(hwnd));
    manager.update_hwnd(hwnd);
    manager
}

/// Kiểm tra bản quyền (Store + offline fallback DPAPI + dùng thử 7 ngày).
#[tauri::command]
pub async fn store_get_license(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> StdResult<StoreLicenseResponse, String> {
    mutation::require_main_window(&window)?;
    let hwnd = extract_window_hwnd(&window);
    let mut license_lock = state.store_license.lock().await;
    let manager = ensure_manager(&mut license_lock, hwnd);
    let cache = state.license_cache.lock().await;
    let info = check_license_with_offline_fallback(manager, &cache)
        .await
        .map_err(|e| e.to_string())?;
    Ok(StoreLicenseResponse::from(&info))
}

/// Add-on Pro đang mở bán (giá đã định dạng theo thị trường). `None` khi chạy ngoài MSIX
/// hoặc add-on chưa xuất bản — UI sẽ ẩn nút mua để không hiển thị luồng thanh toán hỏng.
#[tauri::command]
pub async fn store_get_pro_offer(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> StdResult<Option<StoreOffer>, String> {
    mutation::require_main_window(&window)?;
    let hwnd = extract_window_hwnd(&window);
    let mut license_lock = state.store_license.lock().await;
    let manager = ensure_manager(&mut license_lock, hwnd);
    match manager.find_offer(PRO_PRODUCT_ID).await {
        Ok(offer) => Ok(offer),
        Err(err) => {
            tracing::info!("Không lấy được add-on Pro từ Microsoft Store: {err}");
            Ok(None)
        }
    }
}

/// Mua hàng qua Microsoft Store (gắn hộp thoại native vào HWND của cửa sổ chính).
#[tauri::command]
pub async fn store_purchase(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
    req: StorePurchaseRequest,
) -> StdResult<StorePurchaseResponse, String> {
    mutation::require_main_window(&window)?;
    let hwnd = extract_window_hwnd(&window);
    let mut license_lock = state.store_license.lock().await;
    let manager = ensure_manager(&mut license_lock, hwnd);

    let result = manager
        .request_purchase(&req.product_id)
        .await
        .map_err(|e| e.to_string())?;

    // Nếu mua thành công, làm mới cache bản quyền ngay.
    if result.status == "Succeeded" || result.status == "AlreadyPurchased" {
        let cache = state.license_cache.lock().await;
        let _ = check_license_with_offline_fallback(manager, &cache).await;
    }

    Ok(StorePurchaseResponse {
        status: result.status,
        product_id: result.product_id,
    })
}

/// Kiểm tra bản quyền (alias của store_get_license, dùng cho UI refresh).
#[tauri::command]
pub async fn store_check_license(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> StdResult<StoreLicenseResponse, String> {
    store_get_license(window, state).await
}

/// Lấy danh sách các Add-on license (Theme Pack lẻ).
#[tauri::command]
pub async fn store_get_add_on_licenses(
    window: WebviewWindow,
    state: AppStateHandle<'_>,
) -> StdResult<Vec<StoreAddOnLicense>, String> {
    mutation::require_main_window(&window)?;
    let hwnd = extract_window_hwnd(&window);
    let mut license_lock = state.store_license.lock().await;
    let manager = ensure_manager(&mut license_lock, hwnd);

    let add_ons = manager
        .get_add_on_licenses()
        .await
        .map_err(|e| e.to_string())?;
    Ok(add_ons
        .iter()
        .map(|a| StoreAddOnLicense {
            product_id: a.product_id.clone(),
            is_active: a.is_active,
            expires_at: a.expires_at.clone(),
        })
        .collect())
}
