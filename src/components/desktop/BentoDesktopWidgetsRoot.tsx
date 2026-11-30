import { useState, useEffect, useRef } from 'react';
import { listen } from '@tauri-apps/api/event';
import { useWidgetsStore, type BentoWidgetsConfig } from '@/stores/widgetsStore';
import { useWeatherStore } from '@/stores/weatherStore';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import type { WeatherResponse } from '@/lib/api';
import { isTauri } from '@/lib/env';
import { playClickSound } from '@/lib/sound';
import { localeTag, t } from '@/i18n';

export function BentoDesktopWidgetsRoot() {
  const { config, fetchConfig, applyConfig, setQuickNoteText, pinToBottom, toggleDesktopLayer } =
    useWidgetsStore();
  const { temperatureC, state: weatherState, lastUpdated, refreshWeather } = useWeatherStore();
  const weatherCityName = useWeatherThemeStore((s) => s.config?.city_name);
  const fetchWeatherConfig = useWeatherThemeStore((s) => s.fetchConfig);

  const [time, setTime] = useState(new Date());
  const [note, setNote] = useState(config.quick_note_text);
  const [pomoSeconds, setPomoSeconds] = useState(25 * 60);
  const [isPomoRunning, setIsPomoRunning] = useState(false);
  const noteDebounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(() => {
    // Nền trong suốt tuyệt đối cho cửa sổ Desktop Widgets
    document.documentElement.style.background = 'transparent';
    document.body.style.background = 'transparent';
    document.body.style.overflow = 'hidden';

    void fetchConfig();
    void fetchWeatherConfig();
    void refreshWeather();
    void pinToBottom();

    const clockTimer = setInterval(() => setTime(new Date()), 1000);
    let cancelled = false;
    const unlisteners: Array<() => void> = [];

    if (isTauri) {
      // Đồng bộ thời gian thực cấu hình widget khi người dùng bật/tắt thẻ từ cửa sổ chính
      void listen<BentoWidgetsConfig>('auradesk://widgets-config-updated', (event) => {
        applyConfig(event.payload);
      }).then((fn) => {
        if (cancelled) fn();
        else unlisteners.push(fn);
      });

      // Đồng bộ thời tiết từ scheduler nền và khi đổi thành phố
      void listen<WeatherResponse>('weather-updated', (event) => {
        useWeatherStore.getState().applyWeatherPayload(event.payload);
      }).then((fn) => {
        if (cancelled) fn();
        else unlisteners.push(fn);
      });

      void listen('weather-theme-applied', () => {
        void fetchWeatherConfig();
      }).then((fn) => {
        if (cancelled) fn();
        else unlisteners.push(fn);
      });
    }

    return () => {
      cancelled = true;
      clearInterval(clockTimer);
      if (noteDebounceRef.current) clearTimeout(noteDebounceRef.current);
      while (unlisteners.length > 0) {
        unlisteners.pop()?.();
      }
    };
  }, [fetchConfig, applyConfig, fetchWeatherConfig, refreshWeather, pinToBottom]);

  useEffect(() => {
    if (!noteDebounceRef.current) {
      setNote(config.quick_note_text);
    }
  }, [config.quick_note_text]);

  // Pomodoro timer: chỉ phụ thuộc [isPomoRunning], không tạo lại setInterval mỗi giây
  useEffect(() => {
    if (!isPomoRunning) return;
    const timer = setInterval(() => {
      setPomoSeconds((prev) => {
        if (prev <= 1) {
          setIsPomoRunning(false);
          return 0;
        }
        return prev - 1;
      });
    }, 1000);
    return () => clearInterval(timer);
  }, [isPomoRunning]);

  // Debounce ghi đĩa 400ms tránh spam ghi widgets_config.json sau từng phím gõ
  const handleNoteChange = (e: React.ChangeEvent<HTMLTextAreaElement>) => {
    const text = e.target.value;
    setNote(text);
    if (noteDebounceRef.current) clearTimeout(noteDebounceRef.current);
    noteDebounceRef.current = setTimeout(() => {
      noteDebounceRef.current = null;
      void setQuickNoteText(text);
    }, 400);
  };

  const pad = (n: number) => n.toString().padStart(2, '0');
  const hours = pad(time.getHours());
  const minutes = pad(time.getMinutes());
  const seconds = pad(time.getSeconds());

  const dateStr = time.toLocaleDateString(localeTag, {
    weekday: 'long',
    day: 'numeric',
    month: 'numeric',
    year: 'numeric',
  });

  const pomoMin = pad(Math.floor(pomoSeconds / 60));
  const pomoSec = pad(pomoSeconds % 60);

  return (
    <div
      data-tauri-drag-region
      className="relative flex h-screen w-screen select-none flex-col gap-2.5 overflow-hidden p-3 font-sans antialiased"
      style={{ opacity: config.opacity }}
    >
      {/* Top Drag Header (macOS Frosted Pill) */}
      <div
        data-tauri-drag-region
        className="flex items-center justify-between rounded-full border border-white/20 bg-white/[0.10] px-3.5 py-1.5 backdrop-blur-2xl shadow-[0_10px_28px_rgba(0,0,0,0.35),inset_0_1px_0_rgba(255,255,255,0.2)] cursor-grab active:cursor-grabbing"
      >
        <div data-tauri-drag-region className="flex items-center gap-2">
          <span className="flex h-2 w-2 rounded-full bg-emerald-400 animate-pulse" />
          <span className="text-[10px] font-semibold tracking-wider text-white/80 uppercase">
            AuraDesk Widgets
          </span>
        </div>
        <div className="flex items-center gap-1.5">
          <button
            type="button"
            title={t('Ghim sâu xuống mặt bàn Desktop (HWND_BOTTOM)')}
            onClick={() => {
              playClickSound();
              void pinToBottom();
            }}
            className="flex h-5 items-center gap-1 rounded-full bg-white/15 px-2 text-[9px] font-semibold text-white/90 hover:bg-white/25"
          >
            <span>📌</span>
            <span>{t('Ghim')}</span>
          </button>
          <button
            type="button"
            title={t('Đóng tiện ích Desktop')}
            onClick={() => {
              playClickSound();
              void toggleDesktopLayer(false);
            }}
            className="flex h-5 w-5 items-center justify-center rounded-full bg-white/15 text-[10px] text-white/75 hover:bg-rose-500/80 hover:text-white"
          >
            ✕
          </button>
        </div>
      </div>

      {/* Widget 1: macOS Sonoma Frosted Clock + Calendar Mini */}
      {config.flipclock_enabled && (
        <div className="grid grid-cols-3 gap-2">
          <div className="col-span-2 flex flex-col items-center justify-center rounded-[22px] border border-white/20 bg-gradient-to-br from-white/[0.14] to-black/40 p-3.5 shadow-[0_18px_40px_rgba(0,0,0,0.4),inset_0_1px_0_rgba(255,255,255,0.22)] backdrop-blur-2xl">
            <div className="flex items-baseline gap-1 font-sans text-3xl font-light tracking-tight tabular-nums text-white">
              <span>{hours}</span>
              <span className="text-white/45">:</span>
              <span>{minutes}</span>
              <span className="ml-1 text-sm font-medium text-emerald-300/90">{seconds}</span>
            </div>
            <div className="mt-1 truncate text-[10px] font-medium text-white/65 capitalize">{dateStr}</div>
          </div>

          <div className="flex flex-col items-center justify-center rounded-[22px] border border-white/20 bg-gradient-to-br from-white/[0.14] to-black/40 p-2.5 shadow-[0_18px_40px_rgba(0,0,0,0.4),inset_0_1px_0_rgba(255,255,255,0.22)] backdrop-blur-2xl">
            <span className="text-[9px] font-bold uppercase tracking-widest text-rose-400">
              {time.toLocaleDateString(localeTag, { weekday: 'short' })}
            </span>
            <span className="mt-0.5 text-2xl font-semibold tabular-nums leading-none text-white">
              {time.getDate()}
            </span>
            <span className="mt-0.5 text-[9px] text-white/50">
              {time.toLocaleDateString(localeTag, { month: 'short' })}
            </span>
          </div>
        </div>
      )}

      {/* Widget 2: macOS Frosted Weather Widget */}
      {config.weather_enabled && (
        <div className="flex items-center justify-between rounded-[22px] border border-white/20 bg-gradient-to-br from-sky-400/[0.16] via-white/[0.08] to-black/40 px-4 py-3 shadow-[0_18px_40px_rgba(0,0,0,0.4),inset_0_1px_0_rgba(255,255,255,0.22)] backdrop-blur-2xl">
          <div className="flex items-center gap-3">
            <span className="text-2xl">
              {weatherState === 'rain'
                ? '🌧️'
                : weatherState === 'day'
                ? '☀️'
                : weatherState === 'morning'
                ? '🌅'
                : weatherState === 'evening'
                ? '🌇'
                : '🌙'}
            </span>
            <div>
              <div className="text-xs font-semibold text-white capitalize">
                {weatherState === 'rain'
                  ? t('Mưa rào nhẹ')
                  : weatherState === 'day'
                  ? t('Trời nắng dịu')
                  : weatherState === 'morning'
                  ? t('Bình minh sáng')
                  : weatherState === 'evening'
                  ? t('Hoàng hôn êm')
                  : t('Đêm tĩnh lặng')}
              </div>
              <div className="text-[10px] text-white/60">{weatherCityName || t('Hà Nội')}</div>
            </div>
          </div>
          <div className="font-sans text-2xl font-light tabular-nums text-white">
            {lastUpdated ? `${Math.round(temperatureC)}°` : '--°'}
          </div>
        </div>
      )}

      {/* Widget 3: macOS Frosted Quick Sticky Note */}
      {config.quick_note_enabled && (
        <div className="flex flex-1 flex-col rounded-[22px] border border-white/20 bg-gradient-to-br from-amber-300/[0.12] via-white/[0.08] to-black/40 p-3.5 shadow-[0_18px_40px_rgba(0,0,0,0.4),inset_0_1px_0_rgba(255,255,255,0.22)] backdrop-blur-2xl min-h-[104px]">
          <div className="mb-1.5 flex items-center justify-between text-[10px] font-semibold text-amber-200">
            <span>{t('📝 Ghi chú nhanh')}</span>
            <span className="text-[9px] font-normal text-white/45">{t('Tự động lưu')}</span>
          </div>
          <textarea
            value={note}
            onChange={handleNoteChange}
            placeholder={t('Ghi nhanh việc cần làm hôm nay...')}
            className="h-full w-full resize-none border-none bg-transparent p-0 text-xs text-white/90 placeholder-white/40 focus:outline-none focus:ring-0 leading-relaxed font-sans"
          />
        </div>
      )}

      {/* Widget 4: macOS Frosted Pomodoro Focus */}
      {config.pomodoro_enabled && (
        <div className="flex items-center justify-between rounded-[22px] border border-white/20 bg-gradient-to-br from-white/[0.12] to-black/40 px-4 py-3 shadow-[0_18px_40px_rgba(0,0,0,0.4),inset_0_1px_0_rgba(255,255,255,0.22)] backdrop-blur-2xl">
          <div className="flex items-center gap-2.5">
            <span className="text-base">🍅</span>
            <div>
              <div className="font-sans text-sm font-semibold tabular-nums text-white">
                {pomoMin}:{pomoSec}
              </div>
              <div className="text-[9px] text-white/55">
                {isPomoRunning ? t('Đang tập trung') : t('Sẵn sàng')}
              </div>
            </div>
          </div>
          <div className="flex items-center gap-1.5">
            <button
              type="button"
              onClick={() => {
                playClickSound();
                setIsPomoRunning(!isPomoRunning);
              }}
              className={`rounded-full px-3 py-1 text-[10px] font-semibold transition-all ${
                isPomoRunning
                  ? 'bg-rose-500/25 text-rose-200 border border-rose-400/35'
                  : 'bg-emerald-500/25 text-emerald-200 border border-emerald-400/35 hover:bg-emerald-500/35'
              }`}
            >
              {isPomoRunning ? t('Tạm dừng') : t('Bắt đầu')}
            </button>
            <button
              type="button"
              onClick={() => {
                playClickSound();
                setIsPomoRunning(false);
                setPomoSeconds(25 * 60);
              }}
              className="rounded-full bg-white/10 px-2.5 py-1 text-[10px] text-white/70 hover:bg-white/20 hover:text-white"
            >
              ↺
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
