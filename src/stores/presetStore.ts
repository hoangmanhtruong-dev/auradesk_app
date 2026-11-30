import { create } from 'zustand';
import { presetList, presetSaveCurrent, presetApply, presetDelete } from '@/lib/api';
import type { UserPreset } from '@/lib/api';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { t } from '@/i18n';
import { useCatalogStore } from './catalogStore';
import { useLibraryPrefsStore } from './libraryPrefsStore';

interface PresetState {
  presets: UserPreset[];
  isLoading: boolean;
  isSaving: boolean;
  message: string | null;
  error: string | null;
  fetchPresets: () => Promise<void>;
  saveCurrentAsPreset: (name: string, includeWidgets?: boolean) => Promise<boolean>;
  applyPreset: (id: string) => Promise<boolean>;
  deletePreset: (id: string) => Promise<void>;
  clearMessage: () => void;
}

export const usePresetStore = create<PresetState>((set, get) => ({
  presets: [],
  isLoading: false,
  isSaving: false,
  message: null,
  error: null,

  fetchPresets: async () => {
    set({ isLoading: true });
    try {
      const presets = await presetList();
      set({ presets, isLoading: false });
    } catch (err) {
      set({ isLoading: false, error: String(err) });
    }
  },

  saveCurrentAsPreset: async (name: string, includeWidgets = false) => {
    set({ isSaving: true, error: null, message: null });
    try {
      const preset = await presetSaveCurrent(name, includeWidgets);
      set((state) => ({
        // Khớp dedupe theo cả `id` và `name` (Rust ghi đè theo `name` nên UI không còn bản ghi ma)
        presets: [
          ...state.presets.filter((p) => p.id !== preset.id && p.name !== preset.name),
          preset,
        ],
        isSaving: false,
        message: t('Đã lưu preset "{0}" thành công!', preset.name),
      }));
      return true;
    } catch (err) {
      set({ isSaving: false, error: String(err) });
      return false;
    }
  },

  applyPreset: async (id: string) => {
    set({ isLoading: true, error: null, message: null });
    try {
      await presetApply(id);
      const target = get().presets.find((p) => p.id === id);
      set({
        isLoading: false,
        message: t('Đã áp dụng preset "{0}" vào Windows!', target?.name ?? id),
      });
      useCatalogStore.setState({ hasUndo: true });
      useLibraryPrefsStore.getState().setActiveCollection(null);
      void syncAfterSystemApply({
        wallpaperChanged: Boolean(target?.wallpaper_path),
        skipAutoHooks: Boolean(target?.desktop),
      });
      return true;
    } catch (err) {
      set({ isLoading: false, error: String(err) });
      return false;
    }
  },

  deletePreset: async (id: string) => {
    try {
      await presetDelete(id);
      set((state) => ({
        presets: state.presets.filter((p) => p.id !== id),
      }));
    } catch (err) {
      set({ error: String(err) });
    }
  },

  clearMessage: () => set({ message: null, error: null }),
}));
