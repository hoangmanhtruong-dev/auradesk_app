import { create } from 'zustand';
import { weatherGetCurrent, type WeatherResponse } from '@/lib/api';

export interface WeatherState {
  temperatureC: number;
  state: 'morning' | 'day' | 'evening' | 'night' | 'rain';
  isDay: boolean;
  lastUpdated: string;
  attribution: string;
  isLoading: boolean;
  error: string | null;
  /** `force = true` gọi API ngay; mặc định đọc cache backend (scheduler nền tự cập nhật). */
  refreshWeather: (force?: boolean) => Promise<void>;
  applyWeatherPayload: (res: WeatherResponse) => void;
}

export const useWeatherStore = create<WeatherState>((set, get) => ({
  temperatureC: 0,
  state: 'day',
  isDay: true,
  lastUpdated: '',
  attribution: '',
  isLoading: false,
  error: null,

  applyWeatherPayload: (res) => {
    set({
      temperatureC: res.temperature_c,
      state: res.state.toLowerCase() as WeatherState['state'],
      isDay: res.is_day,
      lastUpdated: res.last_updated,
      attribution: res.attribution ?? '',
      isLoading: false,
      error: null,
    });
  },

  refreshWeather: async (force = false) => {
    set({ isLoading: true, error: null });
    try {
      get().applyWeatherPayload(await weatherGetCurrent(force));
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      set({ isLoading: false, error: message });
    }
  },
}));
