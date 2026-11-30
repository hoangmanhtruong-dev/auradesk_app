import { create } from 'zustand';
import { toast } from '@/stores/toastStore';
import { useLibraryPrefsStore } from '@/stores/libraryPrefsStore';
import { catalogLoad, catalogApplyCollection, catalogApplySingleAsset, appUndoApply, appHasUndo } from '@/lib/api';
import type { ApplyCollectionRequest, ApplySingleAssetRequest, RestoreReport } from '@/lib/api';
import type { CatalogManifest, CollectionItem, AssetItem } from '@/types/catalog';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { t } from '@/i18n';

export type GalleryTab = 'collections' | 'colors' | 'wallpapers' | 'cursors' | 'icons';
export type ModeFilter = 'all' | 'Dark' | 'Light';

interface ActivePreviewState {
  title: string;
  wallpaperPath?: string;
  accentHex?: string;
  mode?: 'Dark' | 'Light' | string;
  cursorId?: string;
  iconId?: string;
}

interface CatalogState {
  manifest: CatalogManifest | null;
  loading: boolean;
  error: string | null;
  activeTab: GalleryTab;
  searchQuery: string;
  modeFilter: ModeFilter;
  selectedCollection: CollectionItem | null;
  previewState: ActivePreviewState | null;

  // Apply & Undo state
  isApplying: boolean;
  applyMessage: string | null;
  applyError: string | null;
  hasUndo: boolean;

  loadCatalog: () => Promise<void>;
  setActiveTab: (tab: GalleryTab) => void;
  setSearchQuery: (query: string) => void;
  setModeFilter: (filter: ModeFilter) => void;
  selectCollectionForPreview: (collection: CollectionItem) => void;
  clearPreview: () => void;
  getAssetById: (id: string) => AssetItem | undefined;

  applyCollection: (req: ApplyCollectionRequest) => Promise<boolean>;
  applySingleAsset: (req: ApplySingleAssetRequest) => Promise<boolean>;
  undoLastApply: () => Promise<RestoreReport | null>;
  checkHasUndo: () => Promise<void>;
  clearApplyStatus: () => void;
}

const APPLIED_LABELS: Record<string, string> = {
  theme: t('chế độ sáng/tối'),
  mode: t('chế độ sáng/tối'),
  accent: t('màu nhấn'),
  color: t('màu nhấn'),
  wallpaper: t('hình nền'),
  cursor: t('bộ con trỏ'),
  icon: t('icon thư mục'),
  folder: t('icon thư mục'),
  folder_icon: t('icon thư mục'),
};

function describeAppliedItems(items: string[]): string {
  const labels = [...new Set(items.map((i) => APPLIED_LABELS[i.toLowerCase()] ?? i))];
  return labels.length > 0 ? labels.join(', ') : t('bộ phối');
}

function undoAction() {
  return { label: t('Hoàn tác'), run: () => useCatalogStore.getState().undoLastApply() };
}

export const useCatalogStore = create<CatalogState>((set, get) => ({
  manifest: null,
  loading: false,
  error: null,
  activeTab: 'collections',
  searchQuery: '',
  modeFilter: 'all',
  selectedCollection: null,
  previewState: null,

  isApplying: false,
  applyMessage: null,
  applyError: null,
  hasUndo: false,

  loadCatalog: async () => {
    if (get().manifest && !get().error) return;
    set({ loading: true, error: null });
    try {
      const manifest = await catalogLoad();
      set({ manifest, loading: false });
      if (!get().selectedCollection && manifest.collections.length > 0) {
        get().selectCollectionForPreview(manifest.collections[0]);
      }
      await get().checkHasUndo();
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : String(err),
        loading: false,
      });
    }
  },

  setActiveTab: (activeTab) => set({ activeTab }),
  setSearchQuery: (searchQuery) => set({ searchQuery }),
  setModeFilter: (modeFilter) => set({ modeFilter }),

  selectCollectionForPreview: (collection) => {
    const assets = get().manifest?.assets ?? [];
    const wpAsset = assets.find((a) => a.id === collection.wallpaper);

    set({
      selectedCollection: collection,
      previewState: {
        title: collection.name,
        wallpaperPath: wpAsset?.path,
        accentHex: collection.color,
        mode: collection.mode,
        cursorId: collection.cursor,
        iconId: collection.icon,
      },
    });
  },

  clearPreview: () => set({ selectedCollection: null, previewState: null }),

  getAssetById: (id: string) => {
    return get().manifest?.assets.find((a) => a.id === id);
  },

  checkHasUndo: async () => {
    try {
      const has = await appHasUndo();
      set({ hasUndo: has });
    } catch {
      set({ hasUndo: false });
    }
  },

  applyCollection: async (req: ApplyCollectionRequest) => {
    set({ isApplying: true, applyMessage: null, applyError: null });
    try {
      const res = await catalogApplyCollection(req);
      set({
        isApplying: false,
        applyMessage: t('Đã áp dụng thành công bộ sưu tập! ({0})', res.applied_items.join(', ')),
        hasUndo: true,
      });
      useLibraryPrefsStore.getState().setActiveCollection(req.collection_id);
      toast.success(t('Đã áp dụng: {0}.', describeAppliedItems(res.applied_items)), undoAction());
      void syncAfterSystemApply({ wallpaperChanged: res.applied_items.includes('wallpaper') });
      return true;
    } catch (err) {
      set({
        isApplying: false,
        applyError: err instanceof Error ? err.message : String(err),
      });
      return false;
    }
  },

  applySingleAsset: async (req: ApplySingleAssetRequest) => {
    set({ isApplying: true, applyMessage: null, applyError: null });
    try {
      await catalogApplySingleAsset(req);
      set({
        isApplying: false,
        applyMessage: t('Đã áp dụng thành phần "{0}" vào Windows!', req.asset_type),
        hasUndo: true,
      });
      useLibraryPrefsStore.getState().setActiveCollection(null);
      toast.success(t('Đã áp dụng {0}.', describeAppliedItems([req.asset_type])), undoAction());
      void syncAfterSystemApply({ wallpaperChanged: req.asset_type === 'wallpaper' });
      return true;
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      set({ isApplying: false, applyError: message });
      toast.error(message);
      return false;
    }
  },

  undoLastApply: async () => {
    set({ isApplying: true, applyMessage: null, applyError: null });
    try {
      const report = await appUndoApply();
      if (report.success) {
        set({
          isApplying: false,
          applyMessage: t('Đã hoàn tác (Undo) thành công về trạng thái trước đó!'),
          hasUndo: false,
        });
        useLibraryPrefsStore.getState().setActiveCollection(null);
        toast.success(t('Đã hoàn tác về trạng thái trước đó.'));
      } else {
        set({
          isApplying: false,
          applyError: t('Hoàn tác một phần. Không khôi phục được: {0}', report.failed_items.join('; ')),
          hasUndo: true,
        });
        toast.error(t('Hoàn tác chưa trọn vẹn: {0}', report.failed_items.join('; ')));
      }
      void syncAfterSystemApply({ skipAutoHooks: true });
      return report;
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      set({ isApplying: false, applyError: message });
      toast.error(t('Không hoàn tác được: {0}', message));
      return null;
    }
  },

  clearApplyStatus: () => set({ applyMessage: null, applyError: null }),
}));
