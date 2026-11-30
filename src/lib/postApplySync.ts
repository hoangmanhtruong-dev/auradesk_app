import { useThemeStore } from '@/stores/themeStore';
import { usePersonalizationStore } from '@/stores/personalizationStore';

/**
 * Chạy tuần tự Auto Chameleon và Auto Lock Screen Sync để tránh tranh chấp
 * TransactionCoordinator ở backend khi cả hai tùy chọn cùng được bật.
 */
export async function runWallpaperAutoHooks(wallpaperPath?: string | null): Promise<void> {
  const pStore = usePersonalizationStore.getState();
  const wpPath = wallpaperPath || useThemeStore.getState().wallpaperPath;

  if (pStore.autoChameleon && wpPath) {
    await pStore.extractColors(wpPath);
    await useThemeStore.getState().syncAccentFromSystem();
  }
  if (pStore.autoLockscreenSync) {
    await pStore.syncLockscreenWithWallpaper();
  }
}

/**
 * Đồng bộ lại trạng thái giao diện từ Windows sau khi áp dụng bộ phối / preset / weather / cloud / undo,
 * đồng thời kích hoạt Auto Chameleon và Auto Lock Screen Sync tuần tự nếu người dùng đang bật.
 */
export async function syncAfterSystemApply(options?: {
  wallpaperChanged?: boolean;
  skipAutoHooks?: boolean;
}): Promise<void> {
  await useThemeStore.getState().syncAllFromSystem();

  if (options?.wallpaperChanged && !options?.skipAutoHooks) {
    await runWallpaperAutoHooks(useThemeStore.getState().wallpaperPath);
  }
}
