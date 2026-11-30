import { useEffect } from 'react';
import { Card } from '@/components/common/Card';
import { usePersonalizationStore } from '@/stores/personalizationStore';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { appPickImageFile } from '@/lib/api';
import { t } from '@/i18n';

export function LockScreenSyncCard() {
  const {
    lockscreenStatus,
    isLoadingLockscreen,
    autoLockscreenSync,
    setAutoLockscreenSync,
    fetchLockscreenStatus,
    syncLockscreenWithWallpaper,
    setLockscreenImage,
  } = usePersonalizationStore();

  useEffect(() => {
    void fetchLockscreenStatus();
  }, [fetchLockscreenStatus]);

  const handleSyncWallpaper = async () => {
    playClickSound();
    await syncLockscreenWithWallpaper();
    playSuccessSound();
  };

  const handlePickCustomImage = async () => {
    playClickSound();
    try {
      const selected = await appPickImageFile();
      if (selected) {
        await setLockscreenImage(selected);
        playSuccessSound();
      }
    } catch (err) {
      console.error('Pick lockscreen image error:', err);
    }
  };

  const isSynced = lockscreenStatus?.is_synced ?? false;

  return (
    <Card className="flex flex-col gap-4 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-tr from-cyan-500/20 via-blue-500/20 to-indigo-500/20 border border-white/10 text-base shadow-sm">
            🔒
          </div>
          <div>
            <div className="flex items-center gap-2">
              <h3 className="text-sm font-bold tracking-tight text-white">{t('Đồng bộ Màn hình khóa')}</h3>
              <span className="rounded-full bg-cyan-500/20 border border-cyan-400/30 px-2 py-0.5 text-[9px] font-semibold text-cyan-300">
                WinRT API
              </span>
            </div>
            <p className="text-[11px] text-white/40">
              {t('Đồng bộ ảnh Lock Screen với hình nền Desktop theo 36 bộ phối và 5 khung giờ thời tiết')}
            </p>
          </div>
        </div>

        {/* Auto Sync Switch */}
        <div className="flex items-center gap-2 rounded-xl border border-white/[0.08] bg-white/[0.02] px-3 py-1.5">
          <span className="text-[11px] font-medium text-white/60">{t('Tự động đồng bộ')}</span>
          <button
            type="button"
            role="switch"
            aria-checked={autoLockscreenSync}
            onClick={() => {
              playClickSound();
              setAutoLockscreenSync(!autoLockscreenSync);
            }}
            className={`relative inline-flex h-5 w-9 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ease-in-out ${
              autoLockscreenSync ? 'bg-cyan-500' : 'bg-white/15'
            }`}
          >
            <span
              className={`pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow-md ring-0 transition duration-200 ease-in-out ${
                autoLockscreenSync ? 'translate-x-4' : 'translate-x-0.5'
              } mt-0.5`}
            />
          </button>
        </div>
      </div>

      {/* Status Details */}
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {/* Sync Status Badge */}
        <div className="flex items-center gap-3 rounded-2xl border border-white/[0.08] bg-black/30 p-3.5">
          <div
            className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border text-lg shadow-sm ${
              isSynced
                ? 'border-emerald-400/30 bg-emerald-500/15 text-emerald-300'
                : 'border-amber-400/30 bg-amber-500/15 text-amber-300'
            }`}
          >
            {isSynced ? '✓' : '⚡'}
          </div>
          <div className="min-w-0">
            <div className="text-xs font-bold text-white">
              {isSynced ? t('Đã đồng bộ hoàn hảo') : t('Chưa đồng bộ với Desktop')}
            </div>
            <div className="text-[10px] text-white/40 truncate">
              {isSynced
                ? t('Màn hình khóa đang dùng chung ảnh với Desktop')
                : t('Màn hình khóa đang có ảnh riêng biệt')}
            </div>
          </div>
        </div>

        {/* Current Wallpaper Path Preview */}
        <div className="flex flex-col justify-center gap-1 rounded-2xl border border-white/[0.08] bg-black/30 p-3.5">
          <span className="text-[10px] font-semibold text-white/40">{t('Ảnh Desktop Wallpaper:')}</span>
          <span className="font-mono text-[11px] text-white/80 truncate">
            {lockscreenStatus?.current_wallpaper_path?.split('\\').pop() || 'Windows Spotlight'}
          </span>
        </div>
      </div>

      {/* Action Footer */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-white/[0.06] pt-3">
        <div className="flex items-center gap-2 text-[11px] text-white/40">
          <span>{t('Chuẩn WinRT UserProfile · Không yêu cầu quyền Administrator')}</span>
        </div>

        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={() => void handlePickCustomImage()}
            disabled={isLoadingLockscreen}
            className="rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-xs font-semibold text-white/80 transition-all hover:bg-white/10 hover:text-white active:scale-95 disabled:opacity-50"
          >
            {t('🖼️ Chọn ảnh riêng...')}
          </button>

          <button
            type="button"
            onClick={() => void handleSyncWallpaper()}
            disabled={isLoadingLockscreen}
            className="flex items-center gap-1.5 rounded-lg bg-cyan-600 px-4 py-1.5 text-xs font-bold text-white shadow-md transition-all hover:bg-cyan-500 active:scale-95 disabled:opacity-50"
          >
            <span>🔄</span>
            <span>{isLoadingLockscreen ? t('Đang đồng bộ...') : t('Đồng bộ ngay với Desktop')}</span>
          </button>
        </div>
      </div>
    </Card>
  );
}
