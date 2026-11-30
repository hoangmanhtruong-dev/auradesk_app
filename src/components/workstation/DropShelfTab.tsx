import React, { useEffect } from 'react';
import { motion } from 'framer-motion';
import { getCurrentWebview } from '@tauri-apps/api/webview';
import { useWorkstationStore } from '@/stores/workstationStore';
import type { DropShelfItem } from '@/stores/workstationStore';
import { isTauri } from '@/lib/env';
import { t } from '@/i18n';

function inferTypeFromPath(filePath: string): string {
  const ext = filePath.split('.').pop()?.toLowerCase() ?? '';
  if (['png', 'jpg', 'jpeg', 'gif', 'webp', 'bmp', 'svg'].includes(ext)) return 'image';
  if (ext === 'pdf') return 'application/pdf';
  if (['mp3', 'wav', 'flac', 'ogg', 'm4a'].includes(ext)) return 'audio';
  if (['mp4', 'mkv', 'webm', 'mov', 'avi'].includes(ext)) return 'video';
  if (['zip', 'rar', '7z', 'tar', 'gz'].includes(ext)) return 'application/zip';
  if (['txt', 'md', 'json', 'csv', 'log'].includes(ext)) return 'text/plain';
  return 'file';
}

export function DropShelfTab() {
  const {
    shelfItems,
    isDraggingOver,
    setIsDraggingOver,
    addShelfItem,
    removeShelfItem,
    clearShelf,
    openFileInExplorer,
    revealFileInExplorer,
  } = useWorkstationStore();

  // Đăng ký Tauri v2 native Drag & Drop để lấy đường dẫn tệp thực sự trên Windows WebView2
  useEffect(() => {
    if (!isTauri) return;
    let cancelled = false;
    let unlisten: (() => void) | null = null;

    void getCurrentWebview()
      .onDragDropEvent((event) => {
        const payload = event.payload;
        if (payload.type === 'enter' || payload.type === 'over') {
          setIsDraggingOver(true);
        } else if (payload.type === 'leave') {
          setIsDraggingOver(false);
        } else if (payload.type === 'drop') {
          setIsDraggingOver(false);
          for (const filePath of payload.paths) {
            const name = filePath.split(/[\\/]/).pop() || filePath;
            addShelfItem({
              name,
              type: inferTypeFromPath(filePath),
              path: filePath,
            });
          }
        }
      })
      .then((fn) => {
        if (cancelled) fn();
        else unlisten = fn;
      })
      .catch((err) => console.warn('onDragDropEvent unavailable:', err));

    return () => {
      cancelled = true;
      unlisten?.();
    };
  }, [addShelfItem, setIsDraggingOver]);

  const handleDragOver = (e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDraggingOver(true);
  };

  const handleDragLeave = (e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDraggingOver(false);
  };

  const handleDrop = (e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDraggingOver(false);

    // 1. Files drop (chỉ xử lý qua HTML5 trên browser; trong Tauri native `onDragDropEvent` đã xử lý đường dẫn thực)
    if (!isTauri && e.dataTransfer.files && e.dataTransfer.files.length > 0) {
      Array.from(e.dataTransfer.files).forEach((file) => {
        const fullPath = (file as unknown as { path?: string }).path || '';
        addShelfItem({
          name: file.name,
          size: file.size,
          type: file.type || 'file',
          path: fullPath,
        });
      });
      return;
    }

    // 2. Text / Link drop
    const text = e.dataTransfer.getData('text/plain');
    if (text) {
      addShelfItem({
        name: text.length > 30 ? `${text.substring(0, 30)}...` : text,
        type: text.startsWith('http') ? 'url' : 'text',
        content: text,
      });
    }
  };

  const formatFileSize = (bytes?: number) => {
    if (!bytes) return '';
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  };

  const getFileIcon = (item: DropShelfItem) => {
    if (item.type === 'url') return '🔗';
    if (item.type.includes('image')) return '🖼️';
    if (item.type.includes('pdf')) return '📕';
    if (item.type.includes('audio') || item.type.includes('music')) return '🎵';
    if (item.type.includes('video')) return '🎬';
    if (item.type.includes('zip') || item.type.includes('rar')) return '📦';
    if (item.type.includes('text') || item.content) return '📝';
    return '📄';
  };

  return (
    <div
      onDragOver={handleDragOver}
      onDragLeave={handleDragLeave}
      onDrop={handleDrop}
      className={`relative flex flex-col h-[148px] rounded-2xl border p-2 transition-all ${
        isDraggingOver
          ? 'border-emerald-400 bg-emerald-400/10 shadow-[0_0_24px_rgba(52,211,153,0.2)]'
          : 'border-white/[0.08] bg-white/[0.03]'
      }`}
    >
      {/* Drop Target Overlay when dragging */}
      {isDraggingOver && (
        <div className="absolute inset-0 z-30 flex flex-col items-center justify-center rounded-2xl bg-black/85 backdrop-blur-md">
          <span className="text-2xl animate-bounce">📥</span>
          <span className="mt-1 text-xs font-bold text-emerald-300">
            {t('Thả file hoặc text vào Drop Shelf')}
          </span>
        </div>
      )}

      {shelfItems.length === 0 ? (
        <div className="flex flex-1 flex-col items-center justify-center text-center p-3">
          <div className="flex h-8 w-8 items-center justify-center rounded-full bg-white/[0.05] text-sm text-white/40">
            📥
          </div>
          <div className="mt-1 text-[11px] font-semibold text-white/70">
            {t('Khay chứa tạm thời (Drop Shelf)')}
          </div>
          <p className="mt-0.5 text-[9px] text-white/35 max-w-[240px]">
            {t('Kéo thả bất kỳ file, ảnh, hoặc văn bản nào vào đây để lưu tạm, sau đó kéo sang thư mục khác.')}
          </p>
        </div>
      ) : (
        <div className="flex-1 flex flex-col min-h-0">
          {/* Header & item count */}
          <div className="flex items-center justify-between pb-1 border-b border-white/[0.06] text-[10px]">
            <span className="font-semibold text-white/70">
              {t('Đang chứa')} {shelfItems.length} {t('mục')}
            </span>
            <button
              onClick={clearShelf}
              className="text-[9px] text-rose-400/80 hover:text-rose-300 transition-colors"
            >
              {t('Dọn sạch')}
            </button>
          </div>

          {/* Scrollable list */}
          <div className="flex-1 overflow-y-auto space-y-1.5 py-1.5 pr-1 scrollbar-thin">
            {shelfItems.map((item) => (
              <motion.div
                key={item.id}
                initial={{ opacity: 0, x: -6 }}
                animate={{ opacity: 1, x: 0 }}
                exit={{ opacity: 0, scale: 0.95 }}
                className="group flex items-center justify-between gap-2 rounded-xl border border-white/[0.05] bg-white/[0.03] px-2 py-1 hover:border-white/15 hover:bg-white/[0.06] transition-all"
              >
                <div className="flex items-center gap-1.5 min-w-0 flex-1">
                  <span className="text-xs shrink-0">{getFileIcon(item)}</span>
                  <div className="min-w-0 flex-1">
                    <div className="text-[10px] font-medium text-white truncate" title={item.name}>
                      {item.name}
                    </div>
                    {item.size && (
                      <div className="text-[8px] text-white/40">
                        {formatFileSize(item.size)}
                      </div>
                    )}
                  </div>
                </div>

                {/* Actions */}
                <div className="flex items-center gap-1 shrink-0">
                  {item.path && (
                    <>
                      <button
                        onClick={() => void openFileInExplorer(item.path)}
                        title={t('Mở file')}
                        className="rounded px-1.5 py-0.5 text-[8px] font-medium bg-white/[0.06] text-white/70 hover:bg-white/[0.12] hover:text-white"
                      >
                        {t('Mở')}
                      </button>
                      <button
                        onClick={() => void revealFileInExplorer(item.path)}
                        title={t('Xem vị trí trong Explorer')}
                        className="rounded px-1.5 py-0.5 text-[8px] font-medium bg-white/[0.06] text-white/70 hover:bg-white/[0.12] hover:text-white"
                      >
                        {t('Vị trí')}
                      </button>
                    </>
                  )}
                  {item.content && (
                    <button
                      onClick={() => void navigator.clipboard.writeText(item.content || '')}
                      title={t('Sao chép nội dung')}
                      className="rounded px-1.5 py-0.5 text-[8px] font-medium bg-white/[0.06] text-white/70 hover:bg-white/[0.12] hover:text-white"
                    >
                      Copy
                    </button>
                  )}
                  <button
                    onClick={() => removeShelfItem(item.id)}
                    title={t('Xóa mục này')}
                    className="flex h-4 w-4 items-center justify-center rounded text-[9px] text-white/30 hover:text-rose-400 hover:bg-rose-500/10"
                  >
                    ×
                  </button>
                </div>
              </motion.div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
