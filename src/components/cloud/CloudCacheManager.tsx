import { useEffect, useState } from 'react';
import {
  IconCloud,
  IconCheck,
  IconRefresh,
  IconHardDrive,
  IconTrash,
  IconDownload,
  IconSparkles,
  IconAlertTriangle,
} from '@/components/common/Icons';
import { useCacheStore } from '@/stores/cacheStore';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { cloudGetStatus, type CloudStatusResponse } from '@/lib/api';
import { resolveLibraryAssetUrl, useLibraryBaseDir } from '@/lib/libraryUrl';
import { t } from '@/i18n';

const CLOUD_CATEGORIES = [
  { id: 'all', label: t('Tất cả') },
  { id: 'tech', label: t('💻 Lập trình & Công nghệ') },
  { id: 'pastel', label: t('🌸 Sáng & Pastel') },
  { id: 'retro', label: t('🎨 Hoài cổ & Nghệ thuật') },
  { id: 'cosmic', label: t('🌌 Vũ trụ & Huyền ảo') },
];

export function CloudCacheManager() {
  const {
    totalSizeMb,
    entryCount,
    maxCacheSizeMb,
    entries,
    themes,
    isLoading,
    isDownloading,
    downloadingThemeId,
    progressPercent,
    statusMessage,
    refreshCacheStatus,
    fetchThemes,
    downloadTheme,
    applyTheme,
    clearCache,
    deleteEntry,
    openCacheDir,
    exportUploadPackage,
    fetchManifestFromR2,
  } = useCacheStore();

  const [r2Config, setR2Config] = useState<CloudStatusResponse | null>(null);
  const [activeTab, setActiveTab] = useState<'themes' | 'files' | 'guide'>('themes');
  const [cloudCategory, setCloudCategory] = useState<'all' | 'tech' | 'pastel' | 'retro' | 'cosmic'>('all');

  const manifest = useCatalogStore((s) => s.manifest);
  const tier = useLicenseStore((s) => s.tier);
  const selectCollectionForPreview = useCatalogStore((s) => s.selectCollectionForPreview);
  const libraryBaseDir = useLibraryBaseDir();

  useEffect(() => {
    void refreshCacheStatus();
    void cloudGetStatus().then(setR2Config).catch(console.warn);
  }, [refreshCacheStatus]);

  useEffect(() => {
    void fetchThemes();
  }, [fetchThemes, tier]);

  const handlePreviewTheme = (theme: (typeof themes)[0]) => {
    const col = manifest?.collections.find((c) => c.id === theme.id) ?? {
      id: theme.id,
      name: theme.name,
      mode: (theme.mode === 'light' ? 'Light' : 'Dark') as 'Light' | 'Dark',
      color: theme.accent || '#3b82f6',
      accent: theme.accent || '#3b82f6',
      wallpaper: `wallpaper-${theme.id}`,
      cursor: 'cursor-slate',
      preview: theme.preview_url,
      tags: [theme.category || 'cloud'],
    };
    selectCollectionForPreview(col);
    document.getElementById('library')?.scrollIntoView({ behavior: 'smooth' });
  };

  const filteredThemes = themes.filter((t) => {
    if (cloudCategory === 'all') return true;
    return t.category === cloudCategory || t.id.includes(cloudCategory);
  });

  const percent = maxCacheSizeMb > 0 ? Math.min(100, (totalSizeMb / maxCacheSizeMb) * 100) : 0;

  return (
    <div className="space-y-6">
      {/* Panel Tổng quan R2 Cloud Cache */}
      <div className="relative overflow-hidden rounded-3xl border border-white/[0.08] bg-gradient-to-br from-[#10121a] via-[#0d0e14] to-[#07080b] p-6 shadow-2xl">
        <div
          className="pointer-events-none absolute -right-16 -top-16 h-64 w-64 rounded-full opacity-25 blur-3xl"
          style={{
            background: 'radial-gradient(circle, var(--accent) 0%, transparent 70%)',
          }}
        />

        <div className="flex flex-col gap-6 lg:flex-row lg:items-center lg:justify-between">
          {/* Thông tin R2 */}
          <div className="flex items-center gap-4">
            <div className="relative flex h-16 w-16 shrink-0 items-center justify-center rounded-2xl border border-white/[0.1] bg-white/[0.04] text-[var(--accent)] shadow-inner">
              <IconCloud width={30} height={30} />
              <span className="absolute -bottom-1 -right-1 flex h-4 w-4 items-center justify-center rounded-full bg-emerald-400 text-[10px] text-black font-bold">
                ✓
              </span>
            </div>
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-lg font-semibold text-white">Cloudflare R2 Cache Engine</h3>
                <span className="rounded-full border border-emerald-400/30 bg-emerald-400/10 px-2 py-0.5 text-[10px] font-medium text-emerald-300">
                  {r2Config?.configured ? t('Đã kết nối Bucket') : t('Chưa cấu hình')}
                </span>
              </div>
              <p className="mt-0.5 text-xs text-white/50">
                {t('Tải theme pack từ Cloudflare R2 với streaming tải ngầm, xác minh SHA-256 và lưu đệm nội bộ.')}
              </p>
              <div className="mt-2 flex flex-wrap items-center gap-2 text-xs">
                <span className="font-mono text-white/60">
                  Bucket: <strong className="text-white">{r2Config?.bucket || 'auradesk-themes'}</strong>
                </span>
                <span>·</span>
                <span className="font-mono text-[11px] text-[var(--accent)]">
                  {r2Config?.public_base_url || 'pub-xxxx.r2.dev'}
                </span>
              </div>
            </div>
          </div>

          {/* Action buttons */}
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              onClick={() => void openCacheDir()}
              className="inline-flex items-center gap-1.5 rounded-xl border border-white/10 bg-white/[0.04] px-3.5 py-2 text-xs font-medium text-white/80 transition-colors hover:bg-white/[0.08] hover:text-white"
              title={t('Mở thư mục Cache trong Windows Explorer')}
            >
              <IconHardDrive width={14} height={14} />
              {t('Mở thư mục Cache')}
            </button>

            <button
              onClick={() => void exportUploadPackage()}
              className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-400/30 bg-emerald-400/10 px-3.5 py-2 text-xs font-semibold text-emerald-300 transition-colors hover:bg-emerald-400/20"
              title={t('Chuẩn bị file manifest và hình nền sẵn sàng để tải lên R2')}
            >
              <IconDownload width={14} height={14} />
              {t('Xuất gói tải lên R2')}
            </button>

            <button
              onClick={() => void fetchManifestFromR2()}
              disabled={isLoading}
              className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--accent)] px-3.5 py-2 text-xs font-semibold text-white shadow-lg transition-all hover:brightness-110 active:scale-95 disabled:opacity-50"
              title={t('Đồng bộ manifest từ Cloudflare R2')}
            >
              <IconRefresh width={14} height={14} className={isLoading ? 'animate-spin' : ''} />
              {t('Đồng bộ từ R2')}
            </button>
          </div>
        </div>

        {/* Thanh dung lượng Cache */}
        <div className="mt-6 rounded-2xl border border-white/[0.06] bg-black/30 p-4">
          <div className="flex items-center justify-between text-xs">
            <span className="text-white/60">
              {t('Dung lượng đã dùng:')} <strong className="text-white">{totalSizeMb.toFixed(2)} MB</strong> / {(maxCacheSizeMb / 1024).toFixed(0)} GB
            </span>
            <span className="text-white/40">{entryCount} {t('tệp trong cache')}</span>
          </div>
          <div className="mt-2 h-2 overflow-hidden rounded-full bg-white/[0.07]">
            <div
              className="h-full rounded-full bg-[var(--accent)] transition-all duration-500"
              style={{ width: `${Math.max(percent, 1.5)}%` }}
            />
          </div>
        </div>

        {/* Thông báo trạng thái nếu có */}
        {statusMessage && (() => {
          const isErrorMsg = statusMessage.startsWith(t('Lỗi'));
          return (
            <div
              className={`mt-4 flex items-center justify-between gap-2 rounded-xl border px-3.5 py-2 text-xs ${
                isErrorMsg
                  ? 'border-rose-400/25 bg-rose-500/10 text-rose-200'
                  : 'border-white/10 bg-white/[0.03] text-white/80'
              }`}
            >
              <div className="flex items-center gap-2 min-w-0">
                {isErrorMsg ? (
                  <IconAlertTriangle width={14} height={14} className="shrink-0 text-rose-400" />
                ) : (
                  <IconCheck width={14} height={14} className="shrink-0 text-emerald-400" />
                )}
                <span className="truncate">{statusMessage}</span>
              </div>
              {isDownloading && (
                <span className="shrink-0 font-mono text-[11px] font-semibold text-[var(--accent)]">
                  {progressPercent}%
                </span>
              )}
              {!isDownloading && totalSizeMb > 0 && (
                <button
                  onClick={() => void clearCache()}
                  className="shrink-0 text-[11px] text-rose-300 hover:text-rose-200 underline"
                >
                  {t('Dọn sạch cache')}
                </button>
              )}
            </div>
          );
        })()}
      </div>

      {/* Tabs Điều hướng */}
      <div className="flex items-center justify-between border-b border-white/[0.06] pb-3">
        <div className="flex items-center gap-2">
          <button
            onClick={() => setActiveTab('themes')}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              activeTab === 'themes'
                ? 'bg-white/[0.08] text-white'
                : 'text-white/45 hover:text-white/80'
            }`}
          >
            {t('Theme Đám Mây (')}{themes.length})
          </button>
          <button
            onClick={() => setActiveTab('files')}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              activeTab === 'files'
                ? 'bg-white/[0.08] text-white'
                : 'text-white/45 hover:text-white/80'
            }`}
          >
            {t('Tệp Đã Lưu Đệm (')}{entries.length})
          </button>
          <button
            onClick={() => setActiveTab('guide')}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              activeTab === 'guide'
                ? 'bg-white/[0.08] text-white'
                : 'text-white/45 hover:text-white/80'
            }`}
          >
            {t('Hướng Dẫn Tải Lên R2')}
          </button>
        </div>

        {entryCount > 0 && activeTab === 'files' && (
          <button
            onClick={() => void clearCache()}
            disabled={isLoading}
            className="inline-flex items-center gap-1.5 rounded-lg border border-rose-400/30 bg-rose-400/10 px-2.5 py-1 text-[11px] font-medium text-rose-300 transition-colors hover:bg-rose-400/20"
          >
            <IconTrash width={12} height={12} />
            {t('Xóa sạch Cache')}
          </button>
        )}
      </div>

      {/* Tab 1: Theme Đám Mây */}
      {activeTab === 'themes' && (
        <div className="space-y-4">
          {/* Category Filter Pills */}
          <div className="flex flex-wrap items-center gap-1.5 rounded-2xl border border-white/[0.08] bg-black/40 p-1.5 backdrop-blur-xl">
            {CLOUD_CATEGORIES.map((cat) => {
              const isActive = cloudCategory === cat.id;
              const count = cat.id === 'all'
                ? themes.length
                : themes.filter((t) => t.category === cat.id || t.id.includes(cat.id)).length;
              return (
                <button
                  key={cat.id}
                  onClick={() => setCloudCategory(cat.id as any)}
                  className={`flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs font-semibold transition-all ${
                    isActive
                      ? 'bg-white/15 text-white shadow-sm ring-1 ring-white/20'
                      : 'text-white/45 hover:text-white/80'
                  }`}
                >
                  <span>{cat.label}</span>
                  <span className="rounded-full bg-white/10 px-1.5 py-0.5 text-[10px] text-white/50">
                    {count}
                  </span>
                </button>
              );
            })}
          </div>

          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
            {filteredThemes.map((theme) => {
              const isThisDownloading = isDownloading && downloadingThemeId === theme.id;

              return (
                <div
                  key={theme.id}
                  className="group relative flex flex-col justify-between overflow-hidden rounded-2xl border border-white/[0.07] bg-white/[0.02] transition-all hover:border-white/20 hover:bg-white/[0.04]"
                >
                  {/* Preview Thumbnail */}
                  <div className="relative aspect-[16/10] w-full overflow-hidden bg-black/40">
                    {(() => {
                      const previewSrc = resolveLibraryAssetUrl(theme.preview_url, libraryBaseDir);
                      return (
                        <img
                          key={previewSrc}
                          src={previewSrc}
                          alt={theme.name}
                          className="h-full w-full object-cover transition-transform duration-500 group-hover:scale-105"
                          onError={(e) => {
                            (e.currentTarget as HTMLImageElement).style.opacity = '0';
                          }}
                          onLoad={(e) => {
                            (e.currentTarget as HTMLImageElement).style.opacity = '1';
                          }}
                        />
                      );
                    })()}
                    <div className="absolute inset-0 bg-gradient-to-t from-[#0e0f14] via-transparent to-black/30" />

                    {/* Status Badges */}
                    <div className="absolute left-2.5 top-2.5 flex flex-wrap gap-1">
                      {theme.is_locked && (
                        <span
                          className="rounded-md bg-amber-500/90 px-1.5 py-0.5 text-[9px] font-bold uppercase tracking-wider text-black shadow"
                          title={t('Theme này thuộc gói Pro (mở khóa trong 7 ngày dùng thử hoặc khi nâng cấp Pro).')}
                        >
                          🔒 Pro
                        </span>
                      )}
                      {theme.is_downloaded ? (
                        <span className="rounded-md bg-emerald-500/90 px-1.5 py-0.5 text-[9px] font-bold uppercase tracking-wider text-black shadow">
                          {t('✓ Sẵn sàng')}
                        </span>
                      ) : (
                        <span className="rounded-md bg-white/20 px-1.5 py-0.5 text-[9px] font-medium text-white/80 backdrop-blur-md">
                          Cloud R2
                        </span>
                      )}
                      {theme.category_title && (
                        <span className="rounded-md bg-black/60 px-1.5 py-0.5 text-[9px] font-medium text-white/80 backdrop-blur-md">
                          {theme.category_title.split(' ')[0]}
                        </span>
                      )}
                    </div>

                    {theme.accent && (
                      <span
                        className="absolute bottom-2.5 right-2.5 h-3.5 w-3.5 rounded-full ring-2 ring-white/30"
                        style={{ backgroundColor: theme.accent }}
                        title={t('Màu nhấn: {0}', theme.accent)}
                      />
                    )}
                  </div>

                  {/* Content */}
                  <div className="flex flex-1 flex-col p-4">
                    <div>
                      <h4 className="text-sm font-semibold text-white truncate" title={theme.name}>
                        {theme.name}
                      </h4>
                      <p className="mt-0.5 text-[11px] text-white/40">{theme.category_title || theme.author}</p>
                    </div>

                    <div className="mt-3 flex items-center justify-between border-t border-white/[0.05] pt-2 text-[10px] text-white/40">
                      <span className="font-mono">{theme.accent}</span>
                      <span className="uppercase font-mono">{theme.mode || 'Dark'}</span>
                    </div>

                    {/* Action Buttons: Xem trước + Áp dụng */}
                    <div className="mt-3.5 flex gap-2">
                      <button
                        onClick={() => handlePreviewTheme(theme)}
                        type="button"
                        className="rounded-xl border border-white/10 bg-white/[0.04] px-3 py-1.5 text-xs font-semibold text-white/70 hover:bg-white/[0.1] hover:text-white transition-all"
                        title={t('Xem trước trên màn hình mô phỏng')}
                      >
                        {t('Xem trước')}
                      </button>

                      {theme.is_locked ? (
                        <button
                          type="button"
                          disabled
                          title={t('Theme này thuộc gói Pro (mở khóa trong 7 ngày dùng thử hoặc khi nâng cấp Pro).')}
                          className="flex flex-1 cursor-not-allowed items-center justify-center gap-1.5 rounded-xl border border-amber-400/25 bg-amber-400/10 py-1.5 text-xs font-semibold text-amber-200/80"
                        >
                          {t('🔒 Cần gói Pro')}
                        </button>
                      ) : theme.is_downloaded ? (
                        <button
                          onClick={() => void applyTheme(theme.id)}
                          className="flex flex-1 items-center justify-center gap-1.5 rounded-xl bg-[var(--accent)] py-1.5 text-xs font-semibold text-white shadow transition-all hover:brightness-110 active:scale-95"
                        >
                          <IconSparkles width={12} height={12} />
                          {t('Áp dụng ngay')}
                        </button>
                      ) : (
                        <button
                          onClick={() => void downloadTheme(theme.id)}
                          disabled={isDownloading}
                          className="flex flex-1 items-center justify-center gap-1.5 rounded-xl border border-white/10 bg-white/[0.05] py-1.5 text-xs font-semibold text-white transition-all hover:border-white/20 hover:bg-white/[0.1] disabled:opacity-40"
                        >
                          {isThisDownloading ? (
                            <>
                              <IconRefresh width={12} height={12} className="animate-spin" />
                              {t('Đang tải...')}
                            </>
                          ) : (
                            <>
                              <IconDownload width={12} height={12} />
                              {t('Tải về')}
                            </>
                          )}
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      )}

      {/* Tab 2: Danh sách tệp đã lưu trong Cache */}
      {activeTab === 'files' && (
        <div className="overflow-hidden rounded-2xl border border-white/[0.07] bg-white/[0.02]">
          {entries.length === 0 ? (
            <div className="p-8 text-center text-xs text-white/40">
              {t('Chưa có tệp nào trong bộ nhớ đệm Cache. Hãy bấm tải theme từ tab "Theme Đám Mây".')}
            </div>
          ) : (
            <div className="divide-y divide-white/[0.04]">
              {entries.map((entry) => (
                <div
                  key={entry.local_path}
                  className="flex items-center justify-between px-4 py-3 text-xs transition-colors hover:bg-white/[0.02]"
                >
                  <div className="min-w-0 flex-1">
                    <div className="font-mono text-white/80 truncate">{entry.object_key}</div>
                    <div className="text-[10px] text-white/30 truncate">{entry.local_path}</div>
                  </div>

                  <div className="flex items-center gap-4 pl-4 shrink-0">
                    <span className="font-mono text-white/50">
                      {(entry.size / (1024 * 1024)).toFixed(2)} MB
                    </span>
                    <button
                      onClick={() => void deleteEntry(entry.object_key)}
                      className="rounded-lg p-1.5 text-white/30 hover:bg-rose-400/10 hover:text-rose-400 transition-colors"
                      title={t('Xóa tệp này khỏi Cache')}
                    >
                      <IconTrash width={14} height={14} />
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* Tab 3: Hướng dẫn đưa tệp lên Cloudflare R2 */}
      {activeTab === 'guide' && (
        <div className="rounded-2xl border border-white/[0.07] bg-white/[0.02] p-6 space-y-6">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-[var(--accent)] text-white">
              <IconCloud width={20} height={20} />
            </div>
            <div>
              <h4 className="text-sm font-semibold text-white">
                {t('Cách tải tài nguyên lên Cloudflare R2 Bucket \'auradesk-themes\'')}
              </h4>
              <p className="text-xs text-white/40">
                {t('Lưu trữ theme, wallpaper và cursor trên Cloudflare R2 cá nhân của bạn hoàn toàn miễn phí.')}
              </p>
            </div>
          </div>

          <div className="grid gap-4 md:grid-cols-3">
            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-4 space-y-2">
              <div className="flex h-6 w-6 items-center justify-center rounded-full bg-white/10 text-xs font-bold text-white">
                1
              </div>
              <h5 className="text-xs font-semibold text-white">{t('Xuất gói tệp mẫu')}</h5>
              <p className="text-[11px] leading-4 text-white/40">
                {t('Bấm nút')} <strong className="text-emerald-300">{t('Xuất gói tải lên R2')}</strong> {t('ở trên. Hệ thống sẽ chuẩn bị file')} <code className="text-[var(--accent)]">theme_manifest.json</code> {t('và toàn bộ ảnh nền rồi tự mở thư mục trong Windows Explorer.')}
              </p>
            </div>

            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-4 space-y-2">
              <div className="flex h-6 w-6 items-center justify-center rounded-full bg-white/10 text-xs font-bold text-white">
                2
              </div>
              <h5 className="text-xs font-semibold text-white">{t('Kéo thả lên Cloudflare')}</h5>
              <p className="text-[11px] leading-4 text-white/40">
                {t('Mở Cloudflare Dashboard ➜ vào bucket')} <strong className="text-white">auradesk-themes</strong> {t('➜ bấm tab')} <strong className="text-white">Objects</strong> {t('➜ kéo thả file')} <code className="text-[var(--accent)]">theme_manifest.json</code> {t('và thư mục')} <code className="text-white">wallpapers</code> {t('vào.')}
              </p>
            </div>

            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-4 space-y-2">
              <div className="flex h-6 w-6 items-center justify-center rounded-full bg-white/10 text-xs font-bold text-white">
                3
              </div>
              <h5 className="text-xs font-semibold text-white">{t('Đồng bộ & Áp dụng')}</h5>
              <p className="text-[11px] leading-4 text-white/40">
                {t('Quay lại AuraDesk và bấm')} <strong className="text-[var(--accent)]">{t('Đồng bộ từ R2')}</strong>{t('. Bạn có thể tải bất kỳ theme nào về máy và áp dụng trực tiếp vào Windows 1 chạm!')}
              </p>
            </div>
          </div>

          <div className="flex items-center gap-3 rounded-xl border border-amber-400/20 bg-amber-400/[0.05] p-3 text-xs text-amber-200/80">
            <IconAlertTriangle width={16} height={16} className="shrink-0 text-amber-400" />
            <span>
              {t('Cloudflare R2 cung cấp 10 GB lưu trữ và 10 triệu lượt request đọc miễn phí mỗi tháng. Toàn bộ tệp khi tải về sẽ được tự động lưu trong bộ nhớ đệm')} <code className="text-white font-mono">%LocalAppData%\AuraDesk\Cache</code> {t('để không phải tải lại.')}
            </span>
          </div>
        </div>
      )}
    </div>
  );
}
