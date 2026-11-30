import { useStatusToasts } from '@/hooks/useStatusToasts';
import { useState } from 'react';
import { Card } from '@/components/common/Card';
import { useAuraPackStore } from '@/stores/aurapackStore';
import { useTheme } from '@/hooks/useTheme';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { t } from '@/i18n';

const WINDOWS_RESERVED_PACK_ID_RE = /^(con|prn|aux|nul|com[1-9]|lpt[1-9])$/i;

/**
 * Chuẩn hóa tên gói (kể cả tiếng Việt có dấu, ký tự đặc biệt, fullwidth hoặc chuỗi rỗng) thành ID ASCII
 * hợp lệ với `validate_pack_id` ở Rust: chỉ gồm `[a-z0-9_-]`, không rỗng, tối đa 64 ký tự,
 * và không trùng tên thiết bị dành riêng của Windows (CON, NUL, COM1..9, LPT1..9...).
 */
export function sanitizeAuraPackId(name: string, now = Date.now()): string {
  const normalized = name
    .normalize('NFKD')
    .replace(/\p{M}/gu, '')
    .replace(/[đĐ]/g, 'd')
    .toLowerCase()
    .replace(/[^a-z0-9_-]+/g, '-')
    .replace(/-+/g, '-')
    .replace(/^[-_]+|[-_]+$/g, '')
    .slice(0, 64)
    .replace(/[-_]+$/g, '');

  if (normalized.length > 0 && !WINDOWS_RESERVED_PACK_ID_RE.test(normalized)) {
    return normalized;
  }

  const safeNow = Number.isFinite(now) ? Math.max(0, Math.trunc(now)) : Date.now();
  return `aura-pack-${safeNow}`.slice(0, 64);
}

