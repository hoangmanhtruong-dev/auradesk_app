import { useEffect, useMemo, useState } from 'react';
import type { CSSProperties } from 'react';
import { convertFileSrc } from '@tauri-apps/api/core';
import {
  IconArrowRight,
  IconCloudSun,
  IconMoon,
  IconSparkles,
  IconSun,
} from '@/components/common/Icons';
import type { NavId } from '@/components/layout/Sidebar';
import { useTheme } from '@/hooks/useTheme';
import { useWeather } from '@/hooks/useWeather';
import { isTauri } from '@/lib/env';
import { resolveLibraryAssetUrl, useLibraryBaseDir } from '@/lib/libraryUrl';
import { playClickSound } from '@/lib/sound';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLibraryPrefsStore } from '@/stores/libraryPrefsStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { toast } from '@/stores/toastStore';
import { collectionRequiresPro } from '@/types/catalog';
import { localeTag, t } from '@/i18n';

const HERO_WALLPAPER = 'wallpapers/wallpaper-aurora-2.jpg';

const WEATHER_LABELS = {
  morning: t('Buổi sáng'),
  day: t('Ban ngày'),
  evening: t('Hoàng hôn'),
  night: t('Ban đêm'),
  rain: t('Trời mưa'),
};

const DAY_MS = 24 * 60 * 60 * 1000;

function formatToday(now: Date) {
  return now.toLocaleDateString(localeTag, { weekday: 'long', day: 'numeric', month: 'long' });
}

interface HeroProps {
  onNavigate: (id: NavId) => void;
}

