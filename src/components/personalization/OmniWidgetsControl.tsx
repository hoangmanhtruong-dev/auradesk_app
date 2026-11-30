import { useEffect, useState } from 'react';
import { Switch } from '@/components/settings/SettingsSections';
import { t } from '@/i18n';
import { isTauri } from '@/lib/env';
import { invoke } from '@/lib/invoke';
import { toast } from '@/stores/toastStore';
import { listen } from '@tauri-apps/api/event';

export const omniWidgetOptions = [
  { id: 'clock', label: t('Đồng hồ OmniWidget') },
  { id: 'standbyclockxl', label: t('Đồng hồ StandBy XL') },
  { id: 'standbycalendar', label: t('Lịch tháng StandBy') },
  { id: 'worldclocktrio', label: t('Đồng hồ thế giới Trio') },
  { id: 'systemmonitor', label: t('Giám sát hệ thống StandBy') },
  { id: 'notes', label: t('Ghi chú OmniWidget') },
];

interface WidgetStatus {
  available: boolean;
  active: string[];
}

export function OmniWidgetsControl() {
  const [status, setStatus] = useState<WidgetStatus>();
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!isTauri) return;
    let active = true;
    const refresh = () => {
      void invoke<WidgetStatus>('omni_widgets_status')
        .then((value) => { if (active) setStatus(value); })
        .catch((error) => { if (active) toast.error(String(error)); });
    };
    refresh();
    let unlisten: (() => void) | undefined;
    void listen<WidgetStatus>('auradesk://omni-widgets-updated', (event) => {
      if (active) setStatus(event.payload);
    }).then((stop) => {
      if (active) unlisten = stop;
      else stop();
    }).catch((error) => { if (active) toast.error(String(error)); });
    window.addEventListener('focus', refresh);
    return () => {
      active = false;
      unlisten?.();
      window.removeEventListener('focus', refresh);
    };
  }, []);

  if (!status?.available) {
    return <section className="aura-widget-panel"><h2>OmniWidget</h2><p>{t('OmniWidget có trong bản cài AuraDesk cho Windows.')}</p></section>;
  }

  async function toggle(widget: string, enabled: boolean) {
    setBusy(true);
    try {
      setStatus(await invoke<WidgetStatus>('omni_widgets_set', { widget, enabled }));
    } catch (error) {
      toast.error(String(error));
      const current = await invoke<WidgetStatus>('omni_widgets_status').catch(() => undefined);
      if (current) setStatus(current);
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="aura-widget-panel aura-glass-mac rounded-3xl p-5">
      <h2 className="text-base font-semibold text-white">OmniWidget</h2>
      <p className="mt-0.5 mb-3 text-xs text-white/55">{t('Kéo widget trên desktop để đổi vị trí.')}</p>
      <div className="aura-widget-grid">
        {omniWidgetOptions.map(({ id, label }) => (
          <div key={id} className="aura-widget-option aura-glass-subcard rounded-xl">
            <span>{label}</span>
            <Switch checked={status.active.includes(id)} disabled={busy} label={label}
              onChange={(enabled) => void toggle(id, enabled)} />
          </div>
        ))}
      </div>
    </section>
  );
}
