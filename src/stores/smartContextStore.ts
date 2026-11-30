import { create } from 'zustand';
import { invoke } from '@/lib/invoke';
import { listen } from '@tauri-apps/api/event';
import { isTauri } from '@/lib/env';
import { t } from '@/i18n';

export interface AppProfileRule {
  id: string;
  name: string;
  exe_patterns: string[];
  theme_id: string;
  profile_id?: string | null;
  is_enabled: boolean;
}

export interface SmartContextConfig {
  app_profiles_enabled: boolean;
  game_mode_enabled: boolean;
  oled_care_enabled: boolean;
  oled_idle_minutes: number;
  rules: AppProfileRule[];
}

export interface SmartContextStatus {
  current_foreground_exe: string;
  active_profile_id: string | null;
  is_game_mode: boolean;
  is_oled_hidden: boolean;
  idle_seconds: number;
}

interface SmartContextState {
  config: SmartContextConfig;
  status: SmartContextStatus;
  isLoading: boolean;
  isListening: boolean;

  fetchConfig: () => Promise<void>;
  saveConfig: (newConfig: SmartContextConfig) => Promise<void>;
  fetchStatus: () => Promise<void>;
  toggleAppProfiles: (enabled: boolean) => Promise<void>;
  toggleGameMode: (enabled: boolean) => Promise<void>;
  toggleOledCare: (enabled: boolean) => Promise<void>;
  setOledIdleMinutes: (minutes: number) => Promise<void>;
  toggleRule: (ruleId: string, enabled: boolean) => Promise<void>;
  toggleOledHiddenManual: (hidden: boolean) => Promise<void>;
  setGameMode: (isFullscreen: boolean, processName?: string) => void;
  initListeners: () => () => void;
}

const DEFAULT_CONFIG: SmartContextConfig = {
  app_profiles_enabled: false,
  game_mode_enabled: false,
  oled_care_enabled: false,
  oled_idle_minutes: 5,
  rules: [
    {
      id: 'coding',
      name: t('Lập trình & Terminal (Obsidian / Matrix)'),
      exe_patterns: ['code.exe', 'cursor.exe', 'windowsterminal.exe', 'powershell.exe', 'cmd.exe'],
      theme_id: 'obsidian-moon',
      is_enabled: true,
    },
    {
      id: 'office',
      name: t('Văn phòng & Soạn thảo (Minimalist Paper)'),
      exe_patterns: ['winword.exe', 'excel.exe', 'powerpnt.exe', 'notion.exe', 'acrobat.exe'],
      theme_id: 'minimalist-paper',
      is_enabled: true,
    },
    {
      id: 'chill',
      name: t('Thư giãn & Lo-Fi (Lo-Fi Sunset)'),
      exe_patterns: ['spotify.exe', 'chrome.exe', 'msedge.exe', 'firefox.exe'],
      theme_id: 'lofi-sunset',
      is_enabled: false,
    },
  ],
};

export const useSmartContextStore = create<SmartContextState>((set, get) => ({
  config: DEFAULT_CONFIG,
  status: {
    current_foreground_exe: 'explorer.exe',
    active_profile_id: null,
    is_game_mode: false,
    is_oled_hidden: false,
    idle_seconds: 0,
  },
  isLoading: false,
  isListening: false,

  fetchConfig: async () => {
    set({ isLoading: true });
    try {
      if (isTauri) {
        const config = await invoke<SmartContextConfig>('smart_context_get_config');
        set({ config, isLoading: false });
      } else {
        set({ isLoading: false });
      }
    } catch (err) {
      console.error('Failed to fetch smart context config:', err);
      set({ isLoading: false });
    }
  },

  saveConfig: async (newConfig: SmartContextConfig) => {
    set({ config: newConfig });
    try {
      if (isTauri) {
        await invoke('smart_context_save_config', { config: newConfig });
      }
    } catch (err) {
      console.error('Failed to save smart context config:', err);
    }
  },

  fetchStatus: async () => {
    try {
      if (isTauri) {
        const status = await invoke<SmartContextStatus>('smart_context_get_status');
        set({ status });
      }
    } catch (err) {
      console.error('Failed to fetch smart context status:', err);
    }
  },

  toggleAppProfiles: async (enabled: boolean) => {
    const newConfig = { ...get().config, app_profiles_enabled: enabled };
    await get().saveConfig(newConfig);
  },

  toggleGameMode: async (enabled: boolean) => {
    const newConfig = { ...get().config, game_mode_enabled: enabled };
    await get().saveConfig(newConfig);
  },

  toggleOledCare: async (enabled: boolean) => {
    const newConfig = { ...get().config, oled_care_enabled: enabled };
    await get().saveConfig(newConfig);
  },

  setOledIdleMinutes: async (minutes: number) => {
    const newConfig = { ...get().config, oled_idle_minutes: minutes };
    await get().saveConfig(newConfig);
  },

  toggleRule: async (ruleId: string, enabled: boolean) => {
    const newRules = get().config.rules.map((r) =>
      r.id === ruleId ? { ...r, is_enabled: enabled } : r
    );
    await get().saveConfig({ ...get().config, rules: newRules });
  },

  toggleOledHiddenManual: async (hidden: boolean) => {
    try {
      if (isTauri) {
        await invoke('smart_context_set_oled_icons_hidden', { hidden });
      }
      set((state) => ({ status: { ...state.status, is_oled_hidden: hidden } }));
    } catch (err) {
      console.error('Failed to toggle oled hidden icons:', err);
    }
  },

  setGameMode: (isFullscreen: boolean, processName?: string) => {
    set((state) => ({
      status: {
        ...state.status,
        is_game_mode: isFullscreen,
        current_foreground_exe: processName || state.status.current_foreground_exe,
      },
    }));
  },

  initListeners: () => {
    if (!isTauri || get().isListening) return () => {};
    set({ isListening: true });

    // Dùng cờ cancelled để chống rò rỉ listener trong React StrictMode khi unmount xảy ra trước khi await listen() xong
    let cancelled = false;
    const unlisteners: Array<() => void> = [];

    const register = (promise: Promise<() => void>) => {
      void promise
        .then((unlisten) => {
          if (cancelled) {
            unlisten();
          } else {
            unlisteners.push(unlisten);
          }
        })
        .catch((err) => {
          console.warn('SmartContext listen failed:', err);
        });
    };

    register(
      listen<{ is_fullscreen: boolean; process_name: string }>(
        'auradesk://game-mode-changed',
        (event) => {
          // Ẩn/hiện cửa sổ Floating Island do backend Rust xử lý trực tiếp ngay cả khi cửa sổ chính thu xuống khay
          get().setGameMode(event.payload.is_fullscreen, event.payload.process_name);
        }
      )
    );

    register(
      listen<{ is_hidden: boolean; idle_seconds: number }>(
        'auradesk://oled-care-state',
        (event) => {
          set((state) => ({
            status: {
              ...state.status,
              is_oled_hidden: event.payload.is_hidden,
              idle_seconds: event.payload.idle_seconds,
            },
          }));
        }
      )
    );

    return () => {
      cancelled = true;
      while (unlisteners.length > 0) {
        const fn = unlisteners.pop();
        fn?.();
      }
      set({ isListening: false });
    };
  },
}));
