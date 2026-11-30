import { create } from 'zustand';
import { invoke } from '@/lib/invoke';
import { isTauri } from '@/lib/env';
import { useThemeStore } from '@/stores/themeStore';
import { t } from '@/i18n';

export interface ChameleonPalette {
  dominant_hex: string;
  dominant_rgb: [number, number, number];
  dominant_abgr: number;
  colors: string[];
  accent_palette_hex: string[];
  is_dark_image: boolean;
  source_path: string;
}

export interface SoundSchemeInfo {
  id: string;
  name: string;
  description: string;
  is_active: boolean;
  event_count: number;
}

export interface SoundEventStatus {
  event_id: string;
  event_name: string;
  current_path: string;
}

export interface LockScreenStatus {
  current_lockscreen_path: string | null;
  current_wallpaper_path: string | null;
  is_synced: boolean;
}

interface PersonalizationState {
  // Chameleon Engine
  chameleonPalette: ChameleonPalette | null;
  isAnalyzingColors: boolean;
  autoChameleon: boolean;
  setAutoChameleon: (enabled: boolean) => void;
  extractColors: (imagePath?: string) => Promise<ChameleonPalette | null>;
  applyChameleonAccent: (hex: string) => Promise<void>;

  // Windows Sound Schemes
  soundSchemes: SoundSchemeInfo[];
  soundEvents: SoundEventStatus[];
  isLoadingSounds: boolean;
  previewingSound: string | null;
  fetchSoundSchemes: () => Promise<void>;
  applySoundScheme: (schemeId: string) => Promise<void>;
  previewSound: (schemeId: string, eventId: string) => Promise<void>;

  // Lock Screen Sync
  lockscreenStatus: LockScreenStatus | null;
  isLoadingLockscreen: boolean;
  autoLockscreenSync: boolean;
  setAutoLockscreenSync: (enabled: boolean) => void;
  fetchLockscreenStatus: () => Promise<void>;
  syncLockscreenWithWallpaper: () => Promise<string | null>;
  setLockscreenImage: (path: string) => Promise<void>;
}