export function AuraStudioSection() {
  const {
    importedPack,
    isExporting,
    isImporting,
    isApplying,
    statusMessage,
    errorMessage,
    exportPack,
    importPack,
    applyImportedPack,
    clearImportedPack,
  } = useAuraPackStore();

  const { accent, mode, wallpaperPath } = useTheme();

  // State cho bộ mix-and-match xuất gói
  const [packName, setPackName] = useState('My Aura Preset');
  const [packAuthor, setPackAuthor] = useState('AuraDesk User');
  const [packDesc, setPackDesc] = useState(t('Bộ phối màu cá nhân hóa thiết kế với Aura Studio'));
  const [selectedSound, setSelectedSound] = useState<string>('retro_8bit');
  const [includeWallpaper, setIncludeWallpaper] = useState(true);

  const currentHex = `#${accent.r.toString(16).padStart(2, '0')}${accent.g
    .toString(16)
    .padStart(2, '0')}${accent.b.toString(16).padStart(2, '0')}`.toUpperCase();

  const handleExport = async () => {
    playClickSound();
    const createdAt = Date.now();
    const trimmedName = packName.trim() || 'Aura Pack';
    const manifest = {
      schema_version: '1.0',
      id: sanitizeAuraPackId(trimmedName, createdAt),
      name: trimmedName,
      author: packAuthor.trim() || 'AuraDesk User',
      description: packDesc.trim(),
      created_at: createdAt,
      theme_mode: mode,
      accent_hex: currentHex,
      sound_scheme_id: selectedSound,
      has_wallpaper_asset: includeWallpaper && Boolean(wallpaperPath),
    };

    const out = await exportPack(manifest, includeWallpaper ? wallpaperPath : null);
    if (out) playSuccessSound();
  };

  const handleImport = async () => {
    playClickSound();
    const result = await importPack();
    if (result) playSuccessSound();
  };

  const handleApplyImported = async () => {
    playClickSound();
    const ok = await applyImportedPack();
    if (ok) playSuccessSound();
  };

  useStatusToasts(statusMessage, errorMessage);

  return (
    <Card className="flex flex-col justify-between gap-4 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
      <div className="space-y-4">
        {/* Header */}
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2.5">
            <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-tr from-emerald-500/20 via-cyan-500/20 to-blue-500/20 border border-white/10 text-base shadow-sm">
              🎨
            </div>
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-sm font-bold tracking-tight text-white">{t('Aura Studio & Gói .aurapack')}</h3>
                <span className="rounded-full bg-cyan-500/20 border border-cyan-400/30 px-2 py-0.5 text-[9px] font-semibold text-cyan-300">
                  Community Share
                </span>
              </div>
              <p className="text-[11px] text-white/40">
                {t('Phối ghép Hình nền + Màu nhấn + Âm thanh và xuất file .aurapack để chia sẻ')}
              </p>
            </div>
          </div>

          {/* Action Buttons */}
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => void handleImport()}
              disabled={isImporting}
              className="flex items-center gap-1.5 rounded-lg border border-white/10 bg-white/[0.04] px-3 py-1.5 text-xs font-semibold text-white/90 hover:bg-white/10 hover:text-white transition-all active:scale-95 disabled:opacity-50"
            >
              <span>📥</span>
              <span>{isImporting ? t('Đang nạp...') : t('Nhập gói .aurapack')}</span>
            </button>
          </div>
        </div>

        {/* Imported Pack Preview Card (nếu vừa import) */}
        {importedPack && (
          <div className="rounded-2xl border border-cyan-400/40 bg-cyan-950/30 p-4 space-y-3">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-2">
                <span className="text-base">📦</span>
                <div>
                  <h4 className="text-xs font-bold text-white">{importedPack.manifest.name}</h4>
                  <p className="text-[10px] text-cyan-200/60">{t('Tác giả:')} {importedPack.manifest.author}</p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => clearImportedPack()}
                className="text-[10px] text-white/40 hover:text-white"
              >
                {t('✕ Đóng')}
              </button>
            </div>
            <p className="text-xs text-white/70 italic">&ldquo;{importedPack.manifest.description}&rdquo;</p>
            <div className="flex flex-wrap items-center gap-2 text-[10px]">
              <span className="rounded-md bg-white/10 px-2 py-0.5 text-white">
                Mode: {importedPack.manifest.theme_mode}
              </span>
              <span
                className="rounded-md px-2 py-0.5 text-white font-mono shadow"
                style={{ backgroundColor: importedPack.manifest.accent_hex }}
              >
                {importedPack.manifest.accent_hex}
              </span>
              {importedPack.manifest.sound_scheme_id && (
                <span className="rounded-md bg-white/10 px-2 py-0.5 text-white">
                  {t('Âm thanh:')} {importedPack.manifest.sound_scheme_id}
                </span>
              )}
              {importedPack.extracted_wallpaper_path && (
                <span className="rounded-md bg-emerald-500/20 text-emerald-300 border border-emerald-400/30 px-2 py-0.5">
                  {t('✓ Kèm hình nền')}
                </span>
              )}
            </div>
            <button
              type="button"
              onClick={() => void handleApplyImported()}
              disabled={isApplying}
              className="w-full rounded-xl bg-gradient-to-r from-cyan-500 to-blue-600 py-2 text-xs font-bold text-white shadow-lg hover:from-cyan-400 hover:to-blue-500 active:scale-95 disabled:opacity-50"
            >
              {isApplying ? t('Đang áp dụng vào Windows...') : t('⚡ Áp dụng trọn vẹn vào Windows (1-Click)')}
            </button>
          </div>
        )}

        {/* Studio Mix & Match Inputs */}
        <div className="space-y-3 rounded-2xl border border-white/[0.06] bg-black/30 p-3.5 text-xs">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label className="text-[10px] font-semibold text-white/50 block mb-1">{t('Tên gói bộ phối:')}</label>
              <input
                type="text"
                value={packName}
                onChange={(e) => setPackName(e.target.value)}
                className="w-full rounded-lg border border-white/10 bg-white/5 px-2.5 py-1.5 text-xs text-white placeholder-white/30 focus:outline-none focus:ring-1 focus:ring-cyan-400"
              />
            </div>
            <div>
              <label className="text-[10px] font-semibold text-white/50 block mb-1">{t('Tác giả (Creator):')}</label>
              <input
                type="text"
                value={packAuthor}
                onChange={(e) => setPackAuthor(e.target.value)}
                className="w-full rounded-lg border border-white/10 bg-white/5 px-2.5 py-1.5 text-xs text-white placeholder-white/30 focus:outline-none focus:ring-1 focus:ring-cyan-400"
              />
            </div>
          </div>

          <div>
            <label className="text-[10px] font-semibold text-white/50 block mb-1">{t('Mô tả gói:')}</label>
            <input
              type="text"
              value={packDesc}
              onChange={(e) => setPackDesc(e.target.value)}
              className="w-full rounded-lg border border-white/10 bg-white/5 px-2.5 py-1.5 text-xs text-white placeholder-white/30 focus:outline-none focus:ring-1 focus:ring-cyan-400"
            />
          </div>

          {/* Elements currently selected */}
          <div className="grid grid-cols-2 sm:grid-cols-3 gap-2 pt-1">
            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-2">
              <span className="text-[9px] text-white/40 block">{t('Màu nhấn hiện tại:')}</span>
              <div className="flex items-center gap-1.5 mt-1 font-mono text-[11px] font-bold text-white">
                <span className="h-3.5 w-3.5 rounded-full shadow" style={{ backgroundColor: currentHex }} />
                <span>{currentHex}</span>
              </div>
            </div>

            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-2">
              <span className="text-[9px] text-white/40 block">{t('Chủ đề âm thanh:')}</span>
              <select
                value={selectedSound}
                onChange={(e) => setSelectedSound(e.target.value)}
                className="w-full mt-1 border-none bg-transparent p-0 text-[11px] font-bold text-white focus:outline-none"
              >
                <option value="retro_8bit" className="bg-zinc-900">🎮 Retro 8-bit</option>
                <option value="matcha_pastel" className="bg-zinc-900">🍵 Matcha Zen</option>
                <option value="cyber_neon" className="bg-zinc-900">⚡ Cyberpunk</option>
                <option value="windows_default" className="bg-zinc-900">{t('🪟 Windows Gốc')}</option>
              </select>
            </div>

            <div className="rounded-xl border border-white/[0.06] bg-white/[0.02] p-2 flex flex-col justify-between">
              <span className="text-[9px] text-white/40 block">{t('Đính kèm hình nền:')}</span>
              <label className="flex items-center gap-1.5 mt-1 cursor-pointer">
                <input
                  type="checkbox"
                  checked={includeWallpaper}
                  onChange={(e) => setIncludeWallpaper(e.target.checked)}
                  className="rounded border-white/20 bg-white/10 text-cyan-500 focus:ring-0"
                />
                <span className="text-[10px] text-white/80">{t('Kèm file ảnh')}</span>
              </label>
            </div>
          </div>
        </div>
      </div>

      {/* Footer Action */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-white/[0.06] pt-3">
        <span className="text-[10px] text-white/40">{t('Gói file nén .aurapack độc lập · Tương thích 100% AuraDesk')}</span>
        <button
          type="button"
          onClick={() => void handleExport()}
          disabled={isExporting}
          className="flex items-center gap-1.5 rounded-lg bg-emerald-600 px-4 py-1.5 text-xs font-bold text-white shadow-md hover:bg-emerald-500 active:scale-95 disabled:opacity-50"
        >
          <span>💾</span>
          <span>{isExporting ? t('Đang đóng gói...') : t('Xuất gói .aurapack')}</span>
        </button>
      </div>
    </Card>
  );
}
