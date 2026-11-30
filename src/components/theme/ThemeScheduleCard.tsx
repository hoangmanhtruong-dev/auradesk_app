import { useCallback, useEffect, useState } from 'react';
import { listen } from '@tauri-apps/api/event';
import { Card } from '@/components/common/Card';
import { IconClock } from '@/components/common/Icons';
import { themeScheduleStatus, type ScheduleMode, type ScheduleStatus, type ThemeSchedule } from '@/lib/api';
import { isTauri } from '@/lib/env';
import { useAppSettingsStore } from '@/stores/appSettingsStore';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { usePresetStore } from '@/stores/presetStore';
import { toast } from '@/stores/toastStore';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import { collectionRequiresPro } from '@/types/catalog';
import { localeTag, t } from '@/i18n';

const MODES: Array<{ id: ScheduleMode; label: string }> = [
  { id: 'off', label: t('Tắt') },
  { id: 'sun', label: t('Theo mặt trời') },
  { id: 'custom', label: t('Giờ cố định') },
];

export const SCHEDULE_EVENT = 'auradesk://theme-schedule';

function formatClock(unix: number | null) {
  if (!unix) return '—';
  return new Date(unix * 1000).toLocaleTimeString(localeTag, { hour: '2-digit', minute: '2-digit' });
}

function formatNext(status: ScheduleStatus | null) {
  if (!status?.next_change_at || !status.next_mode) return null;
  const when = new Date(status.next_change_at * 1000);
  const sameDay = when.toDateString() === new Date().toDateString();
  const label = status.next_mode === 'Light' ? t('Sáng') : t('Tối');
  return t('Chuyển sang {0} lúc {1}{2}', label, formatClock(status.next_change_at), sameDay ? '' : t(' ngày mai'));
}

