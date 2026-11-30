import { useEffect, useState } from 'react';
import { invoke } from '@/lib/invoke';
import { isTauri } from '@/lib/env';
import { useCatalogStore } from '@/stores/catalogStore';
import type { GalleryTab, ModeFilter } from '@/stores/catalogStore';
import { collectionRequiresPro, type CollectionItem } from '@/types/catalog';
import { PRO_STORE_PRODUCT_ID, useLicenseStore } from '@/stores/licenseStore';
import { CollectionPreview } from '@/components/gallery/CollectionPreview';
import { CollectionLightbox } from '@/components/gallery/CollectionLightbox';
import { matchesQuery } from '@/lib/search';
import { useLibraryPrefsStore } from '@/stores/libraryPrefsStore';
import { Button } from '@/components/common/Button';
import { resolveLibraryAssetUrl, useLibraryBaseDir } from '@/lib/libraryUrl';
import { t } from '@/i18n';

const TABS: Array<{ id: GalleryTab; label: string; count?: number }> = [
  { id: 'collections', label: t('Bộ phối') },
  { id: 'colors', label: t('Màu nhấn') },
  { id: 'wallpapers', label: t('Hình nền') },
  { id: 'cursors', label: t('Con trỏ') },
  { id: 'icons', label: t('Icon thư mục') },
];

const GALLERY_CATEGORIES = [
  { id: 'all', label: t('Tất cả') },
  { id: 'favorites', label: t('★ Yêu thích') },
  { id: 'basic', label: t('Cơ bản') },
  { id: 'tech', label: t('Lập trình') },
  { id: 'pastel', label: 'Pastel' },
  { id: 'retro', label: t('Hoài cổ') },
  { id: 'cosmic', label: t('Vũ trụ') },
] as const;

type CategoryId = (typeof GALLERY_CATEGORIES)[number]['id'];
type TierFilter = 'all' | 'free' | 'pro';

const TIER_FILTERS: Array<{ id: TierFilter; label: string }> = [
  { id: 'all', label: t('Tất cả') },
  { id: 'free', label: t('Miễn phí') },
  { id: 'pro', label: 'Pro' },
];

