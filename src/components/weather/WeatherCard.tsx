import { useEffect, useState } from 'react';
import {
  IconCloud,
  IconCloudSun,
  IconMoon,
  IconRefresh,
  IconSun,
} from '@/components/common/Icons';
import { useWeather } from '@/hooks/useWeather';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import { useWeatherStore } from '@/stores/weatherStore';
import { weatherGetForecast, type WeatherForecast } from '@/lib/api';
import { isTauri } from '@/lib/env';
import { ForecastStrip } from '@/components/weather/ForecastStrip';
import { WeatherMetricsGrid } from '@/components/weather/WeatherMetricsGrid';
import { DailyForecastCard } from '@/components/weather/DailyForecastCard';
import { localeTag, t } from '@/i18n';

const STATE_META = {
  morning: {
    label: t('Buổi sáng'),
    icon: IconCloudSun,
    gradient: 'from-amber-400/20 via-orange-300/10 to-transparent',
  },
  day: {
    label: t('Ban ngày'),
    icon: IconSun,
    gradient: 'from-sky-400/25 via-cyan-300/10 to-transparent',
  },
  evening: {
    label: t('Hoàng hôn'),
    icon: IconCloudSun,
    gradient: 'from-rose-400/25 via-amber-400/10 to-transparent',
  },
  night: {
    label: t('Ban đêm'),
    icon: IconMoon,
    gradient: 'from-indigo-500/25 via-slate-600/15 to-transparent',
  },
  rain: {
    label: t('Mưa'),
    icon: IconCloud,
    gradient: 'from-teal-500/25 via-slate-500/15 to-transparent',
  },
} as const;

function formatUpdated(value: string) {
  if (!value) return t('Chưa cập nhật');
  const seconds = Number(value);
  const date =
    Number.isFinite(seconds) && seconds > 0 ? new Date(seconds * 1000) : new Date(value);
  if (Number.isNaN(date.getTime())) return t('Chưa cập nhật');
  return date.toLocaleTimeString(localeTag, { hour: '2-digit', minute: '2-digit' });
}

export function WeatherCard() {
  const { temperatureC, state, isDay, lastUpdated, isLoading, error, refreshWeather } =
    useWeather();
  const attribution = useWeatherStore((s) => s.attribution);
  const cityName = useWeatherThemeStore((s) => s.config?.city_name || t('Hà Nội'));
  const localityName = useWeatherThemeStore((s) => s.config?.locality_name);
  const checkIntervalMins = useWeatherThemeStore((s) => s.config?.check_interval_mins || 15);
  const [forecast, setForecast] = useState<WeatherForecast | null>(null);

  useEffect(() => {
    if (!isTauri) return;
    void weatherGetForecast().then(setForecast).catch(() => setForecast(null));
  }, [lastUpdated, cityName]);

  const meta = STATE_META[state] ?? STATE_META.day;
  const WeatherIcon = meta.icon;
  const todayRange = forecast?.daily?.[0];
  const feelsLike = forecast?.details?.feels_like_c;

  return (
    <div className="space-y-4">
      {/* Hero Frosted Glass Card theo phong cách macOS/Apple Weather */}
      <section className="aura-glass-mac relative overflow-hidden rounded-3xl p-6">
        <div
          className={`pointer-events-none absolute inset-0 bg-gradient-to-br ${meta.gradient}`}
          aria-hidden="true"
        />
        <div
          className="pointer-events-none absolute -right-16 -top-16 h-64 w-64 rounded-full opacity-25 blur-3xl"
          style={{
            background: 'radial-gradient(circle, var(--accent) 0%, transparent 70%)',
          }}
          aria-hidden="true"
        />

        <div className="relative flex flex-col gap-6 md:flex-row md:items-center md:justify-between">
          <div className="flex items-center gap-5">
            <div
              className="relative flex h-20 w-20 shrink-0 items-center justify-center overflow-hidden rounded-3xl border border-white/20 text-[var(--accent)] shadow-lg"
              style={{ backgroundColor: 'rgb(var(--accent-rgb) / 0.14)' }}
            >
              <WeatherIcon width={36} height={36} className="relative" />
            </div>

            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="truncate text-lg font-semibold tracking-tight text-white">
                  {localityName || cityName}
                </h2>
                <span className="aura-pill-mac rounded-full px-2.5 py-0.5 text-[10px] font-medium text-white/75">
                  {meta.label}
                </span>
              </div>
              {localityName && localityName !== cityName && (
                <p className="mt-0.5 truncate text-xs text-white/55">{cityName}</p>
              )}

              <div className="mt-2 flex items-baseline gap-3">
                <div className="flex items-baseline gap-1">
                  <span className="text-5xl font-extralight tracking-tight tabular-nums text-white">
                    {lastUpdated ? Math.round(temperatureC) : '—'}
                  </span>
                  <span className="text-xl text-white/45">°C</span>
                </div>

                <div className="flex flex-col text-[11px] text-white/60">
                  {feelsLike != null && (
                    <span>
                      {t('Cảm giác như')} {Math.round(feelsLike)}°
                    </span>
                  )}
                  {todayRange && (
                    <span className="tabular-nums">
                      C:{Math.round(todayRange.temp_max)}° · T:{Math.round(todayRange.temp_min)}°
                    </span>
                  )}
                </div>
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <div className="aura-glass-subcard rounded-xl px-3.5 py-2 text-right">
              <div className="text-[9px] uppercase tracking-[0.12em] text-white/45">
                {t('Cập nhật')} · {checkIntervalMins}m
              </div>
              <div className="mt-0.5 text-xs font-medium tabular-nums text-white/85">
                {formatUpdated(lastUpdated)} · {isDay ? t('Ngày') : t('Đêm')}
              </div>
            </div>

            <button
              type="button"
              onClick={() => void refreshWeather(true)}
              disabled={isLoading}
              title={t('Làm mới thời tiết')}
              className="aura-pill-mac flex h-10 w-10 items-center justify-center rounded-xl text-white/75 transition hover:bg-white/15 hover:text-white disabled:opacity-40"
            >
              <IconRefresh width={16} height={16} className={isLoading ? 'animate-spin' : ''} />
            </button>
          </div>
        </div>

        {error && (
          <div className="relative mt-4 rounded-xl border border-rose-400/25 bg-rose-400/10 px-3.5 py-2 text-[11px] text-rose-200">
            {t('Không tải được thời tiết:')} {error}
          </div>
        )}
      </section>

      {/* Dự báo 24h (đường cong SVG) */}
      <ForecastStrip forecast={forecast} />

      {/* 7-Day Forecast & Bento 6 chỉ số khí quyển */}
      <div className="grid gap-4 lg:grid-cols-12">
        <div className="lg:col-span-5">
          <DailyForecastCard daily={forecast?.daily ?? []} />
        </div>
        <div className="lg:col-span-7">
          <WeatherMetricsGrid details={forecast?.details} aqi={forecast?.aqi} />
        </div>
      </div>

      <p className="text-[10px] text-white/40">
        {t('Dữ liệu thời tiết:')} {attribution || 'MET Norway (met.no) · CC BY 4.0'} · AQI: Open-Meteo
      </p>
    </div>
  );
}
