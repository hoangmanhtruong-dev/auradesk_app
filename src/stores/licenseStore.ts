import { create } from 'zustand';
import { storeCheckLicense, storeGetProOffer, storePurchase } from '@/lib/api';
import type { StoreLicenseResponse, StoreOffer } from '@/lib/api';
import { toast } from '@/stores/toastStore';
import { t } from '@/i18n';

/** Product ID (InAppOfferToken) của add-on "Pro trọn đời" trên Partner Center. */
export const PRO_STORE_PRODUCT_ID = 'auradesk_pro_lifetime';

export interface LicenseState {
  tier: StoreLicenseResponse['tier'];
  isActive: boolean;
  expiresAt: string | null;
  addOns: Array<{
    productId: string;
    isActive: boolean;
    expiresAt: string | null;
  }>;
  /** Add-on Pro đang mở bán; `null` khi chưa xuất bản hoặc chạy ngoài MSIX. */
  proOffer: StoreOffer | null;
  isLoading: boolean;
  purchaseStatus: string | null;
  purchaseError: string | null;
  fetchLicense: () => Promise<void>;
  fetchProOffer: () => Promise<void>;
  purchase: (productId: string) => Promise<void>;
}

function toLicenseFields(res: StoreLicenseResponse) {
  return {
    tier: res.tier,
    isActive: res.is_active,
    expiresAt: res.expires_at,
    addOns: res.add_ons.map((a) => ({
      productId: a.product_id,
      isActive: a.is_active,
      expiresAt: a.expires_at,
    })),
  };
}

export const useLicenseStore = create<LicenseState>((set) => ({
  tier: 'Free',
  isActive: true,
  expiresAt: null,
  addOns: [],
  proOffer: null,
  isLoading: false,
  purchaseStatus: null,
  purchaseError: null,

  fetchLicense: async () => {
    set({ isLoading: true });
    try {
      const res = await storeCheckLicense();
      set({ ...toLicenseFields(res), isLoading: false });
    } catch {
      set({ tier: 'Free', isActive: true, expiresAt: null, addOns: [], isLoading: false });
    }
  },

  fetchProOffer: async () => {
    try {
      set({ proOffer: await storeGetProOffer() });
    } catch {
      set({ proOffer: null });
    }
  },

  purchase: async (productId: string) => {
    set({ isLoading: true, purchaseStatus: null, purchaseError: null });
    try {
      const res = await storePurchase({ product_id: productId });
      set({ purchaseStatus: res.status, isLoading: false });
      if (res.status === 'Succeeded' || res.status === 'AlreadyPurchased') {
        toast.success(t('Đã mở khóa AuraDesk Pro. Cảm ơn bạn!'));
      } else if (res.status === 'NotAvailable') {
        toast.info(t('Gói Pro hiện chưa mở bán trên Microsoft Store.'));
      } else if (res.status !== 'NotPurchased') {
        toast.error(t('Không hoàn tất được giao dịch với Microsoft Store. Vui lòng thử lại.'));
      }
      set(toLicenseFields(await storeCheckLicense()));
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      set({ isLoading: false, purchaseError: message });
      toast.error(t('Không kết nối được Microsoft Store: {0}', message));
    }
  },
}));
