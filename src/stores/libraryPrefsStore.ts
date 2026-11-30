import { create } from 'zustand';

/**
 * Tùy chọn cá nhân của Thư viện (yêu thích, bộ phối đang dùng) — chỉ là tiện ích hiển thị,
 * lưu trong localStorage của WebView; mất dữ liệu cũng không ảnh hưởng tới Windows.
 */
const FAVORITES_KEY = 'auradesk.library.favorites';
const ACTIVE_KEY = 'auradesk.library.activeCollection';

function readJson<T>(key: string, fallback: T): T {
  try {
    const raw = window.localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as T) : fallback;
  } catch {
    return fallback;
  }
}

function writeJson(key: string, value: unknown) {
  try {
    if (value === null) window.localStorage.removeItem(key);
    else window.localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Bộ nhớ bị chặn/đầy: bỏ qua, chỉ mất tiện ích hiển thị.
  }
}

interface LibraryPrefsState {
  favorites: string[];
  activeCollectionId: string | null;
  toggleFavorite: (id: string) => void;
  setActiveCollection: (id: string | null) => void;
}

export const useLibraryPrefsStore = create<LibraryPrefsState>((set, get) => ({
  favorites: readJson<string[]>(FAVORITES_KEY, []).filter((v) => typeof v === 'string'),
  activeCollectionId: readJson<string | null>(ACTIVE_KEY, null),
  toggleFavorite: (id) => {
    const current = get().favorites;
    const next = current.includes(id) ? current.filter((f) => f !== id) : [...current, id];
    writeJson(FAVORITES_KEY, next);
    set({ favorites: next });
  },
  setActiveCollection: (id) => {
    writeJson(ACTIVE_KEY, id);
    set({ activeCollectionId: id });
  },
}));
