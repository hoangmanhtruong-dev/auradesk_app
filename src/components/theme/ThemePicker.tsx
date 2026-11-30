import { motion } from 'framer-motion';
import { Card } from '@/components/common/Card';
import { IconMoon, IconSun } from '@/components/common/Icons';
import { useTheme } from '@/hooks/useTheme';
import { playClickSound } from '@/lib/sound';
import type { ThemeMode } from '@/lib/api';
import { t } from '@/i18n';

const OPTIONS: Array<{
  mode: ThemeMode;
  label: string;
  icon: typeof IconSun;
}> = [
  { mode: 'Dark', label: t('Tối (Dark)'), icon: IconMoon },
  { mode: 'Light', label: t('Sáng (Light)'), icon: IconSun },
];

export function ThemePicker() {
  const { mode, setMode, isLoading, error } = useTheme();

  const handleSelect = (nextMode: ThemeMode) => {
    if (nextMode !== mode) {
      playClickSound();
      void setMode(nextMode);
    }
  };

  return (
    <Card
      title={t('Chế độ giao diện')}
      subtitle={t('Đồng bộ Start, Explorer và ứng dụng Windows')}
      icon={<IconSun width={16} height={16} />}
      className="h-auto"
    >
      {/* Segmented Pill Switch */}
      <div className="relative flex items-center rounded-2xl border border-white/[0.08] bg-black/40 p-1.5 backdrop-blur-xl">
        {OPTIONS.map((option) => {
          const Icon = option.icon;
          const isActive = mode === option.mode;

          return (
            <button
              key={option.mode}
              type="button"
              onClick={() => handleSelect(option.mode)}
              disabled={isLoading}
              className={`relative z-10 flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 text-xs font-semibold transition-colors duration-200 disabled:opacity-50 ${
                isActive ? 'text-white' : 'text-white/45 hover:text-white/80'
              }`}
            >
              {isActive && (
                <motion.span
                  layoutId="theme-pill-active"
                  transition={{ type: 'spring', stiffness: 500, damping: 35 }}
                  className="absolute inset-0 rounded-xl bg-white/[0.12] border border-white/20 shadow-md backdrop-blur-md"
                />
              )}
              <Icon
                width={15}
                height={15}
                className={`relative z-10 ${isActive ? 'text-[var(--accent)]' : 'text-white/40'}`}
              />
              <span className="relative z-10">{option.label}</span>
            </button>
          );
        })}
      </div>

      {isLoading && (
        <div className="mt-2 text-[10px] text-amber-300/80 animate-pulse">
          {t('Đang áp dụng thay đổi lên Windows...')}
        </div>
      )}

      {error && (
        <div className="mt-2 rounded-xl border border-rose-500/20 bg-rose-500/10 p-2 text-[10px] text-rose-300">
          {t('Lỗi:')} {error}
        </div>
      )}

      <div className="mt-3 flex items-center justify-between text-[11px] text-white/40 border-t border-white/[0.05] pt-2.5">
        <span>{t('Đang áp dụng:')}</span>
        <span className="font-semibold text-white/80">
          {mode === 'Dark' ? t('🌙 Chế độ Tối (Eye-Care)') : t('☀️ Chế độ Sáng')}
        </span>
      </div>
    </Card>
  );
}
