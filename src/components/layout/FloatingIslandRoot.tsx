import { useEffect } from 'react';
import type { CSSProperties } from 'react';
import { listen } from '@tauri-apps/api/event';
import { DynamicIsland } from '@/components/layout/DynamicIsland';
import { useTheme } from '@/hooks/useTheme';
import { useWeatherStore } from '@/stores/weatherStore';
import { useSmartContextStore } from '@/stores/smartContextStore';
import type { WeatherResponse } from '@/lib/api';
import { isTauri } from '@/lib/env';

export function FloatingIslandRoot() {
  const { accent, mode, syncAccentFromSystem, syncModeFromSystem } = useTheme();
  const refreshWeather = useWeatherStore((state) => state.refreshWeather);

  useEffect(() => {
    // Đảm bảo HTML/Body trong suốt tuyệt đối trên màn hình Windows Desktop
    document.documentElement.style.background = 'transparent';
    document.body.style.background = 'transparent';
    document.body.style.overflow = 'hidden';

    void syncAccentFromSystem();
    void syncModeFromSystem();
    void refreshWeather();
    void useSmartContextStore.getState().fetchStatus();

    const timer = setInterval(() => void refreshWeather(), 15 * 60 * 1000);
    let cancelled = false;
    const unlisteners: Array<() => void> = [];

    if (isTauri) {
      void listen<{ is_fullscreen: boolean; process_name: string }>(
        'auradesk://game-mode-changed',
        (event) => {
          useSmartContextStore
            .getState()
            .setGameMode(event.payload.is_fullscreen, event.payload.process_name);
        }
      ).then((fn) => {
        if (cancelled) fn();
        else unlisteners.push(fn);
      });

      void listen<WeatherResponse>('weather-updated', (event) => {
        useWeatherStore.getState().applyWeatherPayload(event.payload);
      }).then((fn) => {
        if (cancelled) fn();
        else unlisteners.push(fn);
      });
    }

    return () => {
      cancelled = true;
      clearInterval(timer);
      while (unlisteners.length > 0) {
        unlisteners.pop()?.();
      }
    };
  }, [syncAccentFromSystem, syncModeFromSystem, refreshWeather]);

  const accentStyle = {
    '--accent': `rgb(${accent.r} ${accent.g} ${accent.b})`,
    '--accent-rgb': `${accent.r} ${accent.g} ${accent.b}`,
  } as CSSProperties;

  return (
    <div
      data-theme={mode.toLowerCase()}
      className="w-full h-full bg-transparent overflow-hidden select-none"
      style={accentStyle}
    >
      <DynamicIsland isFloatingStandalone={true} />
    </div>
  );
}
