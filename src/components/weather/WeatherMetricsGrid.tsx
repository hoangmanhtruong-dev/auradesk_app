import { t } from '@/i18n';
import type { AirQualityInfo, WeatherDetails } from '@/lib/api';

interface WeatherMetricsGridProps {
  details?: WeatherDetails | null;
  aqi?: AirQualityInfo | null;
}

function windDirectionLabel(deg: number): string {
  const dirs = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
  return dirs[Math.round(((deg % 360) / 45)) % 8];
}

function uvLevelLabel(uv: number): string {
  if (uv <= 2) return t('Thấp');
  if (uv <= 5) return t('Trung bình');
  if (uv <= 7) return t('Cao');
  if (uv <= 10) return t('Rất cao');
  return t('Cực đại');
}

function aqiLabel(aqi?: number | null): { text: string; color: string } {
  if (aqi == null) return { text: '—', color: 'text-white/45' };
  if (aqi <= 50) return { text: t('Tốt'), color: 'text-emerald-300' };
  if (aqi <= 100) return { text: t('Trung bình'), color: 'text-amber-300' };
  if (aqi <= 150) return { text: t('Kém (nhạy cảm)'), color: 'text-orange-300' };
  return { text: t('Ô nhiễm'), color: 'text-rose-300' };
}

/** Lưới 6 chỉ số khí quyển chuẩn macOS/Apple Weather (kính mờ nhẹ, không lồng backdrop-filter). */
export function WeatherMetricsGrid({ details, aqi }: WeatherMetricsGridProps) {
  const aqiMeta = aqiLabel(aqi?.us_aqi);
  const uv = details ? Math.round(details.uv_index * 10) / 10 : null;
  const windKmh = details ? Math.round(details.wind_speed_ms * 3.6) : null;

  const tiles = [
    {
      label: t('Chỉ số UV'),
      value: uv != null ? `${uv}` : '—',
      sub: uv != null ? uvLevelLabel(uv) : t('Chưa có dữ liệu'),
      accent: uv != null && uv >= 6 ? 'text-amber-300' : 'text-white',
    },
    {
      label: t('Gió'),
      value: windKmh != null ? `${windKmh} km/h` : '—',
      sub: details
        ? `${t('Hướng')} ${windDirectionLabel(details.wind_direction_deg)} (${Math.round(details.wind_direction_deg)}°)`
        : '—',
      accent: 'text-white',
    },
    {
      label: t('Độ ẩm'),
      value: details ? `${Math.round(details.humidity)}%` : '—',
      sub: details ? `${t('Điểm sương')} ${Math.round(details.dew_point_c)}°C` : '—',
      accent: 'text-sky-200',
    },
    {
      label: t('Áp suất'),
      value: details ? `${Math.round(details.pressure_hpa)} hPa` : '—',
      sub:
        details && details.pressure_hpa >= 1015
          ? t('Áp cao ổn định')
          : details && details.pressure_hpa <= 1005
            ? t('Áp thấp')
            : t('Bình thường'),
      accent: 'text-white',
    },
    {
      label: t('Mây & Mưa'),
      value: details ? `${Math.round(details.cloud_percent)}%` : '—',
      sub: details
        ? `${t('Lượng mưa')}: ${details.precipitation_mm.toFixed(1)} mm`
        : '—',
      accent: 'text-white',
    },
    {
      label: t('Chất lượng không khí'),
      value: aqi?.us_aqi != null ? `AQI ${aqi.us_aqi}` : '—',
      sub:
        aqi?.pm2_5 != null
          ? `${aqiMeta.text} · PM2.5 ${aqi.pm2_5.toFixed(1)} µg/m³`
          : aqiMeta.text,
      accent: aqiMeta.color,
    },
  ];

  return (
    <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3">
      {tiles.map((tile) => (
        <div
          key={tile.label}
          className="aura-glass-subcard flex flex-col justify-between rounded-2xl p-3.5 transition-transform duration-200 hover:-translate-y-0.5"
        >
          <span className="text-[10px] font-semibold uppercase tracking-[0.12em] text-white/45">
            {tile.label}
          </span>
          <div className={`mt-2 text-xl font-semibold tracking-tight tabular-nums ${tile.accent}`}>
            {tile.value}
          </div>
          <div className="mt-1 truncate text-[11px] text-white/55">{tile.sub}</div>
        </div>
      ))}
    </div>
  );
}
