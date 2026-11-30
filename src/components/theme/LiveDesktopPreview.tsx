import { convertFileSrc } from '@tauri-apps/api/core';
import { useTheme } from '@/hooks/useTheme';
import { isTauri } from '@/lib/env';
import { t } from '@/i18n';

/** Khung mô phỏng Desktop Windows 11 / macOS trực tiếp ở đầu trang Giao diện (Appearance). */
export function LiveDesktopPreview() {
  const { mode, accent, wallpaperPath } = useTheme();
  const isDark = mode.toLowerCase() === 'dark';
  const accentCss = `rgb(${accent.r} ${accent.g} ${accent.b})`;
  const colorizedTaskbar = accent.prevalence === 1;
  const wpSrc = wallpaperPath ? (isTauri ? convertFileSrc(wallpaperPath) : wallpaperPath) : '';

  return (
    <section className="aura-glass-mac overflow-hidden rounded-3xl p-4">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-sm font-semibold text-white">{t('Xem trước Desktop trực tiếp')}</h2>
          <p className="text-[11px] text-white/50">
            {t('Phản chiếu hình nền, chế độ Sáng/Tối và màu nhấn đang áp dụng')}
          </p>
        </div>
        <div className="flex items-center gap-2 text-[10px]">
          <span className="aura-pill-mac rounded-full px-2.5 py-1 font-medium text-white/80">
            {isDark ? t('Chế độ Tối') : t('Chế độ Sáng')}
          </span>
          <span className="aura-pill-mac inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 font-mono text-white/80">
            <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: accentCss }} />
            rgb({accent.r}, {accent.g}, {accent.b})
          </span>
        </div>
      </div>

      {/* Miniature Desktop Canvas */}
      <div className="relative aspect-[21/8] min-h-[160px] w-full overflow-hidden rounded-2xl border border-white/15 bg-[#0c0e18] shadow-inner">
        {wpSrc ? (
          <img
            src={wpSrc}
            alt=""
            className="h-full w-full object-cover"
            decoding="async"
          />
        ) : (
          <div
            className="h-full w-full"
            style={{
              background: `radial-gradient(circle at 25% 30%, ${accentCss}55, transparent 60%), linear-gradient(135deg, #111528, #0a0c14)`,
            }}
          />
        )}

        {/* Miniature Floating App Window (macOS/Fluent Glass) */}
        <div
          className={`absolute left-5 top-4 w-[52%] max-w-[300px] rounded-xl border p-3 shadow-2xl backdrop-blur-md ${
            isDark
              ? 'border-white/20 bg-slate-900/75 text-white'
              : 'border-white/80 bg-white/82 text-slate-900'
          }`}
        >
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-1.5">
              <span className="h-2 w-2 rounded-full bg-rose-400" />
              <span className="h-2 w-2 rounded-full bg-amber-400" />
              <span className="h-2 w-2 rounded-full bg-emerald-400" />
            </div>
            <span className="text-[9px] font-medium opacity-55">AuraDesk</span>
          </div>
          <div className="mt-2.5 flex items-center justify-between gap-2">
            <div className="space-y-1">
              <div className="h-2 w-24 rounded-full bg-current opacity-25" />
              <div className="h-1.5 w-16 rounded-full bg-current opacity-15" />
            </div>
            <span
              className="rounded-lg px-2.5 py-1 text-[9px] font-semibold text-white shadow"
              style={{ backgroundColor: accentCss }}
            >
              {t('Áp dụng')}
            </span>
          </div>
        </div>

        {/* Miniature Taskbar / Dock */}
        <div
          className="absolute inset-x-3 bottom-2.5 flex h-7 items-center justify-center gap-2 rounded-xl border border-white/15 px-3 backdrop-blur-md"
          style={{
            backgroundColor: colorizedTaskbar
              ? `${accentCss}aa`
              : isDark
                ? 'rgba(14, 16, 26, 0.72)'
                : 'rgba(245, 247, 255, 0.78)',
          }}
        >
          <span className="h-3.5 w-3.5 rounded bg-sky-400/90" />
          <span className="h-3.5 w-3.5 rounded bg-amber-400/90" />
          <span
            className="h-3.5 w-3.5 rounded"
            style={{ backgroundColor: accentCss }}
          />
          <span className="h-3.5 w-3.5 rounded bg-emerald-400/90" />
        </div>
      </div>
    </section>
  );
}
