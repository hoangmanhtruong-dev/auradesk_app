import { create } from 'zustand';
import { invoke } from '@/lib/invoke';
import { isTauri } from '@/lib/env';
import { t } from '@/i18n';

export interface BentoWidgetsConfig {
  is_enabled: boolean;
  flipclock_enabled: boolean;
  weather_enabled: boolean;
  quick_note_enabled: boolean;
  pomodoro_enabled: boolean;
  quick_note_text: string;
  opacity: number;
}

interface WidgetsState {
  config: BentoWidgetsConfig;
  isActive: boolean;
  isLoading: boolean;

  fetchConfig: () => Promise<void>;
  applyConfig: (config: BentoWidgetsConfig) => void;
  setIsActive: (active: boolean) => void;
  saveConfig: (newConfig: BentoWidgetsConfig) => Promise<void>;
  toggleDesktopLayer: (enable: boolean) => Promise<void>;
  checkIsActive: () => Promise<void>;
  pinToBottom: () => Promise<void>;
  updateConfig: (partial: Partial<BentoWidgetsConfig>) => Promise<void>;
  setQuickNoteText: (text: string) => Promise<void>;
}

const DEFAULT_CONFIG: BentoWidgetsConfig = {
  is_enabled: false,
  flipclock_enabled: true,
  weather_enabled: true,
  quick_note_enabled: true,
  pomodoro_enabled: true,
  quick_note_text: t('Ghi chú nhanh trên Desktop AuraDesk...'),
  opacity: 0.95,
};

export const useWidgetsStore = create<WidgetsState>((set, get) => ({
  config: DEFAULT_CONFIG,
  isActive: false,
  isLoading: false,

  fetchConfig: async () => {
    set({ isLoading: true });
    try {
      if (isTauri) {
        const config = await invoke<BentoWidgetsConfig>('widgets_get_config');
        set({ config, isLoading: false });
      } else {
        set({ isLoading: false });
      }
    } catch (err) {
      console.error('Failed to fetch widgets config:', err);
      set({ isLoading: false });
    }
  },

  applyConfig: (config: BentoWidgetsConfig) => {
    set({ config });
  },

  setIsActive: (active: boolean) => {
    set({ isActive: active });
  },

  saveConfig: async (newConfig: BentoWidgetsConfig) => {
    set({ config: newConfig });
    try {
      if (isTauri) {
        await invoke('widgets_save_config', { config: newConfig });
      }
    } catch (err) {
      console.error('Failed to save widgets config:', err);
    }
  },

  toggleDesktopLayer: async (enable: boolean) => {
    set({ isLoading: true });
    try {
      if (isTauri) {
        const active = await invoke<boolean>('widgets_toggle_desktop_layer', { enable });
        set((state) => ({
          isActive: active,
          config: { ...state.config, is_enabled: active },
          isLoading: false,
        }));
      } else {
        set((state) => ({
          isActive: enable,
          config: { ...state.config, is_enabled: enable },
          isLoading: false,
        }));
      }
    } catch (err) {
      console.error('Failed to toggle desktop widgets:', err);
      set({ isLoading: false });
    }
  },

  checkIsActive: async () => {
    try {
      if (isTauri) {
        const active = await invoke<boolean>('widgets_is_active');
        set({ isActive: active });
      }
    } catch (err) {
      console.error('Failed to check widgets active status:', err);
    }
  },

  pinToBottom: async () => {
    try {
      if (isTauri) {
        await invoke('widgets_pin_to_bottom');
      }
    } catch (err) {
      console.error('Failed to pin widgets to bottom:', err);
    }
  },

  updateConfig: async (partial: Partial<BentoWidgetsConfig>) => {
    const updated = { ...get().config, ...partial };
    await get().saveConfig(updated);
  },

  setQuickNoteText: async (text: string) => {
    const updated = { ...get().config, quick_note_text: text };
    await get().saveConfig(updated);
  },
}));
