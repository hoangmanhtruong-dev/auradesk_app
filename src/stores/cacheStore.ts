import { create } from 'zustand';
import { listen } from '@tauri-apps/api/event';
import { isTauri } from '@/lib/env';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { t } from '@/i18n';
import {
  type CacheEntry,
  type ThemeEntry,
  cloudCacheStatus,
  cloudClearCache,
  cloudDeleteCacheEntry,
  cloudListThemes,
  cloudDownloadTheme,
  cloudApplyThemeFromCache,
  cloudOpenCacheDir,
  cloudExportUploadPackage,
  cloudFetchManifest,
} from '@/lib/api';

interface DownloadProgressPayload {
  object_key: string;
  downloaded: number;
  total: number;
  percent: number;
}

export interface CacheStatusState {
  totalSizeMb: number;
  entryCount: number;
  maxCacheSizeMb: number;
  entries: CacheEntry[];
  themes: ThemeEntry[];
  isLoading: boolean;
  isDownloading: boolean;
  downloadingThemeId: string | null;
  progressPercent: number;
  statusMessage: string | null;

  refreshCacheStatus: () => Promise<void>;
  fetchThemes: () => Promise<void>;
  downloadTheme: (themeId: string) => Promise<boolean>;
  applyTheme: (themeId: string) => Promise<boolean>;
  clearCache: () => Promise<void>;
  deleteEntry: (objectKey: string) => Promise<void>;
  openCacheDir: () => Promise<void>;
  exportUploadPackage: () => Promise<string | null>;
  fetchManifestFromR2: () => Promise<void>;
}

export const useCacheStore = create<CacheStatusState>((set, get) => ({
  totalSizeMb: 0,
  entryCount: 0,
  maxCacheSizeMb: 5120,
  entries: [],
  themes: [],
  isLoading: false,
  isDownloading: false,
  downloadingThemeId: null,
  progressPercent: 0,
  statusMessage: null,

  refreshCacheStatus: async () => {
    set({ isLoading: true });
    try {
      const res = await cloudCacheStatus();
      set({
        totalSizeMb: res.total_size_mb,
        entryCount: res.entry_count,
        maxCacheSizeMb: res.max_cache_size_mb,
        entries: res.entries || [],
        isLoading: false,
      });
    } catch (e) {
      console.warn('cloudCacheStatus failed:', e);
      set({ isLoading: false });
    }
  },

  fetchThemes: async () => {
    try {
      const list = await cloudListThemes();
      set({ themes: list });
    } catch (e) {
      console.warn('cloudListThemes failed:', e);
    }
  },

  downloadTheme: async (themeId: string) => {
    set({
      isDownloading: true,
      downloadingThemeId: themeId,
      statusMessage: t('Đang tải theme {0} từ Cloudflare R2...', themeId),
      progressPercent: 0,
    });
    let unlisten: (() => void) | null = null;
    try {
      if (isTauri) {
        unlisten = await listen<DownloadProgressPayload>('download-progress', (event) => {
          const pct = Math.max(0, Math.min(100, Math.round(event.payload.percent)));
          set({
            progressPercent: pct,
            statusMessage: t('Đang tải theme {0}... ({1}%)', themeId, pct),
          });
        });
      }
      await cloudDownloadTheme(themeId);
      set({
        isDownloading: false,
        downloadingThemeId: null,
        statusMessage: t('✓ Đã tải xong theme {0} về Cache', themeId),
        progressPercent: 100,
      });
      await get().refreshCacheStatus();
      await get().fetchThemes();
      return true;
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({
        isDownloading: false,
        downloadingThemeId: null,
        progressPercent: 0,
        statusMessage: t('Lỗi tải theme: {0}', msg),
      });
      return false;
    } finally {
      unlisten?.();
    }
  },

  applyTheme: async (themeId: string) => {
    set({ statusMessage: t('Đang áp dụng theme {0} từ Cache vào Windows...', themeId) });
    try {
      const applied = await cloudApplyThemeFromCache(themeId);
      set({
        statusMessage: t('✓ Đã áp dụng thành công vào Windows: {0}', applied.join(', ')),
      });
      void syncAfterSystemApply({ wallpaperChanged: applied.includes('wallpaper') });
      return true;
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({ statusMessage: t('Lỗi áp dụng theme: {0}', msg) });
      return false;
    }
  },

  clearCache: async () => {
    set({ isLoading: true, statusMessage: t('Đang dọn dẹp Cache...') });
    try {
      const res = await cloudClearCache();
      set({
        totalSizeMb: res.total_size_mb,
        entryCount: res.entry_count,
        maxCacheSizeMb: res.max_cache_size_mb,
        entries: res.entries || [],
        isLoading: false,
        statusMessage: t('✓ Đã xóa sạch các tệp trong Cache'),
      });
      await get().fetchThemes();
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({ isLoading: false, statusMessage: t('Lỗi xóa cache: {0}', msg) });
    }
  },

  deleteEntry: async (objectKey: string) => {
    try {
      const res = await cloudDeleteCacheEntry(objectKey);
      set({
        totalSizeMb: res.total_size_mb,
        entryCount: res.entry_count,
        maxCacheSizeMb: res.max_cache_size_mb,
        entries: res.entries || [],
      });
      await get().fetchThemes();
    } catch (e) {
      console.warn('deleteEntry failed:', e);
    }
  },

  openCacheDir: async () => {
    try {
      await cloudOpenCacheDir();
    } catch (e) {
      console.warn('openCacheDir failed:', e);
    }
  },

  exportUploadPackage: async () => {
    set({ statusMessage: t('Đang chuẩn bị gói tệp để tải lên Cloudflare R2...') });
    try {
      const path = await cloudExportUploadPackage();
      set({
        statusMessage: t('✓ Đã mở thư mục gói tải lên R2 tại: {0}', path),
      });
      return path;
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({ statusMessage: t('Lỗi chuẩn bị gói R2: {0}', msg) });
      return null;
    }
  },

  fetchManifestFromR2: async () => {
    set({ isLoading: true, statusMessage: t('Đang kết nối Cloudflare R2 để tải theme_manifest.json...') });
    try {
      await cloudFetchManifest();
      set({
        isLoading: false,
        statusMessage: t('✓ Đã đồng bộ manifest thành công từ Cloudflare R2'),
      });
      await get().fetchThemes();
      await get().refreshCacheStatus();
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({
        isLoading: false,
        statusMessage: t('Lỗi kết nối R2: {0}', msg),
      });
    }
  },
}));
