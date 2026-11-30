import { convertFileSrc } from '@tauri-apps/api/core';
import { create } from 'zustand';
import { isTauri } from '@/lib/env';

interface LibraryDirState {
  baseDir: string | null;
  setBaseDir: (dir: string | null | undefined) => void;
}

const useLibraryDirStore = create<LibraryDirState>((set) => ({
  baseDir: null,
  setBaseDir: (dir) => {
    const cleaned = dir?.trim().replace(/[\\/]+$/, '') || null;
    if (cleaned) {
      set({ baseDir: cleaned });
    }
  },
}));

/**
 * Lưu thư mục thư viện offline thực tế (từ `app_init`) vào store reactive để mọi component
 * hiển thị ảnh thư viện tự động cập nhật sang `asset://` ngay khi `app_init` hoàn tất.
 */
export function setLibraryBaseDir(dir: string | null | undefined): void {
  useLibraryDirStore.getState().setBaseDir(dir);
}

export function getLibraryBaseDir(): string | null {
  return useLibraryDirStore.getState().baseDir;
}

/**
 * Hook reactive giúp component tự re-render ngay khi `library_dir` từ `app_init` sẵn sàng.
 */
export function useLibraryBaseDir(): string | null {
  return useLibraryDirStore((s) => s.baseDir);
}

/**
 * Chuẩn hóa đường dẫn ảnh thư viện cho cả bản Tauri Desktop (asset://) và Vite dev (/library/...),
 * đồng thời giữ nguyên các URL tuyệt đối (`https://`, `http://`, `asset:`, `data:`, `blob:`).
 */
export function resolveLibraryAssetUrl(
  rawPath: string | null | undefined,
  baseDirOverride?: string | null
): string {
  if (!rawPath) return '';
  const trimmed = rawPath.trim();
  if (!trimmed) return '';

  if (/^(https?:|asset:|data:|blob:)/i.test(trimmed)) {
    return trimmed;
  }

  const normalized = trimmed
    .replace(/\\/g, '/')
    .replace(/^\/+/, '')
    .replace(/^library\//i, '');

  const baseDir = baseDirOverride ?? useLibraryDirStore.getState().baseDir;
  if (isTauri && baseDir) {
    const sep = baseDir.includes('\\') ? '\\' : '/';
    const fullPath = `${baseDir}${sep}${normalized.replace(/\//g, sep)}`;
    return convertFileSrc(fullPath);
  }

  return `/library/${normalized}`;
}
