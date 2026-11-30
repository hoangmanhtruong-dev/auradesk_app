import { IconCloud, IconCloudSun, IconDroplet, IconSun } from '@/components/common/Icons';
import { localeTag, t } from '@/i18n';
import type { DailyPoint } from '@/lib/api';

function DailyIcon({ day }: { day: DailyPoint }) {
  const props = { width: 16, height: 16 };
  if (day.rainy) return <IconDroplet {...props} className="text-sky-300" />;
  if (day.symbol_code.startsWith('clearsky') || day.symbol_code.startsWith('fair')) {
    return <IconSun {...props} className="text-amber-300" />;
  }
  if (day.symbol_code.startsWith('partlycloudy')) {
    return <IconCloudSun {...props} className="text-amber-200/85" />;
  }
  return <IconCloud {...props} className="text-white/60" />;
}

function formatDayLabel(isoDate: string, index: number): string {
  if (index === 0) return t('Hôm nay');
  const d = new Date(`${isoDate}T12:00:00Z`);
  if (Number.isNaN(d.getTime())) return isoDate;
  return d.toLocaleDateString(localeTag, { weekday: 'short', day: '2-digit', month: '2-digit' });
}

/** Dự báo 7 ngày theo phong cách thanh nhiệt độ gradient Apple Weather. */
export function DailyForecastCard({ daily }: { daily: DailyPoint[] }) {
  if (!daily || daily.length === 0) return null;

  const globalMin = Math.min(...daily.map((d) => d.temp_min));
  const globalMax = Math.max(...daily.map((d) => d.temp_max));
  const span = Math.max(1, globalMax - globalMin);

  return (
    <div className="aura-glass-subcard rounded-2xl p-4">
      <div className="mb-3 flex items-center justify-between">
        <span className="text-[11px] font-semibold uppercase tracking-[0.14em] text-white/50">
          {t('Dự báo 7 ngày tới')}
        </span>
        <span className="text-[11px] text-white/40">
          {Math.round(globalMin)}° – {Math.round(globalMax)}°C
        </span>
      </div>

      <ol className="divide-y divide-white/[0.06]">
        {daily.map((day, idx) => {
          const leftPct = ((day.temp_min - globalMin) / span) * 100;
          const widthPct = Math.max(10, ((day.temp_max - day.temp_min) / span) * 100);
          return (
            <li key={day.date} className="flex items-center gap-3 py-2 text-xs">
              <span className="w-24 shrink-0 font-medium text-white/85">
                {formatDayLabel(day.date, idx)}
              </span>
              <span className="flex w-8 shrink-0 items-center justify-center">
                <DailyIcon day={day} />
              </span>
              <span className="w-8 shrink-0 text-right tabular-nums text-white/50">
                {Math.round(day.temp_min)}°
              </span>
              <div className="relative h-1.5 flex-1 overflow-hidden rounded-full bg-white/[0.08]">
                <div
                  className="absolute inset-y-0 rounded-full bg-gradient-to-r from-sky-400 via-amber-300 to-orange-400"
                  style={{ left: `${leftPct}%`, width: `${Math.min(100 - leftPct, widthPct)}%` }}
                />
              </div>
              <span className="w-8 shrink-0 text-right font-semibold tabular-nums text-white">
                {Math.round(day.temp_max)}°
              </span>
            </li>
          );
        })}
      </ol>
    </div>
  );
}
