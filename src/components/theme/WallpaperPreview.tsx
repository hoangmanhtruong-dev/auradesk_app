import { useEffect, useState } from 'react';
import { convertFileSrc } from '@tauri-apps/api/core';
import { toast } from '@/stores/toastStore';
import { Card } from '@/components/common/Card';
import { IconImage, IconRefresh } from '@/components/common/Icons';
import { useTheme } from '@/hooks/useTheme';
import { wallpaperPickFile, wallpaperSetFromUrl } from '@/lib/api';
import { isTauri } from '@/lib/env';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { runWallpaperAutoHooks } from '@/lib/postApplySync';
import { useCatalogStore } from '@/stores/catalogStore';
import { t } from '@/i18n';

export function WallpaperPreview() {
  const { wallpaperPath, refreshWallpaper, setWallpaperPathLocal, isLoading: isThemeLoading } = useTheme();

  const [activeTab, setActiveTab] = useState<'local' | 'web'>('local');
  const [webUrl, setWebUrl] = useState('');
  const [isDownloading, setIsDownloading] = useState(false);
  const [imageError, setImageError] = useState(false);

  useEffect(() => {
    void refreshWallpaper();
  }, [refreshWallpaper]);

  useEffect(() => {
    setImageError(false);
  }, [wallpaperPath]);

  // Tạo URL an toàn cho WebView2 qua convertFileSrc
  const previewSrc = wallpaperPath && !imageError
    ? isTauri
      ? convertFileSrc(wallpaperPath)
      : wallpaperPath
    : '';

  const fileName = wallpaperPath ? wallpaperPath.split(/[\\/]/).pop() : t('Chưa đặt hình nền');

  // 1. Chọn file ảnh trực tiếp từ Windows OpenFileDialog
  const handlePickLocal = async () => {
    playClickSound();
    try {
      // wallpaperPickFile ở backend đã gọi begin_apply + set_wallpaper rồi -> chỉ cập nhật state local, KHÔNG gọi đúp setWallpaper để giữ nguyên Undo!
      const pickedPath = await wallpaperPickFile();
      if (pickedPath) {
        setWallpaperPathLocal(pickedPath);
        void useCatalogStore.getState().checkHasUndo();
        playSuccessSound();
        toast.success(t('Đã đổi hình nền từ máy tính thành công!'));
        setImageError(false);
        void runWallpaperAutoHooks(pickedPath);
      }
    } catch (err) {
      toast.error(t('Lỗi chọn ảnh: {0}', String(err)));
    }
  };

  // 2. Tải và áp dụng ảnh từ URL Web (HTTPS công khai)
  const handleDownloadWeb = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!webUrl.trim()) return;

    playClickSound();
    setIsDownloading(true);

    try {
      // wallpaperSetFromUrl ở backend đã gọi begin_apply + set_wallpaper -> chỉ cập nhật state local để giữ nguyên Undo!
      const savedPath = await wallpaperSetFromUrl(webUrl.trim());
      setWallpaperPathLocal(savedPath);
      void useCatalogStore.getState().checkHasUndo();
      playSuccessSound();
      toast.success(t('Đã tải và cài đặt hình nền từ web thành công!'));
      setWebUrl('');
      setImageError(false);
      void runWallpaperAutoHooks(savedPath);
    } catch (err) {
      toast.error(t('Lỗi tải ảnh: {0}', String(err)));
    } finally {
      setIsDownloading(false);
    }
  };

  return (
    <Card
      title={t('Hình nền Desktop')}
      subtitle={t('Xem trước thực tế & Đổi hình nền máy tính')}
      icon={<IconImage width={16} height={16} />}
      className="h-auto"
      action={
        <button
          onClick={() => {
            playClickSound();
            void refreshWallpaper();
          }}
          disabled={isThemeLoading || isDownloading}
          title={t('Làm mới hình nền hiện tại')}
          className="flex h-8 w-8 items-center justify-center rounded-xl bg-white/[0.04] text-white/40 transition-colors hover:bg-white/[0.08] hover:text-white disabled:opacity-40"
        >
          <IconRefresh width={14} height={14} className={isThemeLoading ? 'animate-spin' : ''} />
        </button>
      }
    >
      {/* Khung Preview Hình nền Thực tế */}
      <div className="relative aspect-[16/8] w-full overflow-hidden rounded-2xl border border-white/[0.08] bg-black/50 shadow-inner group">
        {previewSrc ? (
          <img
            src={previewSrc}
            alt="Current Wallpaper"
            onError={() => setImageError(true)}
            className="h-full w-full object-cover transition-transform duration-700 group-hover:scale-105"
          />
        ) : (
          <div className="flex h-full w-full flex-col items-center justify-center gap-2 bg-gradient-to-br from-[#181922] to-[#0c0d12] p-4 text-center">
            <IconImage width={28} height={28} className="text-white/20" />
            <div className="text-xs text-white/40 font-medium">{fileName}</div>
            <div className="text-[10px] text-white/20 uppercase tracking-widest">AuraDesk Wallpaper Engine</div>
          </div>
        )}

        {/* Gradient mờ & Thông tin tệp ở chân preview */}
        <div className="absolute inset-x-0 bottom-0 bg-gradient-to-t from-black/80 via-black/30 to-transparent p-3 pt-6 flex items-center justify-between">
          <div className="min-w-0 flex items-center gap-2">
            <span className="h-2 w-2 rounded-full bg-emerald-400 shrink-0" />
            <span className="truncate text-xs font-semibold text-white drop-shadow">
              {fileName}
            </span>
          </div>
          <span className="shrink-0 rounded-lg bg-black/60 px-2 py-0.5 text-[9px] font-mono text-white/70 backdrop-blur-md">
            Active
          </span>
        </div>
      </div>

      {/* 2 Phương thức chọn ảnh: Tab Switcher */}
      <div className="mt-4 flex items-center gap-1.5 rounded-xl border border-white/[0.08] bg-black/30 p-1">
        <button
          type="button"
          onClick={() => {
            playClickSound();
            setActiveTab('local');
          }}
          className={`flex-1 flex items-center justify-center gap-1.5 rounded-lg py-1.5 text-xs font-bold transition-all ${
            activeTab === 'local'
              ? 'bg-white/[0.1] text-white shadow border border-white/15'
              : 'text-white/50 hover:text-white/80'
          }`}
        >
          <span>📁</span>
          <span>{t('Chọn từ máy tính')}</span>
        </button>

        <button
          type="button"
          onClick={() => {
            playClickSound();
            setActiveTab('web');
          }}
          className={`flex-1 flex items-center justify-center gap-1.5 rounded-lg py-1.5 text-xs font-bold transition-all ${
            activeTab === 'web'
              ? 'bg-white/[0.1] text-white shadow border border-white/15'
              : 'text-white/50 hover:text-white/80'
          }`}
        >
          <span>🌐</span>
          <span>{t('Dán link từ Web')}</span>
        </button>
      </div>

      {/* Nội dung tương ứng theo phương thức */}
      <div className="mt-3">
        {activeTab === 'local' ? (
          <div className="space-y-2">
            <button
              type="button"
              onClick={handlePickLocal}
              disabled={isThemeLoading || isDownloading}
              className="w-full flex items-center justify-center gap-2.5 rounded-2xl border border-dashed border-white/20 bg-white/[0.02] py-3 px-4 text-xs font-semibold text-white/85 transition-all hover:border-[var(--accent)] hover:bg-[var(--accent)]/10 hover:text-white disabled:opacity-50"
            >
              <span className="flex h-7 w-7 items-center justify-center rounded-xl bg-white/10 text-sm">
                📂
              </span>
              <span>{t('Duyệt ảnh từ máy tính (JPG, PNG, WebP)')}</span>
            </button>
            <p className="text-[10px] text-white/35 text-center">
              {t('Mở trực tiếp cửa sổ File Explorer Windows và tự động cài hình nền ngay khi chọn.')}
            </p>
          </div>
        ) : (
          <form onSubmit={handleDownloadWeb} className="space-y-2">
            <div className="flex items-center gap-2">
              <input
                type="text"
                value={webUrl}
                onChange={(e) => setWebUrl(e.target.value)}
                placeholder={t('Dán link ảnh (Google Images, Cốc Cốc, Pinterest)...')}
                disabled={isDownloading}
                className="h-10 flex-1 rounded-xl border border-white/[0.08] bg-black/40 px-3 text-xs text-white placeholder:text-white/30 focus:border-[var(--accent)] focus:outline-none transition-colors"
              />
              <button
                type="submit"
                disabled={!webUrl.trim() || isDownloading}
                className="h-10 shrink-0 flex items-center gap-1.5 rounded-xl bg-[var(--accent)] px-4 text-xs font-bold text-white shadow-md hover:brightness-110 active:scale-95 disabled:opacity-40 transition-all"
              >
                {isDownloading ? (
                  <>
                    <IconRefresh width={13} height={13} className="animate-spin" />
                    <span>{t('Đang tải...')}</span>
                  </>
                ) : (
                  <span>{t('Tải & Áp dụng')}</span>
                )}
              </button>
            </div>
            <p className="text-[10px] text-white/35">
              {t('Hỗ trợ tự động bóc tách link chuyển hướng')} <code className="text-white/60 font-mono">imgurl=</code> {t('của Google và Cốc Cốc.')}
            </p>
          </form>
        )}
      </div>

    </Card>
  );
}
