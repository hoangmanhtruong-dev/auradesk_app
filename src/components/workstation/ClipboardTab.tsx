import { useEffect } from 'react';
import { motion } from 'framer-motion';
import { useWorkstationStore } from '@/stores/workstationStore';
import type { ClipboardItem } from '@/stores/workstationStore';
import { t } from '@/i18n';

export function ClipboardTab() {
  const {
    clipboardItems,
    loadClipboardHistory,
    pushClipboardContent,
    clearClipboardHistory,
    pasteClipboardItem,
  } = useWorkstationStore();

  useEffect(() => {
    void loadClipboardHistory();

    // Check system clipboard periodically or on focus
    const checkClipboard = async () => {
      try {
        if (typeof navigator !== 'undefined' && navigator.clipboard && document.hasFocus()) {
          const text = await navigator.clipboard.readText();
          if (text) {
            void pushClipboardContent(text);
          }
        }
      } catch {
        // clipboard read permission may not be granted
      }
    };

    void checkClipboard();
    const interval = setInterval(() => void checkClipboard(), 2000);
    return () => clearInterval(interval);
  }, [loadClipboardHistory, pushClipboardContent]);

  const getItemBadge = (item: ClipboardItem) => {
    if (item.content_type === 'color') {
      return (
        <span
          className="flex h-3.5 w-3.5 shrink-0 rounded-full border border-white/20 shadow-sm"
          style={{ backgroundColor: item.content }}
          title={item.content}
        />
      );
    }
    if (item.content_type === 'url') {
      return <span className="text-[10px] shrink-0">🔗</span>;
    }
    if (item.content_type === 'code') {
      return <span className="text-[10px] shrink-0">💻</span>;
    }
    return <span className="text-[10px] shrink-0">📋</span>;
  };

  return (
    <div className="flex flex-col h-[148px] rounded-2xl border border-white/[0.08] bg-white/[0.03] p-2">
      {/* Header */}
      <div className="flex items-center justify-between pb-1 border-b border-white/[0.06] text-[10px]">
        <div className="flex items-center gap-1.5">
          <span className="font-semibold text-white/70">
            {t('Lịch sử Clipboard (')}{clipboardItems.length})
          </span>
          <span className="text-[8px] text-white/35">{t('· RAM an toàn')}</span>
        </div>
        {clipboardItems.length > 0 && (
          <button
            onClick={() => void clearClipboardHistory()}
            className="text-[9px] text-rose-400/80 hover:text-rose-300 transition-colors"
          >
            {t('Xóa lịch sử')}
          </button>
        )}
      </div>

      {clipboardItems.length === 0 ? (
        <div className="flex flex-1 flex-col items-center justify-center text-center p-3">
          <div className="flex h-7 w-7 items-center justify-center rounded-full bg-white/[0.05] text-xs text-white/40">
            📋
          </div>
          <div className="mt-1 text-[11px] font-semibold text-white/70">
            {t('Chưa có mục sao chép nào')}
          </div>
          <p className="mt-0.5 text-[9px] text-white/35 max-w-[220px]">
            {t('Sao chép văn bản, đường dẫn web hoặc mã màu Hex (#...) để dán nhanh tại đây.')}
          </p>
        </div>
      ) : (
        <div className="flex-1 overflow-y-auto space-y-1 py-1.5 pr-1 scrollbar-thin">
          {clipboardItems.map((item) => (
            <motion.div
              key={item.id}
              initial={{ opacity: 0, y: -4 }}
              animate={{ opacity: 1, y: 0 }}
              onClick={() => void pasteClipboardItem(item)}
              className="group flex items-center justify-between gap-2 rounded-xl border border-white/[0.05] bg-white/[0.02] px-2 py-1.5 hover:border-[var(--accent)] hover:bg-white/[0.06] cursor-pointer transition-all"
            >
              <div className="flex items-center gap-1.5 min-w-0 flex-1">
                {getItemBadge(item)}
                <span className="text-[10px] text-white/80 group-hover:text-white truncate font-mono">
                  {item.preview}
                </span>
              </div>

              <div className="flex items-center gap-1 shrink-0">
                <span className="rounded bg-[var(--accent)]/20 px-1.5 py-0.5 text-[8px] font-bold text-[var(--accent)] group-hover:bg-[var(--accent)] group-hover:text-white transition-colors">
                  {t('Dán ↵')}
                </span>
              </div>
            </motion.div>
          ))}
        </div>
      )}
    </div>
  );
}
