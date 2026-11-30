import { useShallow } from 'zustand/react/shallow';
import { useThemeStore } from '@/stores/themeStore';

export function useTheme() {
  const state = useThemeStore(
    useShallow((s) => ({
      mode: s.mode,
      accentR: s.accentR,
      accentG: s.accentG,
      accentB: s.accentB,
      accentA: s.accentA,
      colorPrevalence: s.colorPrevalence,
      wallpaperPath: s.wallpaperPath,
      isLoading: s.isLoading,
      error: s.error,
      setMode: s.setMode,
      setAccent: s.setAccent,
      syncModeFromSystem: s.syncModeFromSystem,
      syncAccentFromSystem: s.syncAccentFromSystem,
      syncAllFromSystem: s.syncAllFromSystem,
      setWallpaper: s.setWallpaper,
      setWallpaperPathLocal: s.setWallpaperPathLocal,
      refreshWallpaper: s.refreshWallpaper,
    }))
  );

  return {
    mode: state.mode,
    accent: {
      r: state.accentR,
      g: state.accentG,
      b: state.accentB,
      a: state.accentA,
      prevalence: state.colorPrevalence,
    },
    wallpaperPath: state.wallpaperPath,
    isLoading: state.isLoading,
    error: state.error,
    setMode: state.setMode,
    setAccent: state.setAccent,
    syncModeFromSystem: state.syncModeFromSystem,
    syncAccentFromSystem: state.syncAccentFromSystem,
    syncAllFromSystem: state.syncAllFromSystem,
    setWallpaper: state.setWallpaper,
    setWallpaperPathLocal: state.setWallpaperPathLocal,
    refreshWallpaper: state.refreshWallpaper,
  };
}
