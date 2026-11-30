import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import { isTauri } from '@/lib/env';
import {
  themeGetAccent,
  themeGetMode,
  themeSet,
  themeSetAccent,
  themeSetWallpaper,
  wallpaperGetCurrent,
  type ThemeMode,
  type AccentColorRequest,
} from '@/lib/api';

export interface ThemeState {
  mode: ThemeMode;
  accentR: number;
  accentG: number;
  accentB: number;
  accentA: number;
  colorPrevalence: number;
  wallpaperPath: string;
  isLoading: boolean;
  error: string | null;
  setMode: (mode: ThemeMode) => Promise<void>;
  setAccent: (req: AccentColorRequest) => Promise<void>;
  syncModeFromSystem: () => Promise<void>;
  syncAccentFromSystem: () => Promise<void>;
  syncAllFromSystem: () => Promise<void>;
  setWallpaper: (path: string) => Promise<void>;
  setWallpaperPathLocal: (path: string) => void;
  refreshWallpaper: () => Promise<void>;
}

function toMessage(err: unknown) {
  return err instanceof Error ? err.message : String(err);
}

export const useThemeStore = create<ThemeState>()(
  persist(
    (set, get) => ({
      mode: 'Dark',
      accentR: 0,
      accentG: 120,
      accentB: 215,
      accentA: 255,
      colorPrevalence: 1,
      wallpaperPath: '',
      isLoading: false,
      error: null,

      setMode: async (mode: ThemeMode) => {
        set({ mode, isLoading: true, error: null });
        if (!isTauri) {
          set({ isLoading: false });
          return;
        }
        try {
          await themeSet(mode);
          set({ error: null });
        } catch (err) {
          console.error('theme_set failed', err);
          set({ error: toMessage(err) });
        } finally {
          set({ isLoading: false });
        }
      },

      syncModeFromSystem: async () => {
        if (!isTauri) return;
        try {
          const mode = await themeGetMode();
          set({ mode, error: null });
        } catch (err) {
          console.warn('theme_get_mode failed', err);
        }
      },

      setAccent: async (req: AccentColorRequest) => {
        set({
          accentR: req.r,
          accentG: req.g,
          accentB: req.b,
          accentA: req.a,
          colorPrevalence: req.color_prevalence,
          isLoading: true,
        });
        if (!isTauri) {
          set({ isLoading: false, error: null });
          return;
        }
        try {
          await themeSetAccent(req);
          set({ error: null });
        } catch (err) {
          console.warn('theme_set_accent failed', err);
          set({ error: toMessage(err) });
        } finally {
          set({ isLoading: false });
        }
      },

      syncAccentFromSystem: async () => {
        if (!isTauri) return;
        try {
          const res = await themeGetAccent();
          set({
            accentR: res.r,
            accentG: res.g,
            accentB: res.b,
            accentA: res.a,
            colorPrevalence: res.color_prevalence,
            error: null,
          });
        } catch (err) {
          console.warn('theme_get_accent failed', err);
          set({ error: toMessage(err) });
        }
      },

      syncAllFromSystem: async () => {
        if (!isTauri) return;
        await Promise.all([
          get().syncModeFromSystem(),
          get().syncAccentFromSystem(),
          get().refreshWallpaper(),
        ]);
      },

      setWallpaper: async (path: string) => {
        if (!isTauri) {
          set({ wallpaperPath: path });
          return;
        }
        set({ isLoading: true });
        try {
          await themeSetWallpaper(path);
          set({ wallpaperPath: path, error: null });
        } catch (err) {
          console.warn('theme_set_wallpaper failed', err);
          set({ error: toMessage(err) });
        } finally {
          set({ isLoading: false });
        }
      },

      // Cập nhật đường dẫn hình nền cục bộ trong store mà KHÔNG gọi lại `theme_set_wallpaper`
      // (tránh ghi đè `undo_state.json` sau khi `wallpaper_pick_file` / `wallpaper_set_from_url` đã áp dụng).
      setWallpaperPathLocal: (path: string) => {
        set({ wallpaperPath: path, error: null });
      },

      refreshWallpaper: async () => {
        set({ isLoading: true });
        try {
          const res = await wallpaperGetCurrent();
          set({ wallpaperPath: res.path, isLoading: false });
        } catch {
          set({ isLoading: false });
        }
      },
    }),
    {
      name: 'auradesk-theme-storage',
      // Không bao giờ persist trạng thái tạm `isLoading` hay `error` vào localStorage
      partialize: (state) => ({
        mode: state.mode,
        accentR: state.accentR,
        accentG: state.accentG,
        accentB: state.accentB,
        accentA: state.accentA,
        colorPrevalence: state.colorPrevalence,
        wallpaperPath: state.wallpaperPath,
      }),
    }
  )
);
