import { useEffect } from 'react';
import { AnimatePresence, motion } from 'framer-motion';
import { Dialog } from '@/components/common/Dialog';
import { IconArrowRight } from '@/components/common/Icons';
import { collectionRequiresPro, type CollectionItem } from '@/types/catalog';
import { t } from '@/i18n';

interface CollectionLightboxProps {
  collections: CollectionItem[];
  index: number;
  imageUrl: (path: string) => string;
  isLocked: (collection: CollectionItem) => boolean;
  canPurchase: boolean;
  onIndexChange: (index: number) => void;
  onApply: (collection: CollectionItem) => void;
  onUnlock: () => void;
  onClose: () => void;
}

export function CollectionLightbox({
  collections,
  index,
  imageUrl,
  isLocked,
  canPurchase,
  onIndexChange,
  onApply,
  onUnlock,
  onClose,
}: CollectionLightboxProps) {
  const total = collections.length;
  const collection = collections[index];
  const locked = collection ? isLocked(collection) : false;

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (total < 2) return;
      if (e.key === 'ArrowRight') onIndexChange((index + 1) % total);
      else if (e.key === 'ArrowLeft') onIndexChange((index - 1 + total) % total);
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [index, total, onIndexChange]);

  if (!collection) return null;

  const primary = () => (locked ? onUnlock() : onApply(collection));

  return (
    <Dialog labelledBy="lightbox-title" onClose={onClose} closeOnBackdrop className="max-w-4xl overflow-hidden">
      <div className="relative aspect-[16/9] w-full bg-black">
        <AnimatePresence mode="wait" initial={false}>
          <motion.img
            key={collection.id}
            src={imageUrl(collection.preview)}
            alt=""
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            transition={{ duration: 0.15 }}
            className="h-full w-full object-cover"
          />
        </AnimatePresence>

        {total > 1 && (
          <>
            <button
              type="button"
              aria-label={t('Bộ phối trước')}
              onClick={() => onIndexChange((index - 1 + total) % total)}
              className="absolute left-3 top-1/2 flex h-10 w-10 -translate-y-1/2 rotate-180 items-center justify-center rounded-full border border-white/15 bg-black/50 text-white backdrop-blur-md transition hover:bg-black/70"
            >
              <IconArrowRight width={16} height={16} />
            </button>
            <button
              type="button"
              aria-label={t('Bộ phối tiếp theo')}
              onClick={() => onIndexChange((index + 1) % total)}
              className="absolute right-3 top-1/2 flex h-10 w-10 -translate-y-1/2 items-center justify-center rounded-full border border-white/15 bg-black/50 text-white backdrop-blur-md transition hover:bg-black/70"
            >
              <IconArrowRight width={16} height={16} />
            </button>
          </>
        )}

        <button
          type="button"
          aria-label={t('Đóng')}
          onClick={onClose}
          className="absolute right-3 top-3 rounded-lg bg-black/50 px-2 py-1 text-xs text-white/80 backdrop-blur-md transition hover:bg-black/70 hover:text-white"
        >
          ✕
        </button>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3 px-5 py-4">
        <div className="min-w-0">
          <div className="flex items-center gap-2">
            <span
              className="h-3.5 w-3.5 shrink-0 rounded-full border border-white/20"
              style={{ backgroundColor: collection.color }}
            />
            <h3 id="lightbox-title" className="truncate text-base font-semibold text-white">
              {collection.name}
            </h3>
            {collectionRequiresPro(collection) && (
              <span className="rounded-full border border-amber-300/30 bg-amber-400/15 px-2 py-0.5 text-[9px] font-bold uppercase tracking-wider text-amber-200">
                Pro
              </span>
            )}
          </div>
          <p className="mt-0.5 truncate text-[12px] text-white/50">
            {[collection.subtitle, collection.mode === 'Dark' ? t('Chế độ tối') : t('Chế độ sáng')]
              .filter(Boolean)
              .join(' · ')}
          </p>
        </div>

        <div className="flex items-center gap-3">
          <span className="text-[11px] tabular-nums text-white/40">
            {index + 1} / {total}
          </span>
          <button
            type="button"
            data-autofocus
            disabled={locked && !canPurchase}
            onClick={primary}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                primary();
              }
            }}
            className={`rounded-lg px-4 py-2 text-xs font-semibold transition disabled:cursor-not-allowed disabled:opacity-50 ${
              locked
                ? 'border border-amber-300/30 bg-amber-400/10 text-amber-200 hover:bg-amber-400/20'
                : 'bg-[var(--accent)] text-white hover:brightness-110'
            }`}
          >
            {locked ? t('Mở khóa Pro') : t('Chọn thành phần áp dụng')}
          </button>
        </div>
      </div>
    </Dialog>
  );
}
