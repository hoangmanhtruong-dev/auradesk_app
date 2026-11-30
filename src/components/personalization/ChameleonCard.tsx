import { useEffect } from 'react';
import { Card } from '@/components/common/Card';
import { usePersonalizationStore } from '@/stores/personalizationStore';
import { useTheme } from '@/hooks/useTheme';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { appPickImageFile } from '@/lib/api';
import { t } from '@/i18n';

export function ChameleonCard() {
  const {
    chameleonPalette,
    isAnalyzingColors,
    autoChameleon,
    setAutoChameleon,
    extractColors,
    applyChameleonAccent,
  } = usePersonalizationStore();
  const { syncAccentFromSystem } = useTheme();

  useEffect(() => {
    void extractColors();
  }, [extractColors]);

  const handleApplyColor = async (hex: string) => {
    playClickSound();
    await applyChameleonAccent(hex);
    await syncAccentFromSystem();
    playSuccessSound();
  };

  const handlePickCustomImage = async () => {
    playClickSound();
    try {
      const selected = await appPickImageFile();
      if (selected) {
        await extractColors(selected);
      }
    } catch (err) {
      console.error('Pick image error:', err);
    }
  };

  return (
    <Card className="aura-glass-mac flex flex-col gap-4 rounded-3xl p-5">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-tr from-amber-500/20 via-pink-500/20 to-indigo-500/20 border border-white/10 text-base shadow-sm">
            🦎
          </div>
          <div>
            <div className="flex items-center gap-2">
              <h3 className="text-sm font-bold tracking-tight text-white">Chameleon Engine</h3>
              <span className="rounded-full bg-indigo-500/20 border border-indigo-400/30 px-2 py-0.5 text-[9px] font-semibold text-indigo-300">
                K-Means AI
              </span>
            </div>
            <p className="text-[11px] text-white/40">
              {t('Trích xuất 5 màu chủ đạo hòa hợp từ hình nền và đồng bộ màu nhấn Windows 11')}
            </p>
          </div>
        </div>

        {/* Auto Chameleon Switch */}
        <div className="flex items-center gap-2 rounded-xl border border-white/[0.08] bg-white/[0.02] px-3 py-1.5">
          <span className="text-[11px] font-medium text-white/60">{t('Tự động theo hình nền')}</span>
          <button
            type="button"
            role="switch"
            aria-checked={autoChameleon}
            onClick={() => {
              playClickSound();
              setAutoChameleon(!autoChameleon);
            }}
            className={`relative inline-flex h-5 w-9 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ease-in-out ${
              autoChameleon ? 'bg-indigo-500' : 'bg-white/15'
            }`}
          >
            <span
              className={`pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow-md ring-0 transition duration-200 ease-in-out ${
                autoChameleon ? 'translate-x-4' : 'translate-x-0.5'
              } mt-0.5`}
            />
          </button>
        </div>
      </div>

      {/* Main Extracted Swatches */}
      {isAnalyzingColors ? (
        <div className="flex h-24 items-center justify-center rounded-2xl border border-dashed border-white/10 bg-white/[0.01]">
          <div className="flex items-center gap-2 text-xs text-white/50">
            <span className="h-4 w-4 rounded-full border-2 border-indigo-400 border-t-transparent animate-spin" />
            {t('Đang phân tích bảng màu bằng K-Means (')}<span className="text-white/80 font-mono">15ms</span>)...
          </div>
        </div>
      ) : chameleonPalette ? (
        <div className="space-y-3.5">
          {/* Top 5 Prominent Colors */}
          <div>
            <div className="mb-1.5 flex items-center justify-between text-[11px] text-white/40">
              <span>{t('5 Màu trích xuất từ hình nền')}</span>
              <span className="font-mono text-[10px] text-white/30 truncate max-w-[220px]">
                {chameleonPalette.source_path.split('\\').pop() || t('Hình nền hiện tại')}
              </span>
            </div>
            <div className="grid grid-cols-5 gap-2.5">
              {chameleonPalette.colors.map((hex, idx) => {
                const isDominant = idx === 0;
                return (
                  <button
                    key={hex + idx}
                    type="button"
                    onClick={() => void handleApplyColor(hex)}
                    className="group relative flex flex-col items-center gap-1.5 rounded-xl border border-white/10 bg-white/[0.02] p-2 transition-all hover:bg-white/[0.06] hover:border-white/20 active:scale-95"
                  >
                    <div
                      className="h-9 w-full rounded-lg shadow-md ring-1 ring-black/20 transition-transform group-hover:scale-105"
                      style={{ backgroundColor: hex }}
                    />
                    <span className="font-mono text-[10px] font-semibold text-white/70 group-hover:text-white">
                      {hex}
                    </span>
                    {isDominant && (
                      <span className="absolute -top-1.5 -right-1.5 rounded-full bg-amber-400 text-black px-1 text-[8px] font-bold shadow">
                        {t('★ Gợi ý')}
                      </span>
                    )}
                  </button>
                );
              })}
            </div>
          </div>

          {/* Windows 11 Accent Palette (8-Shade Bar) */}
          {chameleonPalette.accent_palette_hex.length > 0 && (
            <div>
              <div className="mb-1.5 flex items-center justify-between text-[11px] text-white/40">
                <span>{t('Bảng 8 sắc thái Windows 11 (AccentPalette)')}</span>
                <span className="text-[10px] text-white/30">{t('Áp dụng trực tiếp vào Start & Taskbar')}</span>
              </div>
              <div className="flex h-7 w-full overflow-hidden rounded-xl border border-white/10 shadow-inner">
                {chameleonPalette.accent_palette_hex.map((hex, idx) => (
                  <button
                    key={hex + idx}
                    type="button"
                    title={t('Sắc độ {0}: {1}', idx + 1, hex)}
                    onClick={() => void handleApplyColor(hex)}
                    className="flex-1 transition-transform hover:scale-110 hover:z-10 relative group"
                    style={{ backgroundColor: hex }}
                  >
                    <span className="sr-only">{hex}</span>
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>
      ) : (
        <div className="flex h-20 items-center justify-center rounded-xl bg-white/[0.02] text-xs text-white/40">
          {t('Chưa có dữ liệu màu trích xuất')}
        </div>
      )}

      {/* Action Footer */}
      <div className="flex flex-wrap items-center justify-between gap-2 border-t border-white/[0.06] pt-3">
        <button
          type="button"
          onClick={() => void extractColors()}
          disabled={isAnalyzingColors}
          className="flex items-center gap-1.5 rounded-lg bg-white/10 px-3 py-1.5 text-xs font-semibold text-white transition-all hover:bg-white/15 active:scale-95 disabled:opacity-50"
        >
          <span>🔄</span>
          <span>{t('Phân tích lại hình nền')}</span>
        </button>

        <button
          type="button"
          onClick={() => void handlePickCustomImage()}
          className="flex items-center gap-1.5 rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-xs font-semibold text-white/80 transition-all hover:bg-white/10 hover:text-white active:scale-95"
        >
          <span>🖼️</span>
          <span>{t('Trích xuất từ ảnh khác...')}</span>
        </button>
      </div>
    </Card>
  );
}
