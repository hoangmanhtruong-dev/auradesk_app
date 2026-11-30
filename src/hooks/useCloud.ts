import { useShallow } from 'zustand/react/shallow';
import { useCacheStore } from '@/stores/cacheStore';
import { cloudDownload } from '@/lib/api';

export function useCloud() {
  const store = useCacheStore(
    useShallow((s) => ({
      totalSizeMb: s.totalSizeMb,
      entryCount: s.entryCount,
      maxCacheSizeMb: s.maxCacheSizeMb,
      isLoading: s.isLoading,
      refreshCacheStatus: s.refreshCacheStatus,
    }))
  );
  return {
    ...store,
    download: async (objectKey: string, expectedSha256?: string) => {
      return cloudDownload({ object_key: objectKey, expected_sha256: expectedSha256 });
    },
  };
}
