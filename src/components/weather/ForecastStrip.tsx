import { IconCloud, IconCloudSun, IconDroplet, IconMoon, IconSun } from '@/components/common/Icons';
import { localeTag, t } from '@/i18n';
import type { HourlyPoint, WeatherForecast } from '@/lib/api';

function SymbolIcon({ point }: { point: HourlyPoint }) {
  const s = point.symbol_code;
  const props = { width: 16, height: 16 };
  if (point.rainy) return <IconDroplet {...props} className="text-sky-300" />;
  if (s.startsWith('clearsky')) {
    return s.endsWith('_day') ? (
      <IconSun {...props} className="text-amber-300" />
    ) : (
      <IconMoon {...props} className="text-indigo-200" />
    );
  }
  if (s.startsWith('fair') || s.startsWith('partlycloudy')) {
    return <IconCloudSun {...props} className="text-amber-200/80" />;
  }
  return <IconCloud {...props} className="text-white/60" />;
}

function clock(unix: number, withMinutes = true) {
  return new Date(unix * 1000).toLocaleTimeString(
    localeTag,
    withMinutes ? { hour: '2-digit', minute: '2-digit' } : { hour: '2-digit' },
  );
}

function HourlyTempCurve({ points }: { points: HourlyPoint[] }) {
  if (points.length < 2) return null;
  const temps = points.map((p) => p.temperature_c);
  const minT = Math.min(...temps);
  const maxT = Math.max(...temps);
  const range = Math.max(1, maxT - minT);
  const width = Math.max(240, points.length * 52);
  const height = 42;
  const padY = 8;

  const coords = points.map((p, i) => {
    const x = (i / (points.length - 1)) * (width - 24) + 12;
    const y = height - padY - ((p.temperature_c - minT) / range) * (height - padY * 2);
    return { x, y };
  });

  const linePath = coords
    .map((pt, i) => `${i === 0 ? 'M' : 'L'} ${pt.x.toFixed(1)} ${pt.y.toFixed(1)}`)
    .join(' ');
  const areaPath = `${linePath} L ${coords[coords.length - 1].x.toFixed(1)} ${height} L ${coords[0].x.toFixed(1)} ${height} Z`;

  return (
    <svg
      viewBox={`0 0 ${width} ${height}`}
      className="mb-1.5 h-10 w-full overflow-visible"
      preserveAspectRatio="none"
      aria-hidden="true"
    >
      <defs>
        <linearGradient id="auraTempFill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="var(--accent)" stopOpacity="0.32" />
          <stop offset="100%" stopColor="var(--accent)" stopOpacity="0" />
        </linearGradient>
      </defs>
      <path d={areaPath} fill="url(#auraTempFill)" />
      <path
        d={linePath}
        fill="none"
        stroke="var(--accent)"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      {coords.map((pt, idx) => (
        <circle key={idx} cx={pt.x} cy={pt.y} r="2.2" fill="#fff" fillOpacity="0.85" />
      ))}
    </svg>
  );
}

/** Dải dự báo 24 giờ tới (kèm đường cong nhiệt độ SVG) + giờ mặt trời mọc/lặn. */
export function ForecastStrip({ forecast }: { forecast: WeatherForecast | null }) {
  if (!forecast) return null;

  return (
    <div className="aura-glass-subcard rounded-2xl p-4">
      <div className="mb-2 flex items-center justify-between">
        <span className="text-[11px] font-semibold uppercase tracking-[0.14em] text-white/50">
          {t('Dự báo 24 giờ tới')}
        </span>
        <div className="flex items-center gap-3 text-[11px] text-white/60">
          {forecast.polar ? (
            <span>
              {forecast.polar === 'day'
                ? t('Mặt trời không lặn hôm nay')
                : t('Mặt trời không mọc hôm nay')}
            </span>
          ) : (
            <>
              <span className="inline-flex items-center gap-1">
                <IconSun width={12} height={12} className="text-amber-300" /> {t('Mọc')}{' '}
                {forecast.sunrise ? clock(forecast.sunrise) : '—'}
              </span>
              <span className="inline-flex items-center gap-1">
                <IconMoon width={12} height={12} className="text-indigo-200" /> {t('Lặn')}{' '}
                {forecast.sunset ? clock(forecast.sunset) : '—'}
              </span>
            </>
          )}
        </div>
      </div>

      {forecast.hourly.length > 0 && (
        <div className="overflow-x-auto pb-1">
          <div style={{ minWidth: `${Math.max(420, forecast.hourly.length * 52)}px` }}>
            <HourlyTempCurve points={forecast.hourly} />
            <ol className="grid gap-1.5" style={{ gridTemplateColumns: `repeat(${forecast.hourly.length}, minmax(46px, 1fr))` }} aria-label={t('Dự báo theo giờ')}>
              {forecast.hourly.map((h, idx) => (
                <li
                  key={h.time}
                  className={`flex flex-col items-center gap-1 rounded-xl border px-1 py-2 transition-colors ${
                    idx === 0
                      ? 'border-white/20 bg-white/[0.08]'
                      : 'border-white/[0.06] bg-white/[0.02]'
                  }`}
                >
                  <span className="text-[10px] text-white/50">
                    {idx === 0 ? t('Bây giờ') : `${clock(h.time, false)}h`}
                  </span>
                  <SymbolIcon point={h} />
                  <span className="text-[12px] font-semibold tabular-nums text-white/90">
                    {Math.round(h.temperature_c)}°
                  </span>
                  {(h.precipitation_mm ?? 0) > 0.05 && (
                    <span className="text-[9px] tabular-nums text-sky-300">
                      {h.precipitation_mm!.toFixed(1)}mm
                    </span>
                  )}
                </li>
              ))}
            </ol>
          </div>
        </div>
      )}
    </div>
  );
}
