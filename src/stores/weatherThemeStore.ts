import { create } from 'zustand';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { t } from '@/i18n';
import {
  type WeatherThemeConfig,
  type WeatherProfileDto,
  weatherGetConfig,
  weatherSaveConfig,
  weatherGetProfiles,
  weatherApplyProfile,
  weatherSyncNow,
} from '@/lib/api';

export interface CityPreset {
  name: string;
  localityName?: string | null;
  latitude: number;
  longitude: number;
  timezone: string;
}

export const CITY_PRESETS: CityPreset[] = [
  { name: 'Hà Nội', latitude: 21.0285, longitude: 105.8542, timezone: 'Asia/Ho_Chi_Minh' },
  { name: 'TP. Hồ Chí Minh', latitude: 10.8231, longitude: 106.6297, timezone: 'Asia/Ho_Chi_Minh' },
  { name: 'Đà Nẵng', latitude: 16.0544, longitude: 108.2022, timezone: 'Asia/Ho_Chi_Minh' },
  { name: 'Hải Phòng', latitude: 20.8449, longitude: 106.6881, timezone: 'Asia/Ho_Chi_Minh' },
  { name: 'Cần Thơ', latitude: 10.0452, longitude: 105.7469, timezone: 'Asia/Ho_Chi_Minh' },
  { name: 'Tokyo', latitude: 35.6762, longitude: 139.6503, timezone: 'Asia/Tokyo' },
  { name: 'Seoul', latitude: 37.5665, longitude: 126.9780, timezone: 'Asia/Seoul' },
  { name: 'Singapore', latitude: 1.3521, longitude: 103.8198, timezone: 'Asia/Singapore' },
  { name: 'Paris', latitude: 48.8566, longitude: 2.3522, timezone: 'Europe/Paris' },
  { name: 'London', latitude: 51.5074, longitude: -0.1278, timezone: 'Europe/London' },
  { name: 'New York', latitude: 40.7128, longitude: -74.0060, timezone: 'America/New_York' },
];

export interface WeatherThemeState {
  config: WeatherThemeConfig | null;
  profiles: WeatherProfileDto[];
  isLoading: boolean;
  isApplying: boolean;
  statusMessage: string | null;
  fetchConfig: () => Promise<void>;
  updateConfig: (patch: Partial<WeatherThemeConfig>) => Promise<void>;
  fetchProfiles: () => Promise<void>;
  applyProfile: (stateId: string) => Promise<boolean>;
  syncNow: () => Promise<boolean>;
  selectCity: (preset: CityPreset) => Promise<void>;
}

export const useWeatherThemeStore = create<WeatherThemeState>((set, get) => ({
  config: null,
  profiles: [],
  isLoading: false,
  isApplying: false,
  statusMessage: null,

  fetchConfig: async () => {
    try {
      const cfg = await weatherGetConfig();
      set({ config: cfg });
    } catch (e) {
      console.warn('weatherGetConfig error:', e);
    }
  },

  updateConfig: async (patch) => {
    const current = get().config;
    if (!current) return;
    const next = { ...current, ...patch };
    set({ config: next });
    try {
      await weatherSaveConfig(next);
      await get().fetchProfiles();
    } catch (e) {
      console.error('weatherSaveConfig error:', e);
    }
  },

  fetchProfiles: async () => {
    try {
      const list = await weatherGetProfiles();
      set({ profiles: list });
    } catch (e) {
      console.warn('weatherGetProfiles error:', e);
    }
  },

  applyProfile: async (stateId) => {
    set({ isApplying: true, statusMessage: t('Đang áp dụng giao diện {0}...', stateId) });
    try {
      const res = await weatherApplyProfile(stateId);
      if (res.success) {
        set({
          isApplying: false,
          statusMessage: t('Đã áp dụng thành công giao diện thời tiết: {0}', res.applied_items.join(', ')),
        });
        await get().fetchConfig();
        await get().fetchProfiles();
        void syncAfterSystemApply({ wallpaperChanged: res.applied_items.includes('wallpaper') });
        return true;
      }
      set({ isApplying: false, statusMessage: t('Lỗi: Áp dụng thất bại') });
      return false;
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({ isApplying: false, statusMessage: t('Lỗi: {0}', msg) });
      return false;
    }
  },

  syncNow: async () => {
    set({ isApplying: true, statusMessage: t('Đang lấy thời tiết thực tế và áp dụng giao diện...') });
    try {
      const res = await weatherSyncNow();
      if (res.success) {
        set({
          isApplying: false,
          statusMessage: t('Đã đồng bộ thời tiết ({0}): {1}', res.state, res.applied_items.join(', ')),
        });
        await get().fetchConfig();
        await get().fetchProfiles();
        void syncAfterSystemApply({ wallpaperChanged: res.applied_items.includes('wallpaper') });
        return true;
      }
      set({ isApplying: false, statusMessage: t('Lỗi: Đồng bộ thất bại') });
      return false;
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      set({ isApplying: false, statusMessage: t('Lỗi: {0}', msg) });
      return false;
    }
  },

  selectCity: async (preset) => {
    await get().updateConfig({
      city_name: preset.name,
      locality_name: preset.localityName ?? null,
      latitude: preset.latitude,
      longitude: preset.longitude,
      timezone: preset.timezone,
    });
  },
}));
