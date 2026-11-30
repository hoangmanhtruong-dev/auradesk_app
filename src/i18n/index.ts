import { en } from './en';
import { enBackend } from './en-backend';

/**
 * i18n kiểu gettext: câu tiếng Việt là khóa, `en.ts` chứa bản dịch. Thiếu bản dịch → giữ tiếng Việt.
 * Ngôn ngữ được chốt khi nạp trang (đồng bộ) nên cả hằng số cấp module cũng dịch đúng;
 * đổi ngôn ngữ = lưu tùy chọn rồi tải lại cửa sổ.
 *
 * Kiểm tra độ phủ: `node scripts/check-i18n.mjs`.
 */

export type Locale = 'vi' | 'en';
export type LanguagePreference = 'system' | Locale;

const STORAGE_KEY = 'auradesk.language';

export function systemLocale(): Locale {
  const langs = typeof navigator !== 'undefined' ? navigator.languages ?? [navigator.language] : [];
  return langs.some((l) => l?.toLowerCase().startsWith('vi')) ? 'vi' : 'en';
}

/** Đã từng lưu lựa chọn ngôn ngữ trên WebView này chưa (khác với mặc định "system"). */
export function hasStoredLanguagePreference(): boolean {
  try {
    return window.localStorage.getItem(STORAGE_KEY) !== null;
  } catch {
    return false;
  }
}

export const LANGUAGE_STORAGE_KEY = STORAGE_KEY;

export function readLanguagePreference(): LanguagePreference {
  try {
    const value = window.localStorage.getItem(STORAGE_KEY);
    return value === 'vi' || value === 'en' || value === 'system' ? value : 'system';
  } catch {
    return 'system';
  }
}

export function resolveLocale(pref: LanguagePreference): Locale {
  return pref === 'system' ? systemLocale() : pref;
}

/** Ngôn ngữ của phiên hiện tại (cố định tới khi tải lại cửa sổ). */
export const locale: Locale = resolveLocale(readLanguagePreference());

/** Thẻ BCP 47 cho Intl / toLocale*String. */
export const localeTag = locale === 'vi' ? 'vi-VN' : 'en-US';

/** Ghi tùy chọn ngôn ngữ (đồng bộ với các cửa sổ khác qua localStorage dùng chung). */
export function storeLanguagePreference(pref: LanguagePreference) {
  try {
    window.localStorage.setItem(STORAGE_KEY, pref);
  } catch {
    // Bộ nhớ bị chặn: vẫn dùng được, chỉ không nhớ lựa chọn.
  }
}

function interpolate(template: string, args: ReadonlyArray<unknown>): string {
  return args.length === 0 ? template : template.replace(/\{(\d+)\}/g, (m, i) => (Number(i) < args.length ? String(args[Number(i)]) : m));
}

/** Dịch một câu tiếng Việt; `{0}`, `{1}`… được thay bằng tham số. */
export function t(text: string, ...args: unknown[]): string {
  const template = locale === 'en' ? en[text] ?? text : text;
  return interpolate(template, args);
}

// ===== Thông báo lỗi từ backend (Rust) =====

interface BackendPattern {
  regex: RegExp;
  english: string;
}

let backendPatterns: BackendPattern[] | null = null;

/** Chuyển mẫu `format!` của Rust ("Lỗi: {}", "{e:?}"…) thành regex có nhóm bắt. */
function templateToRegex(template: string): RegExp {
  const parts = template.split(/\{[^{}]*\}/g).map((p) => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
  return new RegExp(`^${parts.join('([\\s\\S]*?)')}$`);
}

function patterns(): BackendPattern[] {
  if (!backendPatterns) {
    backendPatterns = Object.entries(enBackend)
      .map(([vi, english]) => ({ regex: templateToRegex(vi), english }))
      // Mẫu cụ thể (dài) được thử trước mẫu chung chung.
      .sort((a, b) => b.regex.source.length - a.regex.source.length);
  }
  return backendPatterns;
}

/** Dịch thông báo lỗi động từ backend (đệ quy cho lỗi lồng nhau). Không khớp → giữ nguyên. */
export function translateBackendMessage(message: string, depth = 0): string {
  if (locale !== 'en' || !message || depth > 3) return message;
  const direct = en[message];
  if (direct) return direct;
  for (const { regex, english } of patterns()) {
    const m = regex.exec(message);
    if (m) {
      const captured = m.slice(1).map((g) => translateBackendMessage(g, depth + 1));
      return interpolate(english, captured);
    }
  }
  return message;
}