export function OfflineGallery() {
  const {
    manifest,
    loading,
    error,
    activeTab,
    searchQuery,
    modeFilter,
    selectedCollection,
    isApplying,
    loadCatalog,
    setActiveTab,
    setSearchQuery,
    setModeFilter,
    selectCollectionForPreview,
    applySingleAsset,
    checkHasUndo,
    clearApplyStatus,
  } = useCatalogStore();
  // Subscribe reactive libraryDir để toàn bộ ảnh thư viện tự cập nhật ngay khi app_init xong
  const libraryBaseDir = useLibraryBaseDir();
  const libUrl = (p: string) => resolveLibraryAssetUrl(p, libraryBaseDir);

  const [selectedIconItem, setSelectedIconItem] = useState<{
    packId: string;
    iconId: string;
    preview: string;
  } | null>(null);
  const [targetFolderInput, setTargetFolderInput] = useState('');
  const licenseTier = useLicenseStore((s) => s.tier);
  const proOffer = useLicenseStore((s) => s.proOffer);
  const purchase = useLicenseStore((s) => s.purchase);
  const hasProAccess = licenseTier !== 'Free';
  const [categoryFilter, setCategoryFilter] = useState<CategoryId>('all');
  const [tierFilter, setTierFilter] = useState<TierFilter>('all');
  const [showCollectionDetail, setShowCollectionDetail] = useState(false);
  const [lightboxIndex, setLightboxIndex] = useState<number | null>(null);
  const favorites = useLibraryPrefsStore((s) => s.favorites);
  const activeCollectionId = useLibraryPrefsStore((s) => s.activeCollectionId);
  const toggleFavorite = useLibraryPrefsStore((s) => s.toggleFavorite);

  useEffect(() => {
    void loadCatalog();
    if (isTauri) void checkHasUndo();
  }, [loadCatalog, checkHasUndo]);

  const collections = manifest?.collections ?? [];
  const assets = manifest?.assets ?? [];

  const matchesCategory = (c: CollectionItem) => {
    switch (categoryFilter) {
      case 'all':
        return true;
      case 'favorites':
        return favorites.includes(c.id);
      case 'basic':
        return !c.category;
      default:
        return c.category === categoryFilter;
    }
  };

  const filteredCollections = collections.filter((c) => {
    const matchMode = modeFilter === 'all' || c.mode.toLowerCase() === modeFilter.toLowerCase();
    const isPro = collectionRequiresPro(c);
    const matchTier = tierFilter === 'all' || (tierFilter === 'pro') === isPro;
    return (
      matchMode &&
      matchTier &&
      matchesCategory(c) &&
      matchesQuery(searchQuery, c.name, c.subtitle, c.category_title, c.tags)
    );
  });

  function showPreview(collection: CollectionItem, focus = false) {
    clearApplyStatus();
    selectCollectionForPreview(collection);
    const narrow = window.matchMedia('(max-width: 820px)').matches;
    setShowCollectionDetail(narrow);
    if (focus || narrow) {
      requestAnimationFrame(() => document.getElementById('collection-preview')?.focus());
    }
  }

  const byKind = (kind: string) => assets.filter((a) => a.kind === kind);
  const filteredColors = byKind('color').filter((a) =>
    matchesQuery(searchQuery, a.name, a.group, a.color)
  );
  const filteredWallpapers = byKind('wallpaper').filter(
    (a) =>
      (modeFilter === 'all' || a.mode?.toLowerCase() === modeFilter.toLowerCase()) &&
      matchesQuery(searchQuery, a.name, a.tags)
  );
  const filteredCursors = byKind('cursor').filter((a) => matchesQuery(searchQuery, a.name, a.tags));
  const filteredIcons = byKind('icon').filter((a) => matchesQuery(searchQuery, a.name, a.tags));

  const handleApplyColor = async (colorAssetId: string) => {
    await applySingleAsset({
      asset_type: 'color',
      value: colorAssetId,
    });
  };

  const handleApplyWallpaper = async (wpAssetId: string) => {
    await applySingleAsset({
      asset_type: 'wallpaper',
      value: wpAssetId,
    });
  };

  const handleApplyCursor = async (cursorAssetId: string) => {
    await applySingleAsset({
      asset_type: 'cursor',
      value: cursorAssetId,
    });
  };

  const handleBrowseFolder = async () => {
    try {
      const selected = await invoke<string | null>('folder_pick_directory');
      if (selected) {
        setTargetFolderInput(selected);
      }
    } catch (e) {
      console.warn('Folder picker error', e);
    }
  };

  const handleApplyFolderIcon = async () => {
    if (!selectedIconItem || !targetFolderInput.trim()) return;
    const value = `${selectedIconItem.packId}:${selectedIconItem.iconId}`;
    await applySingleAsset({
      asset_type: 'icon',
      value,
      target_folder_path: targetFolderInput.trim(),
    });
    setSelectedIconItem(null);
    setTargetFolderInput('');
  };

  return (
    <div className="aura-gallery">
      {/* Header with Search and Tabs */}
      <div className="flex flex-col gap-4 border-b border-white/[0.06] pb-4 sm:flex-row sm:items-center sm:justify-between">
        {/* Navigation Tabs */}
        <div className="flex flex-wrap gap-1.5">
          {TABS.map((tab) => {
            const isActive = activeTab === tab.id;
            return (
              <button
                key={tab.id}
                type="button"
                aria-pressed={isActive}
                onClick={() => {
                  setShowCollectionDetail(false);
                  setActiveTab(tab.id);
                }}
                className={`rounded-lg px-3 py-1.5 text-[11px] font-medium transition-all ${
                  isActive
                    ? 'bg-white text-black font-semibold shadow-sm'
                    : 'text-white/40 hover:bg-white/[0.04] hover:text-white/70'
                }`}
              >
                {tab.label}
              </button>
            );
          })}
        </div>

        {/* Search & Mode Filter */}
        <div className="flex flex-wrap items-center gap-2">
          {/* Search Input */}
          <div className="relative">
            <input
              type="text"
              placeholder={t('Tìm bộ phối, màu, thẻ…')}
              aria-label={t('Tìm trong thư viện')}
              value={searchQuery}
              onChange={(e) => {
                setShowCollectionDetail(false);
                setSearchQuery(e.target.value);
              }}
              className="w-40 rounded-lg border border-white/[0.08] bg-white/[0.03] px-2.5 py-1 text-[11px] text-white placeholder-white/20 transition-all focus:w-48 focus:border-white/30 focus:outline-none"
            />
            {searchQuery && (
              <button
                type="button"
                aria-label={t('Xóa tìm kiếm')}
                onClick={() => {
                  setShowCollectionDetail(false);
                  setSearchQuery('');
                }}
                className="absolute right-2 top-1/2 -translate-y-1/2 text-[10px] text-white/40 hover:text-white"
              >
                ✕
              </button>
            )}
          </div>

          {/* Mode Filter Pill */}
          {(activeTab === 'collections' || activeTab === 'wallpapers') && (
            <div className="flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5">
              {(['all', 'Dark', 'Light'] as ModeFilter[]).map((m) => (
                <button
                  key={m}
                  type="button"
                  aria-pressed={modeFilter === m}
                  onClick={() => {
                    setShowCollectionDetail(false);
                    setModeFilter(m);
                  }}
                  className={`rounded-md px-2 py-0.5 text-[10px] font-medium transition-all ${
                    modeFilter === m
                      ? 'bg-white/10 text-white font-semibold'
                      : 'text-white/30 hover:text-white/60'
                  }`}
                >
                  {m === 'all' ? t('Tất cả') : m}
                </button>
              ))}
            </div>
          )}
        </div>
      </div>

      {/* Loading or Error State */}
      {loading && (
        <div className="flex h-48 items-center justify-center text-xs text-white/40">
          {t('Đang nạp thư viện offline...')}
        </div>
      )}

      {error && (
        <div className="my-4 rounded-xl border border-rose-500/20 bg-rose-500/10 p-4 text-xs text-rose-300">
          {t('Lỗi nạp catalog:')} {error}
        </div>
      )}

      {/* Content Body */}
      {!loading && !error && (
        <div className="mt-5">
          {/* 1. COLLECTIONS TAB */}
          {activeTab === 'collections' && (
            <div className="aura-gallery-layout" data-detail={showCollectionDetail}>
              <div className="aura-collection-list" tabIndex={-1}>
                {/* Category Filter Pills */}
                <div className="mb-4 flex flex-wrap items-center gap-1.5">
                  <span className="mr-1 text-[11px] text-white/40">{t('Chủ đề:')}</span>
                  {GALLERY_CATEGORIES.map((cat) => (
                    <button
                      key={cat.id}
                    type="button"
                    aria-pressed={categoryFilter === cat.id}
                      onClick={() => setCategoryFilter(cat.id)}
                      className={`rounded-lg px-2.5 py-1 text-[11px] font-medium transition-all ${
                        categoryFilter === cat.id
                          ? 'border border-white/20 bg-white/10 text-white shadow-sm'
                          : 'border border-white/[0.06] bg-white/[0.02] text-white/40 hover:bg-white/[0.05] hover:text-white/70'
                      }`}
                    >
                      {cat.label}
                    </button>
                  ))}
                  <div className="ml-auto flex items-center gap-2">
                    <div
                      className="flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5"
                      role="group"
                      aria-label={t('Lọc theo gói')}
                    >
                      {TIER_FILTERS.map((f) => (
                        <button
                          key={f.id}
                          type="button"
                          aria-pressed={tierFilter === f.id}
                          onClick={() => setTierFilter(f.id)}
                          className={`rounded-md px-2 py-0.5 text-[10px] font-medium transition-all ${
                            tierFilter === f.id
                              ? 'bg-white/10 font-semibold text-white'
                              : 'text-white/45 hover:text-white/75'
                          }`}
                        >
                          {f.label}
                        </button>
                      ))}
                    </div>
                    <span className="text-[11px] text-white/45">{filteredCollections.length} {t('bộ phối')}</span>
                  </div>
                </div>

                {filteredCollections.length === 0 && (
                  <div className="flex flex-col items-center justify-center rounded-xl border border-dashed border-white/10 py-12 text-center">
                    <p className="text-sm font-medium text-white/70">
                      {categoryFilter === 'favorites' && favorites.length === 0
                        ? t('Chưa có bộ phối yêu thích')
                        : t('Không tìm thấy bộ phối phù hợp')}
                    </p>
                    <p className="mt-1 text-[12px] text-white/45">
                      {categoryFilter === 'favorites' && favorites.length === 0
                        ? t('Bấm ☆ trên một bộ phối để ghim vào đây.')
                        : t('Thử từ khóa khác hoặc bỏ bớt bộ lọc.')}
                    </p>
                  </div>
                )}

                <div className="aura-collection-grid">
                  {filteredCollections.map((col, colIndex) => {
                    const isSelected = selectedCollection?.id === col.id;
                    const isPro = collectionRequiresPro(col);
                    const isActive = activeCollectionId === col.id;
                    const isLocked = isPro && !hasProAccess;
                    const isFavorite = favorites.includes(col.id);
                    return (
                      <article key={col.id} className="aura-collection-tile" data-selected={isSelected}>
                        <button type="button" className="aura-collection-select" aria-pressed={isSelected} disabled={isApplying}
                          onClick={() => showPreview(col)}>
                          <img src={libUrl(col.preview)} alt="" loading="lazy" />
                          <strong>{col.name}</strong>
                          <small>{isActive ? t('Đang dùng') : isPro
                            ? isLocked ? t('Pro · Đã khóa') : licenseTier === 'Trial' ? t('Pro · Dùng thử') : 'Pro'
                            : t('Miễn phí')}</small>
                        </button>
                        <div className="aura-tile-tools">
                          <button type="button" disabled={isApplying} onClick={() => setLightboxIndex(colIndex)}
                            aria-label={t('Xem lớn {0}', col.name)}>⤢</button>
                          <button type="button" onClick={() => toggleFavorite(col.id)} aria-pressed={isFavorite}
                            aria-label={isFavorite ? t('Bỏ yêu thích {0}', col.name) : t('Yêu thích {0}', col.name)}>
                            {isFavorite ? '★' : '☆'}
                          </button>
                        </div>
                      </article>
                    );
                  })}
                </div>
              </div>
              {selectedCollection && (
                <div className="aura-gallery-detail">
                  <button type="button" className="aura-preview-back" onClick={() => {
                    setShowCollectionDetail(false);
                    requestAnimationFrame(() => {
                      const previous = document.querySelector<HTMLElement>(
                        '.aura-collection-select[aria-pressed="true"]:enabled'
                      );
                      (previous ?? document.querySelector<HTMLElement>('.aura-collection-list'))?.focus();
                    });
                  }}>{t('Quay lại danh sách bộ phối')}</button>
                  <CollectionPreview
                    key={selectedCollection.id}
                    collection={selectedCollection}
                    imageUrl={libUrl}
                    hasProAccess={hasProAccess}
                    proPrice={proOffer?.formatted_price}
                    onPurchase={proOffer ? () => void purchase(PRO_STORE_PRODUCT_ID) : undefined}
                  />
                </div>
              )}
            </div>
          )}

          {/* 2. COLORS TAB */}
          {activeTab === 'colors' && (
            <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 md:grid-cols-6">
              {filteredColors.map((colorAsset) => (
                <div
                  key={colorAsset.id}
                  className="rounded-xl border border-white/[0.08] bg-white/[0.02] p-3 text-center transition-all hover:border-white/20 hover:bg-white/[0.04]"
                >
                  <div
                    className="mx-auto h-12 w-12 rounded-full border border-white/15 shadow-inner"
                    style={{ backgroundColor: colorAsset.color }}
                  />
                  <div className="mt-2 text-[11px] font-medium text-white">
                    {colorAsset.name}
                  </div>
                  <div className="font-mono text-[9px] text-white/40">{colorAsset.color}</div>
                  <button
                    onClick={() => handleApplyColor(colorAsset.id)}
                    disabled={isApplying}
                    className="mt-2 w-full rounded-md border border-white/10 bg-white/5 py-1 text-[10px] text-white/80 hover:bg-white/10 hover:text-white"
                  >
                    {t('Áp dụng màu')}
                  </button>
                </div>
              ))}
            </div>
          )}

          {/* 3. WALLPAPERS TAB */}
          {activeTab === 'wallpapers' && (
            <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-4 2xl:grid-cols-5">
              {filteredWallpapers.map((wp) => (
                <div
                  key={wp.id}
                  className="aura-glass-subcard group overflow-hidden rounded-2xl p-2.5 transition-all hover:border-white/25"
                >
                  <div className="relative aspect-[16/9] w-full overflow-hidden rounded-xl bg-black/40">
                    <img
                      src={libUrl(wp.preview)}
                      alt={wp.name}
                      loading="lazy"
                      decoding="async"
                      className="h-full w-full object-cover transition-transform duration-300 group-hover:scale-105"
                    />
                    <span className="absolute bottom-2 right-2 rounded-md bg-black/65 px-1.5 py-0.5 text-[9px] font-mono font-semibold text-white/90">
                      {wp.width && wp.width >= 3840 ? '4K UHD' : `${wp.width}×${wp.height}`}
                    </span>
                  </div>
                  <div className="mt-2 flex items-center justify-between px-1">
                    <div className="text-[11px] font-medium text-white">{wp.name}</div>
                    <button
                      onClick={() => handleApplyWallpaper(wp.id)}
                      disabled={isApplying}
                      className="rounded-md bg-white/10 px-2 py-0.5 text-[10px] text-white hover:bg-white/20"
                    >
                      {t('Đặt hình nền')}
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}

          {/* 4. CURSORS TAB */}
          {activeTab === 'cursors' && (
            <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-4">
              {filteredCursors.map((cursor) => (
                <div
                  key={cursor.id}
                  className="flex flex-col justify-between rounded-xl border border-white/[0.08] bg-white/[0.02] p-4 transition-all hover:border-white/20"
                >
                  <div>
                    <div className="flex items-center justify-between">
                      <h4 className="text-[13px] font-semibold text-white">{cursor.name}</h4>
                      <span
                        className="h-3 w-3 rounded-full border border-white/20 shadow-sm"
                        style={{ backgroundColor: cursor.color }}
                      />
                    </div>
                    {cursor.attribution && (
                      <p className="mt-1 line-clamp-2 text-[10px] leading-relaxed text-white/50">
                        {cursor.attribution}
                      </p>
                    )}
                  </div>

                  {/* Cursor Preview Area */}
                  <div className="mt-3 flex items-center justify-center rounded-lg border border-white/[0.04] bg-black/40 p-3">
                    <img
                      src={libUrl(cursor.preview)}
                      alt={cursor.name}
                      className="h-16 w-full object-contain"
                    />
                  </div>

                  <div className="mt-3 flex items-center justify-between text-[10px]">
                    <span className="text-white/40">15 roles Windows</span>
                    <button
                      onClick={() => handleApplyCursor(cursor.id)}
                      disabled={isApplying}
                      className="rounded-md bg-white/10 px-3 py-1 text-[11px] font-medium text-white transition-colors hover:bg-white/20"
                    >
                      {t('Áp dụng con trỏ')}
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}

          {/* 5. ICONS TAB */}
          {activeTab === 'icons' && (
            <div className="space-y-4">
              {selectedIconItem && (
                <div className="rounded-xl border border-[var(--accent)]/40 bg-[var(--accent)]/10 p-4 shadow-lg backdrop-blur-md">
                  <div className="flex items-center gap-3">
                    <div className="flex h-12 w-12 items-center justify-center rounded-lg border border-white/20 bg-black/40 p-1">
                      <img
                        src={libUrl(selectedIconItem.preview)}
                        alt={selectedIconItem.iconId}
                        className="h-9 w-9 object-contain"
                      />
                    </div>
                    <div>
                      <div className="text-xs font-semibold text-white">{t('Gán biểu tượng cho thư mục')}</div>
                      <div className="text-[11px] text-white/60">
                        {t('Icon đã chọn:')} <span className="font-mono text-white/90 font-medium">{selectedIconItem.iconId}</span>
                      </div>
                    </div>
                  </div>

                  <div className="mt-3 flex flex-wrap gap-2">
                    <input
                      type="text"
                      placeholder={t('Chọn thư mục trên máy hoặc dán đường dẫn (VD: D:\\Projects)...')}
                      value={targetFolderInput}
                      onChange={(e) => setTargetFolderInput(e.target.value)}
                      className="min-w-[260px] flex-1 rounded-lg border border-white/20 bg-black/50 px-3 py-1.5 text-xs text-white placeholder-white/40 focus:outline-none focus:ring-1 focus:ring-[var(--accent)]"
                    />
                    <Button variant="secondary" size="sm" onClick={handleBrowseFolder} type="button">
                      {t('📁 Duyệt thư mục...')}
                    </Button>
                    <Button
                      variant="primary"
                      size="sm"
                      onClick={handleApplyFolderIcon}
                      disabled={!targetFolderInput.trim() || isApplying}
                    >
                      {isApplying ? t('Đang gán...') : t('Gán icon ngay')}
                    </Button>
                    <Button variant="secondary" size="sm" onClick={() => setSelectedIconItem(null)}>
                      {t('Hủy')}
                    </Button>
                  </div>
                </div>
              )}

              <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3">
                {filteredIcons.map((iconPack) => (
                  <div
                    key={iconPack.id}
                    className="flex flex-col justify-between rounded-xl border border-white/[0.08] bg-white/[0.02] p-4 transition-all hover:border-white/20"
                  >
                    <div>
                      <div className="flex items-center justify-between">
                        <h4 className="text-[13px] font-semibold text-white">{iconPack.name}</h4>
                        <span
                          className="h-3 w-3 rounded-full border border-white/20 shadow-sm"
                          style={{ backgroundColor: iconPack.color }}
                        />
                      </div>
                      {iconPack.attribution && (
                        <p className="mt-1 line-clamp-2 text-[10px] leading-relaxed text-white/50">
                          {iconPack.attribution}
                        </p>
                      )}

                      {/* Icon items preview grid */}
                      <div className="mt-3 grid grid-cols-4 gap-2 rounded-lg border border-white/[0.04] bg-black/40 p-2.5">
                        {iconPack.icons?.map((icon) => {
                          const isChosen =
                            selectedIconItem?.packId === iconPack.id &&
                            selectedIconItem?.iconId === icon.id;
                          return (
                            <button
                              key={icon.id}
                              type="button"
                              onClick={() =>
                                setSelectedIconItem({
                                  packId: iconPack.id,
                                  iconId: icon.id,
                                  preview: icon.preview,
                                })
                              }
                              className={`group relative flex flex-col items-center justify-center rounded-lg p-1.5 transition-all ${
                                isChosen
                                  ? 'bg-[var(--accent)]/30 ring-2 ring-[var(--accent)]'
                                  : 'hover:bg-white/[0.08]'
                              }`}
                              title={t('Chọn icon: {0}', icon.id)}
                            >
                              <img
                                src={libUrl(icon.preview)}
                                alt={icon.id}
                                className="h-8 w-8 object-contain transition-transform group-hover:scale-110"
                              />
                              <span className="mt-1 max-w-full truncate text-[8px] text-white/50 group-hover:text-white/80">
                                {icon.id.replace('folder-', '')}
                              </span>
                            </button>
                          );
                        })}
                      </div>
                    </div>

                    <div className="mt-3 flex items-center justify-between text-[10px]">
                      <span className="text-white/40">{iconPack.icons?.length ?? 12} icons</span>
                      <button
                        onClick={() => {
                          const defaultIcon =
                            iconPack.icons?.find((i) => i.id.includes('folder') || i.id === 'default') ??
                            iconPack.icons?.[0];
                          if (defaultIcon) {
                            setSelectedIconItem({
                              packId: iconPack.id,
                              iconId: defaultIcon.id,
                              preview: defaultIcon.preview,
                            });
                          }
                        }}
                        className="rounded-md bg-white/10 px-3 py-1 text-[11px] font-medium text-white transition-colors hover:bg-white/20"
                      >
                        {t('Đổi icon thư mục')}
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      )}

      {/* Footer Info */}
      <div className="mt-6 flex flex-wrap items-center justify-between border-t border-white/[0.06] pt-3 text-[10px] text-white/40">
        <span>
          {t('Thư viện offline tích hợp sẵn ·')} {collections.length} {t('Bộ phối ·')} {byKind('color').length} {t('Màu ·')}{' '}
          {byKind('wallpaper').length} {t('Hình nền ·')} {byKind('cursor').length} {t('Con trỏ ·')} {byKind('icon').length} Icon
        </span>
        <span>{t('Bản quyền CC0-1.0 · Procedural Artwork')}</span>
      </div>

      {/* Modal Apply Collection */}
      {lightboxIndex !== null && filteredCollections[lightboxIndex] && (
        <CollectionLightbox
          collections={filteredCollections}
          index={lightboxIndex}
          imageUrl={libUrl}
          isLocked={(c) => collectionRequiresPro(c) && !hasProAccess}
          canPurchase={proOffer !== null}
          onIndexChange={setLightboxIndex}
          onApply={(c) => {
            setLightboxIndex(null);
            showPreview(c, true);
          }}
          onUnlock={() => void purchase(PRO_STORE_PRODUCT_ID)}
          onClose={() => setLightboxIndex(null)}
        />
      )}

    </div>
  );
}
