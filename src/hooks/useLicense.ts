import { useShallow } from 'zustand/react/shallow';
import { useLicenseStore } from '@/stores/licenseStore';

export function useLicense() {
  return useLicenseStore(
    useShallow((store) => ({
      tier: store.tier,
      isActive: store.isActive,
      expiresAt: store.expiresAt,
      addOns: store.addOns,
      proOffer: store.proOffer,
      isLoading: store.isLoading,
      purchaseStatus: store.purchaseStatus,
      purchaseError: store.purchaseError,
      fetchLicense: store.fetchLicense,
      fetchProOffer: store.fetchProOffer,
      purchase: store.purchase,
    }))
  );
}
