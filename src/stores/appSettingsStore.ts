import { create } from 'zustand';
import { settingsGet, settingsSave, type AppSettings } from '@/lib/api';
import { isTauri } from '@/lib/env';

interface AppSettingsState {
  settings: AppSettings | null;
  load: () => Promise<void>;
  /** Gộp thay đổi vào bản đầy đủ rồi lưu (backend nhận toàn bộ AppSettings). Lỗi → giữ bản cũ và ném lỗi. */
  update: (patch: Partial<AppSettings>) => Promise<void>;
}

export const useAppSettingsStore = create<AppSettingsState>((set, get) => ({
  settings: null,
  load: async () => {
    if (!isTauri) return;
    set({ settings: await settingsGet() });
  },
  update: async (patch) => {
    let current = get().settings;
    if (!current) {
      current = await settingsGet();
    }
    const previous = current;
    const next = { ...current, ...patch };
    set({ settings: next });
    try {
      set({ settings: await settingsSave(next) });
    } catch (err) {
      set({ settings: previous });
      throw err;
    }
  },
}));