export const usePersonalizationStore = create<PersonalizationState>((set, get) => ({
  // Chameleon State
  chameleonPalette: null,
  isAnalyzingColors: false,
  autoChameleon: localStorage.getItem('auradesk_auto_chameleon') === 'true',

  setAutoChameleon: (enabled: boolean) => {
    localStorage.setItem('auradesk_auto_chameleon', String(enabled));
    set({ autoChameleon: enabled });
  },

  extractColors: async (imagePath?: string) => {
    set({ isAnalyzingColors: true });
    try {
      if (isTauri) {
        const result = await invoke<ChameleonPalette>('chameleon_extract_colors', {
          imagePath: imagePath || null,
        });
        set({ chameleonPalette: result, isAnalyzingColors: false });

        // Tự động đổi màu nhấn nếu autoChameleon được bật
        if (get().autoChameleon && result.dominant_hex) {
          await get().applyChameleonAccent(result.dominant_hex);
        }
        return result;
      } else {
        // Mock fallback trên browser
        const mock: ChameleonPalette = {
          dominant_hex: '#3B82F6',
          dominant_rgb: [59, 130, 246],
          dominant_abgr: 0xFFF6823B,
          colors: ['#3B82F6', '#10B981', '#F59E0B', '#8B5CF6', '#EC4899'],
          accent_palette_hex: [
            '#93C5FD', '#60A5FA', '#3B82F6', '#2563EB', '#1D4ED8', '#1E40AF', '#1E3A8A', '#F97316'
          ],
          is_dark_image: false,
          source_path: imagePath || 'C:\\Windows\\Web\\Wallpaper\\Windows\\img0.jpg',
        };
        set({ chameleonPalette: mock, isAnalyzingColors: false });
        return mock;
      }
    } catch (err) {
      console.error('Failed to extract colors:', err);
      set({ isAnalyzingColors: false });
      return null;
    }
  },

  applyChameleonAccent: async (hex: string) => {
    try {
      if (isTauri) {
        await invoke('chameleon_apply_accent', { hex, colorPrevalence: 1 });
        await useThemeStore.getState().syncAccentFromSystem();
      }
    } catch (err) {
      console.error('Failed to apply accent color:', err);
    }
  },

  // Sound Schemes State
  soundSchemes: [],
  soundEvents: [],
  isLoadingSounds: false,
  previewingSound: null,

  fetchSoundSchemes: async () => {
    set({ isLoadingSounds: true });
    try {
      if (isTauri) {
        const [schemes, events] = await Promise.all([
          invoke<SoundSchemeInfo[]>('sound_scheme_get_list'),
          invoke<SoundEventStatus[]>('sound_scheme_get_events'),
        ]);
        set({ soundSchemes: schemes, soundEvents: events, isLoadingSounds: false });
      } else {
        set({
          soundSchemes: [
            { id: 'retro_8bit', name: 'Retro Pixel Chiptune', description: t('Âm thanh 8-bit cổ điển vui tươi'), is_active: false, event_count: 6 },
            { id: 'matcha_pastel', name: 'Matcha Zen & Water Drops', description: t('Giọt nước và đàn Kalimba thanh tịnh'), is_active: true, event_count: 6 },
            { id: 'cyber_neon', name: 'Cyberpunk Tech Pulse', description: t('Xung laser công nghệ cao tương lai'), is_active: false, event_count: 6 },
            { id: 'windows_default', name: t('Windows 11 Gốc (Mặc định)'), description: t('Khôi phục âm thanh chuẩn ban đầu'), is_active: false, event_count: 6 },
          ],
          isLoadingSounds: false,
        });
      }
    } catch (err) {
      console.error('Failed to fetch sound schemes:', err);
      set({ isLoadingSounds: false });
    }
  },

  applySoundScheme: async (schemeId: string) => {
    set({ isLoadingSounds: true });
    try {
      if (isTauri) {
        await invoke('sound_scheme_apply', { schemeId });
        await get().fetchSoundSchemes();
      } else {
        set((state) => ({
          soundSchemes: state.soundSchemes.map((s) => ({ ...s, is_active: s.id === schemeId })),
          isLoadingSounds: false,
        }));
      }
    } catch (err) {
      console.error('Failed to apply sound scheme:', err);
      set({ isLoadingSounds: false });
    }
  },

  previewSound: async (schemeId: string, eventId: string) => {
    const key = `${schemeId}:${eventId}`;
    set({ previewingSound: key });
    let objectUrl: string | null = null;
    try {
      if (isTauri) {
        const data = await invoke<number[]>('sound_scheme_get_preview_data', { schemeId, eventId });
        const u8Array = new Uint8Array(data);
        const blob = new Blob([u8Array], { type: 'audio/wav' });
        objectUrl = URL.createObjectURL(blob);
        const urlToRevoke = objectUrl;
        const audio = new Audio(urlToRevoke);
        const cleanup = () => {
          URL.revokeObjectURL(urlToRevoke);
          set({ previewingSound: null });
        };
        audio.onended = cleanup;
        audio.onerror = cleanup;
        await audio.play();
      } else {
        setTimeout(() => set({ previewingSound: null }), 600);
      }
    } catch (err) {
      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
      console.error('Failed to preview sound:', err);
      set({ previewingSound: null });
    }
  },

  // Lock Screen State
  lockscreenStatus: null,
  isLoadingLockscreen: false,
  autoLockscreenSync: localStorage.getItem('auradesk_auto_lockscreen') === 'true',

  setAutoLockscreenSync: (enabled: boolean) => {
    localStorage.setItem('auradesk_auto_lockscreen', String(enabled));
    set({ autoLockscreenSync: enabled });
  },

  fetchLockscreenStatus: async () => {
    set({ isLoadingLockscreen: true });
    try {
      if (isTauri) {
        const status = await invoke<LockScreenStatus>('lockscreen_get_status');
        set({ lockscreenStatus: status, isLoadingLockscreen: false });
      } else {
        set({
          lockscreenStatus: {
            current_lockscreen_path: 'C:\\Windows\\Web\\Screen\\img100.jpg',
            current_wallpaper_path: 'C:\\Windows\\Web\\Wallpaper\\Windows\\img0.jpg',
            is_synced: true,
          },
          isLoadingLockscreen: false,
        });
      }
    } catch (err) {
      console.error('Failed to fetch lockscreen status:', err);
      set({ isLoadingLockscreen: false });
    }
  },

  syncLockscreenWithWallpaper: async () => {
    set({ isLoadingLockscreen: true });
    try {
      if (isTauri) {
        const path = await invoke<string>('lockscreen_sync_with_wallpaper');
        await get().fetchLockscreenStatus();
        return path;
      } else {
        set((state) => ({
          lockscreenStatus: state.lockscreenStatus
            ? { ...state.lockscreenStatus, is_synced: true }
            : null,
          isLoadingLockscreen: false,
        }));
        return 'synced';
      }
    } catch (err) {
      console.error('Failed to sync lockscreen:', err);
      set({ isLoadingLockscreen: false });
      return null;
    }
  },

  setLockscreenImage: async (path: string) => {
    set({ isLoadingLockscreen: true });
    try {
      if (isTauri) {
        await invoke('lockscreen_set_image', { path });
        await get().fetchLockscreenStatus();
      } else {
        set((state) => ({
          lockscreenStatus: state.lockscreenStatus
            ? { ...state.lockscreenStatus, current_lockscreen_path: path }
            : { current_lockscreen_path: path, current_wallpaper_path: null, is_synced: false },
          isLoadingLockscreen: false,
        }));
      }
    } catch (err) {
      console.error('Failed to set lockscreen image:', err);
      set({ isLoadingLockscreen: false });
    }
  },
}));
