import { useEffect } from 'react';
import { listen } from '@tauri-apps/api/event';
import { OmniWidgetsControl } from './OmniWidgetsControl';
import { useWidgetsStore, type BentoWidgetsConfig } from '@/stores/widgetsStore';
import { isTauri } from '@/lib/env';
import { Switch } from '@/components/settings/SettingsSections';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { t } from '@/i18n';

const bentoOptions = [
  ['flipclock_enabled', t('⏱️ Đồng hồ FlipClock Digital')],
  ['weather_enabled', t('🌦️ Thời tiết thời gian thực')],
  ['quick_note_enabled', t('📝 Quick Sticky Note (Ghi chú)')],
  ['pomodoro_enabled', t('🍅 Đếm ngược Pomodoro Mini')],
] as const;

export function DesktopWidgetsSection() {
  const {
    config: widgetsConfig,
    isActive: isWidgetsActive,
    fetchConfig: fetchWidgetsConfig,
    checkIsActive: checkWidgetsActive,
    applyConfig: applyWidgetsConfig,
    setIsActive: setWidgetsActive,
    toggleDesktopLayer,
    pinToBottom,
    updateConfig: updateWidgetsConfig,
  } = useWidgetsStore();

  useEffect(() => {
    void fetchWidgetsConfig();
    void checkWidgetsActive();

    if (!isTauri) return;
    let cancelled = false;
    const unlisteners: Array<() => void> = [];

    void listen<BentoWidgetsConfig>('auradesk://widgets-config-updated', (event) => {
      applyWidgetsConfig(event.payload);
    }).then((fn) => {
      if (cancelled) fn();
      else unlisteners.push(fn);
    });

    void listen<{ active: boolean }>('auradesk://widgets-active-changed', (event) => {
      setWidgetsActive(Boolean(event.payload?.active));
    }).then((fn) => {
      if (cancelled) fn();
      else unlisteners.push(fn);
    });

    return () => {
      cancelled = true;
      while (unlisteners.length > 0) {
        unlisteners.pop()?.();
      }
    };
  }, [fetchWidgetsConfig, checkWidgetsActive, applyWidgetsConfig, setWidgetsActive]);

  return (
    <div className="aura-widget-layout">
      <OmniWidgetsControl />
      <section className="aura-widget-panel aura-glass-mac rounded-3xl p-5">
        <div className="aura-preview-heading">
          <div>
            <h2 className="text-base font-semibold text-white">Bento Desktop Widgets</h2>
            <p className="mt-0.5 text-xs text-white/55">
              {isWidgetsActive ? t('Đang hiển thị trên mặt bàn Desktop') : t('Chưa bật tiện ích mặt bàn')}
            </p>
          </div>
          <Switch checked={isWidgetsActive} label="Bento Desktop Widgets" onChange={(enabled) => {
            playClickSound();
            void toggleDesktopLayer(enabled);
          }} />
        </div>

        {/* Live macOS Frosted Glass Mini Preview */}
        <div className="aura-glass-subcard my-4 rounded-2xl p-3.5">
          <div className="mb-2 flex items-center justify-between text-[10px] font-semibold uppercase tracking-wider text-white/45">
            <span>{t('Xem trước phong cách Kính mờ macOS')}</span>
            <span className="rounded-full bg-white/10 px-2 py-0.5 text-[9px] text-white/75">Sonoma Glass</span>
          </div>
          <div className="grid grid-cols-3 gap-2">
            <div className="col-span-2 rounded-2xl border border-white/15 bg-white/[0.08] p-2.5 text-center">
              <div className="text-lg font-light tabular-nums text-white">09:41</div>
              <div className="text-[9px] text-white/55">{t('Đồng hồ & Lịch')}</div>
            </div>
            <div className="rounded-2xl border border-white/15 bg-sky-400/15 p-2.5 text-center">
              <div className="text-base font-light text-white">24°</div>
              <div className="text-[9px] text-white/60">{t('Thời tiết')}</div>
            </div>
          </div>
        </div>

        <div className="aura-widget-grid">
          {bentoOptions.map(([key, label]) => (
            <div className="aura-widget-option aura-glass-subcard rounded-xl" key={key}>
              <span>{label}</span>
              <Switch checked={widgetsConfig[key]} label={label}
                onChange={(enabled) => void updateWidgetsConfig({ [key]: enabled })} />
            </div>
          ))}
        </div>
        {isWidgetsActive && (
          <div className="aura-preview-actions mt-3">
            <button type="button" onClick={() => {
              playClickSound();
              void pinToBottom();
              playSuccessSound();
            }}>{t('Ghim lại đáy')}</button>
          </div>
        )}
      </section>
    </div>
  );
}
