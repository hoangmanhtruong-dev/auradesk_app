import { create } from 'zustand';
import { invoke } from '@/lib/invoke';
import { isTauri } from '@/lib/env';
import { t } from '@/i18n';

export interface AuraPackManifest {
  schema_version: string;
  id: string;
  name: string;
  author: string;
  description: string;
  created_at: number;
  theme_mode: string;
  accent_hex: string;
  sound_scheme_id?: string | null;
  cursor_pack_id?: string | null;
  folder_icon_id?: string | null;
  has_wallpaper_asset: boolean;
}

export interface AuraPackImportResult {
  manifest: AuraPackManifest;
  extracted_wallpaper_path: string | null;
  pack_file_path: string;
}

interface AuraPackState {
  importedPack: AuraPackImportResult | null;
  isExporting: boolean;
  isImporting: boolean;
  isApplying: boolean;
  statusMessage: string | null;
  errorMessage: string | null;

  exportPack: (manifest: AuraPackManifest, wallpaperFilePath?: string | null) => Promise<string | null>;
  importPack: () => Promise<AuraPackImportResult | null>;
  applyImportedPack: () => Promise<boolean>;
  clearImportedPack: () => void;
}

export const useAuraPackStore = create<AuraPackState>((set, get) => ({
  importedPack: null,
  isExporting: false,
  isImporting: false,
  isApplying: false,
  statusMessage: null,
  errorMessage: null,

  exportPack: async (manifest, wallpaperFilePath) => {
    set({ isExporting: true, errorMessage: null, statusMessage: null });
    try {
      if (isTauri) {
        const outPath = await invoke<string>('aurapack_export', {
          manifest,
          wallpaperFilePath: wallpaperFilePath || null,
        });
        set({ isExporting: false, statusMessage: t('Đã xuất gói thành công: {0}', outPath) });
        return outPath;
      } else {
        set({ isExporting: false, statusMessage: t('Chế độ xem trước: đã xuất file giả lập.') });
        return 'mock-export.aurapack';
      }
    } catch (err) {
      const msg = String(err);
      if (!msg.includes(t('hủy'))) {
        set({ isExporting: false, errorMessage: t('Lỗi xuất gói: {0}', msg) });
      } else {
        set({ isExporting: false });
      }
      return null;
    }
  },

  importPack: async () => {
    set({ isImporting: true, errorMessage: null, statusMessage: null });
    try {
      if (isTauri) {
        const result = await invoke<AuraPackImportResult>('aurapack_import');
        set({
          importedPack: result,
          isImporting: false,
          statusMessage: t('Đã nạp gói: {0}', result.manifest.name),
        });
        return result;
      } else {
        const mock: AuraPackImportResult = {
          manifest: {
            schema_version: '1.0',
            id: 'community-cyber-pack',
            name: 'Cyberpunk Neon Studio',
            author: 'AuraDesk Community',
            description: t('Gói phối màu tương lai Neon Cyberpunk kèm âm thanh laser 8-bit'),
            created_at: Date.now(),
            theme_mode: 'Dark',
            accent_hex: '#F43F5E',
            sound_scheme_id: 'cyber_neon',
            has_wallpaper_asset: true,
          },
          extracted_wallpaper_path: null,
          pack_file_path: 'C:\\Downloads\\cyber-pack.aurapack',
        };
        set({ importedPack: mock, isImporting: false, statusMessage: t('Đã nạp gói giả lập.') });
        return mock;
      }
    } catch (err) {
      const msg = String(err);
      if (!msg.includes(t('hủy'))) {
        set({ isImporting: false, errorMessage: t('Lỗi nạp gói: {0}', msg) });
      } else {
        set({ isImporting: false });
      }
      return null;
    }
  },

  applyImportedPack: async () => {
    const pack = get().importedPack;
    if (!pack) return false;

    set({ isApplying: true, errorMessage: null });
    try {
      if (isTauri) {
        await invoke('aurapack_apply', {
          manifest: pack.manifest,
          extractedWallpaperPath: pack.extracted_wallpaper_path,
        });
      }
      set({
        isApplying: false,
        statusMessage: t('Đã áp dụng toàn bộ gói {0} vào Windows thành công!', pack.manifest.name),
      });
      return true;
    } catch (err) {
      set({ isApplying: false, errorMessage: t('Lỗi áp dụng gói: {0}', String(err)) });
      return false;
    }
  },

  clearImportedPack: () => {
    set({ importedPack: null, statusMessage: null, errorMessage: null });
  },
}));