export function ThemeScheduleCard() {
  const settings = useAppSettingsStore((s) => s.settings);
  const loadSettings = useAppSettingsStore((s) => s.load);
  const updateSettings = useAppSettingsStore((s) => s.update);
  const manifest = useCatalogStore((s) => s.manifest);
  const loadCatalog = useCatalogStore((s) => s.loadCatalog);
  const hasPro = useLicenseStore((s) => s.tier !== 'Free');
  const presets = usePresetStore((s) => s.presets);
  const fetchPresets = usePresetStore((s) => s.fetchPresets);
  const profiles = presets.filter((preset) => preset.desktop);
  const cityName = useWeatherThemeStore((s) => s.config?.city_name);
  const [status, setStatus] = useState<ScheduleStatus | null>(null);

  const schedule = settings?.theme_schedule;

  const refreshStatus = useCallback(() => {
    if (!isTauri) return;
    void themeScheduleStatus().then(setStatus).catch(() => setStatus(null));
  }, []);

  useEffect(() => {
    void loadSettings().catch(() => undefined);
    if (!manifest) void loadCatalog();
  }, [loadSettings, manifest, loadCatalog]);

  useEffect(() => { void fetchPresets(); }, [fetchPresets]);

  useEffect(() => {
    refreshStatus();
    const timer = window.setInterval(refreshStatus, 60_000);
    if (!isTauri) return () => window.clearInterval(timer);
    const unlisten = listen(SCHEDULE_EVENT, refreshStatus);
    return () => {
      window.clearInterval(timer);
      void unlisten.then((fn) => fn());
    };
  }, [refreshStatus, schedule]);

  const save = async (patch: Partial<ThemeSchedule>) => {
    if (!schedule) return;
    try {
      await updateSettings({ theme_schedule: { ...schedule, ...patch } });
      refreshStatus();
    } catch (err) {
      toast.error(err instanceof Error ? err.message : String(err));
    }
  };

  const collections = manifest?.collections ?? [];
  const byMode = (mode: string) => collections.filter((c) => c.mode.toLowerCase() === mode);
  const nextText = formatNext(status);

  const pairSelect = (which: 'light' | 'dark') => {
    const key = which === 'light' ? 'light_collection' : 'dark_collection';
    const profileKey = which === 'light' ? 'light_profile' : 'dark_profile';
    const profileId = schedule?.[profileKey];
    const value = profileId ? `profile:${profileId}` : schedule?.[key] ?? '';
    return (
      <label className="block min-w-0">
        <span className="text-[11px] text-white/50">{which === 'light' ? t('Khi Sáng') : t('Khi Tối')}</span>
        <select
          value={value}
          disabled={!schedule || schedule.mode === 'off'}
          onChange={(e) => {
            const next = e.target.value;
            void save(next.startsWith('profile:')
              ? { [profileKey]: next.slice(8), [key]: null }
              : { [profileKey]: null, [key]: next || null });
          }}
          className="mt-1 w-full rounded-lg border border-white/10 bg-black/40 px-2 py-1.5 text-[12px] text-white/85 focus:border-[var(--accent)] focus:outline-none disabled:opacity-45"
        >
          <option value="" className="bg-zinc-900">{t('Chỉ đổi chế độ')}</option>
          {profileId && !profiles.some((profile) => profile.id === profileId) && (
            <option value={value}>{t('Hồ sơ không còn khả dụng')}</option>
          )}
          {profiles.filter((profile) => profile.theme_mode.toLowerCase() === which || profile.id === profileId)
            .map((profile) => (
              <option key={profile.id} value={`profile:${profile.id}`} disabled={!hasPro} className="bg-zinc-900">
                {profile.name} · Pro
              </option>
            ))}
          {byMode(which).map((c) => {
            const locked = collectionRequiresPro(c) && !hasPro;
            return (
              <option key={c.id} value={c.id} disabled={locked && c.id !== value} className="bg-zinc-900">
                {c.name}
                {collectionRequiresPro(c) ? ' · Pro' : ''}
              </option>
            );
          })}
        </select>
      </label>
    );
  };

  return (
    <Card
      title={t('Lịch Sáng/Tối')}
      subtitle={t('Tự đổi chế độ Windows theo giờ mặt trời hoặc giờ bạn chọn')}
      icon={<IconClock width={16} height={16} />}
    >
      {!isTauri && <p className="text-[12px] text-white/45">{t('Cần chạy bản desktop để dùng lịch.')}</p>}

      <div className="flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5" role="radiogroup" aria-label={t('Chế độ lịch')}>
        {MODES.map((m) => (
          <button
            key={m.id}
            type="button"
            role="radio"
            aria-checked={schedule?.mode === m.id}
            disabled={!schedule}
            onClick={() => schedule?.mode !== m.id && void save({ mode: m.id })}
            className={`flex-1 rounded-md px-3 py-1.5 text-[12px] font-medium transition disabled:opacity-45 ${
              schedule?.mode === m.id ? 'bg-white/10 text-white' : 'text-white/50 hover:text-white/80'
            }`}
          >
            {m.label}
          </button>
        ))}
      </div>

      {schedule?.mode === 'sun' && (
        <p className="mt-3 text-[12px] leading-[18px] text-white/55">
          {t('Mặt trời mọc')} <strong className="text-white/85">{formatClock(status?.sunrise ?? null)}</strong> {t('· lặn')}{' '}
          <strong className="text-white/85">{formatClock(status?.sunset ?? null)}</strong>
          {cityName ? t(' tại {0}', cityName) : ''}{t('. Đổi thành phố trong mục Thời tiết.')}
        </p>
      )}

      {schedule?.mode === 'custom' && (
        <div className="mt-3 grid grid-cols-2 gap-3">
          {(
            [
              { key: 'light_at', label: t('Chuyển sang Sáng') },
              { key: 'dark_at', label: t('Chuyển sang Tối') },
            ] as const
          ).map((f) => (
            <label key={f.key} className="block">
              <span className="text-[11px] text-white/50">{f.label}</span>
              <input
                type="time"
                defaultValue={schedule[f.key]}
                key={schedule[f.key]}
                onBlur={(e) => e.target.value && e.target.value !== schedule[f.key] && void save({ [f.key]: e.target.value })}
                className="mt-1 w-full rounded-lg border border-white/10 bg-black/40 px-2 py-1.5 text-[12px] text-white [color-scheme:dark] focus:border-[var(--accent)] focus:outline-none"
              />
            </label>
          ))}
        </div>
      )}

      <div className="mt-4 border-t border-white/[0.06] pt-3">
        <div className="text-[12px] font-medium text-white/75">{t('Bộ phối hoặc hồ sơ theo lịch')}</div>
        <p className="mt-0.5 text-[11px] text-white/45">{t('Hồ sơ Pro áp dụng cả giao diện lẫn bố cục widget.')}</p>
        <div className="mt-2 grid grid-cols-2 gap-3">
          {pairSelect('light')}
          {pairSelect('dark')}
        </div>
      </div>

      {schedule && schedule.mode !== 'off' && (
        <div className="mt-4 flex flex-wrap items-center justify-between gap-2 rounded-lg border border-white/[0.06] bg-white/[0.02] px-3 py-2">
          <span className="text-[12px] text-white/65">
            {schedule.pause_until_next ? t('Đang tạm dừng — bỏ qua lần chuyển kế tiếp') : nextText ?? t('Chưa xác định lần chuyển kế tiếp')}
          </span>
          <button
            type="button"
            onClick={() => void save({ pause_until_next: !schedule.pause_until_next })}
            className="rounded-md px-2 py-1 text-[11px] font-semibold text-[var(--accent)] transition hover:bg-white/10"
          >
            {schedule.pause_until_next ? t('Tiếp tục') : t('Tạm dừng đến lần đổi kế')}
          </button>
        </div>
      )}
    </Card>
  );
}
