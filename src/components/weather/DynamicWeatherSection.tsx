import { useEffect, useState } from 'react';
import {
  IconCloud,
  IconCloudSun,
  IconMoon,
  IconRefresh,
  IconSun,
  IconSparkles,
} from '@/components/common/Icons';
import { useStatusToasts } from '@/hooks/useStatusToasts';
import { useWeatherThemeStore, type CityPreset } from '@/stores/weatherThemeStore';
import { CitySearch } from '@/components/weather/CitySearch';
import { useWeather } from '@/hooks/useWeather';
import { resolveLibraryAssetUrl, useLibraryBaseDir } from '@/lib/libraryUrl';
import { t, translateBackendMessage } from '@/i18n';

const STATE_ICONS: Record<string, typeof IconSun> = {
  morning: IconCloudSun,
  day: IconSun,
  evening: IconCloudSun,
  night: IconMoon,
  rain: IconCloud,
};

export function DynamicWeatherSection() {
  const {
    config,
    profiles,
    isApplying,
    statusMessage,
    fetchConfig,
    updateConfig,
    fetchProfiles,
    applyProfile,
    syncNow,
    selectCity,
  } = useWeatherThemeStore();

  const { temperatureC, state: currentWeatherState, refreshWeather } = useWeather();
  const [activeTab, setActiveTab] = useState<'grid' | 'settings'>('grid');
  const libraryBaseDir = useLibraryBaseDir();

  useEffect(() => {
    void fetchConfig();
    void fetchProfiles();
  }, [fetchConfig, fetchProfiles]);

  const handleCitySelect = async (city: CityPreset) => {
    await selectCity(city);
    // Tọa độ mới làm cache cũ mất hiệu lực → backend tự gọi lại API.
    await refreshWeather();
  };

  const currentProfile = profiles.find((p) => p.state === currentWeatherState);

  useStatusToasts(statusMessage, null, (m) => m.startsWith(t('Lỗi')) || m.includes(t('thất bại')));

  return (
    <div className="space-y-6">
      {/* Banner Điều khiển trung tâm */}
      <div className="aura-glass-mac relative overflow-hidden rounded-3xl p-6">
        <div
          className="pointer-events-none absolute -right-20 -top-20 h-72 w-72 rounded-full opacity-20 blur-3xl"
          style={{
            background: 'radial-gradient(circle, var(--accent) 0%, transparent 70%)',
          }}
        />

        <div className="flex flex-col gap-6 lg:flex-row lg:items-center lg:justify-between">
          {/* Trạng thái thực tế */}
          <div className="flex items-center gap-4">
            <div className="relative flex h-16 w-16 shrink-0 items-center justify-center rounded-2xl border border-white/[0.1] bg-white/[0.04] text-[var(--accent)] shadow-inner">
              <IconSparkles width={28} height={28} />
              <span className="absolute -bottom-1 -right-1 flex h-4 w-4 items-center justify-center rounded-full bg-emerald-400 text-[10px] text-black font-bold">
                ✓
              </span>
            </div>
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-lg font-semibold text-white">{t('Theme Động Theo Thời Tiết')}</h3>
                <span className="rounded-full border border-emerald-400/30 bg-emerald-400/10 px-2 py-0.5 text-[10px] font-medium text-emerald-300">
                  Realtime Engine
                </span>
              </div>
              <p className="mt-0.5 text-xs text-white/50">
                {t('Tự động biến đổi giao diện Windows theo 5 cung bậc thời gian và khí quyển thực tế.')}
              </p>
              <div className="mt-2 flex flex-wrap items-center gap-2 text-xs">
                <span className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.03] px-2.5 py-1 text-white/70">
                  <span className="font-semibold text-white">{config?.city_name || t('Hà Nội')}</span>
                  <span>·</span>
                  <span className="text-[var(--accent)] font-medium">
                    {Math.round(temperatureC)}°C
                  </span>
                  <span>·</span>
                  <span className="capitalize text-white/60">
                    {translateBackendMessage(currentProfile?.label || currentWeatherState)}
                  </span>
                </span>

                <span
                  className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-[11px] font-medium ${
                    config?.auto_apply
                      ? 'border-emerald-400/30 bg-emerald-400/10 text-emerald-300'
                      : 'border-white/[0.08] bg-white/[0.03] text-white/40'
                  }`}
                >
                  <span
                    className={`h-1.5 w-1.5 rounded-full ${
                      config?.auto_apply ? 'bg-emerald-400 animate-pulse' : 'bg-white/30'
                    }`}
                  />
                  {config?.auto_apply ? t('Tự động chạy ngầm') : t('Chế độ thủ công')}
                </span>
              </div>
            </div>
          </div>

          {/* Action buttons */}
          <div className="flex flex-wrap items-center gap-3">
            <button
              onClick={() => void syncNow()}
              disabled={isApplying}
              className="inline-flex items-center gap-2 rounded-xl bg-[var(--accent)] px-4 py-2.5 text-xs font-semibold text-white shadow-lg transition-all hover:brightness-110 active:scale-95 disabled:opacity-50"
            >
              <IconRefresh width={14} height={14} className={isApplying ? 'animate-spin' : ''} />
              {t('Đồng bộ theo thời tiết ngay')}
            </button>

            {/* Toggle Switch Tự động */}
            <div className="flex items-center gap-3 rounded-xl border border-white/[0.08] bg-white/[0.03] px-3.5 py-2">
              <span className="text-xs font-medium text-white/75">{t('Tự động áp dụng')}</span>
              <button
                type="button"
                role="switch"
                aria-checked={config?.auto_apply ?? false}
                onClick={() =>
                  void updateConfig({
                    auto_apply: !(config?.auto_apply ?? false),
                  })
                }
                className={`relative inline-flex h-6 w-11 shrink-0 cursor-pointer rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none ${
                  config?.auto_apply ? 'bg-[var(--accent)]' : 'bg-white/15'
                }`}
              >
                <span
                  className={`pointer-events-none inline-block h-5 w-5 transform rounded-full bg-white shadow ring-0 transition duration-200 ease-in-out ${
                    config?.auto_apply ? 'translate-x-5' : 'translate-x-0'
                  }`}
                />
              </button>
            </div>
          </div>
        </div>

        {/* Tìm nhanh Phường/Xã hoặc Định vị ngay trên trang Weather */}
        <div className="mt-5 border-t border-white/[0.08] pt-4">
          <CitySearch
            currentCity={config?.city_name || t('Hà Nội')}
            currentLocality={config?.locality_name}
            onSelect={handleCitySelect}
          />
        </div>
      </div>

      {/* Navigation tabs */}
      <div className="flex items-center justify-between border-b border-white/[0.06] pb-3">
        <div className="flex items-center gap-2">
          <button
            onClick={() => setActiveTab('grid')}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              activeTab === 'grid'
                ? 'bg-white/[0.08] text-white'
                : 'text-white/45 hover:text-white/80'
            }`}
          >
            {t('5 Trạng thái thời tiết')}
          </button>
          <button
            onClick={() => setActiveTab('settings')}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              activeTab === 'settings'
                ? 'bg-white/[0.08] text-white'
                : 'text-white/45 hover:text-white/80'
            }`}
          >
            {t('Cài đặt & Tùy biến thành phần')}
          </button>
        </div>

        <div className="text-[11px] text-white/35">
          {config?.last_applied_state ? (
            <span>
              {t('Đã áp dụng gần nhất:')}{' '}
              <strong className="text-white/70 capitalize">{config.last_applied_state}</strong>
            </span>
          ) : (
            t('Chưa áp dụng profile nào')
          )}
        </div>
      </div>

      {/* Tab 1: 5 Trạng thái thời tiết (Grid Cards) */}
      {activeTab === 'grid' && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-5">
          {profiles.map((profile) => {
            const IconComp = STATE_ICONS[profile.state] ?? IconSun;
            const isCurrentWeather = profile.state === currentWeatherState;
            const isCurrentlyApplied = config?.last_applied_state === profile.state;

            return (
              <div
                key={profile.state}
                className={`group relative flex flex-col justify-between overflow-hidden rounded-2xl border transition-all duration-200 ${
                  isCurrentlyApplied
                    ? 'border-[var(--accent)] bg-white/[0.05] shadow-[0_0_20px_rgba(var(--accent-rgb),0.15)] ring-1 ring-[var(--accent)]/50'
                    : isCurrentWeather
                    ? 'border-amber-400/40 bg-white/[0.03]'
                    : 'border-white/[0.07] bg-white/[0.02] hover:border-white/20 hover:bg-white/[0.04]'
                }`}
              >
                {/* Thumbnail Header */}
                <div className="relative aspect-[16/10] w-full overflow-hidden bg-black/40">
                  {(() => {
                    const previewSrc = resolveLibraryAssetUrl(profile.wallpaper_preview, libraryBaseDir);
                    return (
                      <img
                        key={previewSrc}
                        src={previewSrc}
                        alt={translateBackendMessage(profile.label)}
                        className="h-full w-full object-cover transition-transform duration-500 group-hover:scale-105"
                        onError={(e) => {
                          (e.currentTarget as HTMLImageElement).style.opacity = '0';
                        }}
                        onLoad={(e) => {
                          (e.currentTarget as HTMLImageElement).style.opacity = '1';
                        }}
                      />
                    );
                  })()}
                  <div className="absolute inset-0 bg-gradient-to-t from-[#0e0f14] via-transparent to-black/30" />

                  {/* Badges trên ảnh */}
                  <div className="absolute left-2.5 top-2.5 flex flex-wrap gap-1">
                    {isCurrentWeather && (
                      <span className="rounded-md bg-amber-500/90 px-1.5 py-0.5 text-[9px] font-bold uppercase tracking-wider text-black shadow">
                        {t('Thời tiết hiện tại')}
                      </span>
                    )}
                    {isCurrentlyApplied && (
                      <span className="rounded-md bg-[var(--accent)] px-1.5 py-0.5 text-[9px] font-bold uppercase tracking-wider text-white shadow">
                        {t('Đang áp dụng')}
                      </span>
                    )}
                  </div>

                  {/* Icon & Mode badge */}
                  <div className="absolute bottom-2.5 left-2.5 right-2.5 flex items-center justify-between">
                    <div className="flex items-center gap-1.5 rounded-lg bg-black/60 px-2 py-1 backdrop-blur-md">
                      <IconComp width={13} height={13} className="text-white/80" />
                      <span className="text-[10px] font-medium text-white/90">
                        {profile.time_range}
                      </span>
                    </div>

                    <span
                      className="h-3.5 w-3.5 rounded-full ring-2 ring-white/30"
                      style={{ backgroundColor: profile.accent }}
                      title={t('Màu nhấn: {0}', profile.accent)}
                    />
                  </div>
                </div>

                {/* Content */}
                <div className="flex flex-1 flex-col p-4">
                  <div>
                    <div className="flex items-center justify-between">
                      <h4 className="text-sm font-semibold text-white">{translateBackendMessage(profile.label)}</h4>
                      <span className="text-[10px] uppercase font-mono text-white/40">
                        {profile.mode === 'light' ? 'Light' : 'Dark'}
                      </span>
                    </div>
                    <p className="mt-1.5 text-[11px] leading-4 text-white/45">
                      {translateBackendMessage(profile.description)}
                    </p>
                  </div>

                  <div className="mt-3 flex items-center justify-between border-t border-white/[0.05] pt-2 text-[10px] text-white/40">
                    <span>{t('Con trỏ:')} <strong className="text-white/70 capitalize">{profile.cursor}</strong></span>
                    <span className="font-mono text-white/50">{profile.accent}</span>
                  </div>

                  {/* Button Action */}
                  <button
                    onClick={() => void applyProfile(profile.state)}
                    disabled={isApplying}
                    className={`mt-3.5 flex w-full items-center justify-center gap-1.5 rounded-xl py-2 text-xs font-semibold transition-all ${
                      isCurrentlyApplied
                        ? 'border border-[var(--accent)]/50 bg-[var(--accent)]/15 text-[var(--accent)] hover:bg-[var(--accent)]/25'
                        : 'border border-white/10 bg-white/[0.05] text-white hover:border-white/20 hover:bg-white/[0.1]'
                    } disabled:opacity-40`}
                  >
                    {isApplying ? (
                      <IconRefresh width={13} height={13} className="animate-spin" />
                    ) : (
                      <IconSparkles width={13} height={13} />
                    )}
                    {isCurrentlyApplied ? t('Áp dụng lại') : t('Áp dụng thử ngay')}
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {/* Tab 2: Cài đặt & Tùy biến thành phần */}
      {activeTab === 'settings' && (
        <div className="grid gap-6 md:grid-cols-2">
          {/* Cấu hình vị trí & Chu kỳ */}
          <div className="aura-glass-subcard rounded-2xl p-5 space-y-4">
            <h4 className="text-sm font-semibold text-white">{t('Vị trí địa lý & Chu kỳ cập nhật')}</h4>

            <div>
              <label className="text-xs font-medium text-white/60">
                {t('Địa điểm dự báo:')}{' '}
                <span className="font-semibold text-white">
                  {config?.locality_name ? `${config.locality_name} · ${config.city_name}` : config?.city_name || t('Hà Nội')}
                </span>
              </label>
              <CitySearch
                currentCity={config?.city_name || t('Hà Nội')}
                currentLocality={config?.locality_name}
                onSelect={handleCitySelect}
              />
            </div>

            <div>
              <label className="text-xs font-medium text-white/60">{t('Chu kỳ kiểm tra thời tiết')}</label>
              <div className="mt-1.5 grid grid-cols-3 gap-2">
                {[15, 30, 60].map((mins) => (
                  <button
                    key={mins}
                    type="button"
                    onClick={() => void updateConfig({ check_interval_mins: mins })}
                    className={`rounded-xl border py-2 text-xs font-medium transition-colors ${
                      config?.check_interval_mins === mins
                        ? 'border-[var(--accent)] bg-[var(--accent)]/15 text-[var(--accent)] font-semibold'
                        : 'border-white/[0.08] bg-white/[0.03] text-white/50 hover:bg-white/[0.06] hover:text-white'
                    }`}
                  >
                    {mins} {t('phút / lần')}
                  </button>
                ))}
              </div>
            </div>
          </div>

          {/* Thành phần áp dụng vào Windows */}
          <div className="aura-glass-subcard rounded-2xl p-5 space-y-4">
            <h4 className="text-sm font-semibold text-white">{t('Các thành phần cho phép biến đổi')}</h4>
            <p className="text-xs text-white/40">
              {t('Chọn các mục bạn muốn AuraDesk tự động can thiệp vào Windows khi thời tiết chuyển giao:')}
            </p>

            <div className="space-y-2.5">
              {[
                {
                  key: 'apply_theme',
                  label: t('Chế độ Nền Tối Dịu Mắt (Eye-Care Dark Mode)'),
                  desc: t('Tự động duy trì chế độ tối bảo vệ thị giác cho các ứng dụng Windows'),
                },
                {
                  key: 'apply_accent',
                  label: t('Màu nhấn hệ thống (Windows Accent Color)'),
                  desc: t('Màu sắc êm dịu cho thanh trượt, toggle và điểm nhấn UI (giữ Taskbar tối, không lóa)'),
                },
                {
                  key: 'apply_wallpaper',
                  label: t('Hình nền Desktop (Wallpaper)'),
                  desc: t('Tự động đổi hình nền phù hợp với thời điểm trong ngày'),
                },
                {
                  key: 'apply_cursor',
                  label: t('Bộ con trỏ chuột (Cursor Scheme)'),
                  desc: t('Cập nhật 15 biểu tượng con trỏ chuột đồng màu'),
                },
              ].map((item) => {
                const isChecked = config ? (config as unknown as Record<string, boolean>)[item.key] ?? true : true;
                return (
                  <label
                    key={item.key}
                    className="flex cursor-pointer items-start gap-3 rounded-xl border border-white/[0.05] bg-white/[0.02] p-3 transition-colors hover:bg-white/[0.04]"
                  >
                    <input
                      type="checkbox"
                      checked={isChecked}
                      onChange={(e) =>
                        void updateConfig({
                          [item.key]: e.target.checked,
                        })
                      }
                      className="mt-0.5 h-4 w-4 rounded border-white/20 bg-white/10 text-[var(--accent)] focus:ring-[var(--accent)]"
                    />
                    <div className="text-xs">
                      <div className="font-medium text-white/80">{item.label}</div>
                      <div className="text-[11px] text-white/40">{item.desc}</div>
                    </div>
                  </label>
                );
              })}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