export function Hero({ onNavigate }: HeroProps) {
  const { mode, setMode, isLoading: themeBusy, wallpaperPath, refreshWallpaper } = useTheme();
  const { temperatureC, state, lastUpdated, isLoading } = useWeather();
  const libraryDir = useLibraryBaseDir();
  const manifest = useCatalogStore((s) => s.manifest);
  const loadCatalog = useCatalogStore((s) => s.loadCatalog);
  const applyCollection = useCatalogStore((s) => s.applyCollection);
  const undoLastApply = useCatalogStore((s) => s.undoLastApply);
  const hasUndo = useCatalogStore((s) => s.hasUndo);
  const checkHasUndo = useCatalogStore((s) => s.checkHasUndo);
  const isApplying = useCatalogStore((s) => s.isApplying);
  const favorites = useLibraryPrefsStore((s) => s.favorites);
  const activeCollectionId = useLibraryPrefsStore((s) => s.activeCollectionId);
  const tier = useLicenseStore((s) => s.tier);
  const expiresAt = useLicenseStore((s) => s.expiresAt);

  // App chạy lâu dưới khay hệ thống → ngày phải tự cập nhật.
  const [today, setToday] = useState(() => formatToday(new Date()));
  useEffect(() => {
    const timer = window.setInterval(() => setToday(formatToday(new Date())), 60_000);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(() => {
    if (isTauri) void checkHasUndo();
  }, [checkHasUndo]);

  useEffect(() => {
    if (!manifest) void loadCatalog();
  }, [manifest, loadCatalog]);

  useEffect(() => {
    if (isTauri && !wallpaperPath) void refreshWallpaper();
  }, [wallpaperPath, refreshWallpaper]);

  const collections = manifest?.collections ?? [];
  const hasPro = tier !== 'Free';
  const activeCollection = collections.find((c) => c.id === activeCollectionId) ?? null;

  const libraryPicks = useMemo(() => {
    const favs = collections.filter((c) => favorites.includes(c.id));
    const rest = collections.filter((c) => !favorites.includes(c.id));
    return [...favs, ...rest].slice(0, 3);
  }, [collections, favorites]);

  const trialDaysLeft =
    tier === 'Trial' && expiresAt
      ? Math.max(0, Math.ceil((Number(expiresAt) * 1000 - Date.now()) / DAY_MS))
      : null;

  const heroUrl = resolveLibraryAssetUrl(HERO_WALLPAPER, libraryDir);
  const wallpaperThumb = wallpaperPath && isTauri ? convertFileSrc(wallpaperPath) : '';
  const displayedWallpaper = isTauri ? wallpaperThumb : heroUrl;
  const heroStyle = { '--hero-image': displayedWallpaper ? `url("${displayedWallpaper}")` : 'none' } as CSSProperties;

  const toggleMode = () => {
    playClickSound();
    void setMode(mode === 'Dark' ? 'Light' : 'Dark').then(() => checkHasUndo());
  };

  const applyRandom = () => {
    const pool = collections.filter(
      (c) => c.id !== activeCollectionId && (hasPro || !collectionRequiresPro(c))
    );
    if (pool.length === 0) {
      toast.info(t('Chưa có bộ phối nào để chọn ngẫu nhiên.'));
      return;
    }
    const pick = pool[Math.floor(Math.random() * pool.length)];
    playClickSound();
    void applyCollection({
      collection_id: pick.id,
      apply_theme: true,
      apply_accent: true,
      apply_wallpaper: true,
      apply_cursor: false,
    });
  };

  return (
    <>
      <p className="aura-date">{today}</p>
      <h1 className="aura-page-title">{t('Desktop của tôi')}</h1>
      <div className="aura-bento">
        <section className="aura-glass aura-feature" style={heroStyle}>
          <div className="aura-feature-copy">
            <h2>{activeCollection?.name ?? t('Giao diện hiện tại')}</h2>
            <p className="aura-current-mode"><span className="aura-swatch" /> {mode === 'Dark' ? t('Chế độ tối') : t('Chế độ sáng')}</p>
            <div className="aura-preview-actions">
              <button type="button" onClick={() => onNavigate('library')} className="aura-cta">
                {t('Đổi bộ phối')} <IconArrowRight width={16} height={16} />
              </button>
              <button type="button" onClick={() => void undoLastApply()} disabled={!hasUndo || isApplying}>
                {t('Hoàn tác lần cuối')}
              </button>
            </div>
          </div>
        </section>

        <button type="button" className="aura-glass aura-weather-tile" onClick={() => onNavigate('atmosphere')}>
          <span className="aura-tile-heading">
            <IconCloudSun width={23} height={23} />
            <span>{t('Thời tiết')}</span>
            <IconArrowRight className="aura-tile-arrow" width={16} height={16} />
          </span>
          <strong>{lastUpdated && temperatureC !== null ? `${Math.round(temperatureC)}°` : '—'}</strong>
          <span className="aura-tile-caption">
            {isLoading ? t('Đang cập nhật') : lastUpdated ? WEATHER_LABELS[state] : t('Chưa có dữ liệu')}
          </span>
        </button>

        <button type="button" className="aura-glass aura-library-tile" onClick={() => onNavigate('library')}>
          <span className="aura-tile-heading">
            <span>{t('Thư viện')}</span>
            <IconArrowRight className="aura-tile-arrow" width={16} height={16} />
          </span>
          {libraryPicks.length > 0 && (
            <span className="aura-library-thumbs" aria-hidden>
              {libraryPicks.map((c) => (
                <img key={c.id} src={resolveLibraryAssetUrl(c.preview, libraryDir)} alt="" loading="lazy" />
              ))}
            </span>
          )}
          <span className="aura-tile-caption">
            {collections.length > 0
              ? t('{0} bộ phối{1}', collections.length, favorites.length > 0 ? t(' · {0} yêu thích', favorites.length) : '')
              : t('Bộ phối, preset và AuraPack')}
          </span>
        </button>

        <button type="button" className="aura-glass aura-theme-tile" onClick={() => onNavigate('widgets')}>
          <span className="aura-tile-heading">
            <span>{t('Widget')}</span>
            <IconArrowRight className="aura-tile-arrow" width={16} height={16} />
          </span>
          <span className="aura-tile-caption">{t('Quản lý widget trên desktop')}</span>
        </button>
      </div>
      {trialDaysLeft !== null && <p className="aura-trial-pill">{t('Còn {0} ngày dùng thử Pro', trialDaysLeft)}</p>}

      <section aria-label={t('Thao tác nhanh')} className="aura-quick-actions">
        <button type="button" onClick={toggleMode} disabled={themeBusy}>
          {mode === 'Dark' ? <IconSun width={17} height={17} /> : <IconMoon width={17} height={17} />}
          <span>
            <strong>{mode === 'Dark' ? t('Chuyển sang Sáng') : t('Chuyển sang Tối')}</strong>
            <small>{t('Áp dụng cho Windows')}</small>
          </span>
        </button>
        <button type="button" onClick={applyRandom} disabled={isApplying || collections.length === 0}>
          <IconSparkles width={17} height={17} />
          <span>
            <strong>{t('Bộ phối ngẫu nhiên')}</strong>
            <small>{t('Hình nền, màu nhấn, chế độ')}</small>
          </span>
        </button>
      </section>
    </>
  );
}
