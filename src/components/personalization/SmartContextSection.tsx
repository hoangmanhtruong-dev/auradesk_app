import { useEffect, useState } from 'react';
import { Card } from '@/components/common/Card';
import { useSmartContextStore } from '@/stores/smartContextStore';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { usePresetStore } from '@/stores/presetStore';
import { collectionRequiresPro } from '@/types/catalog';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { t, translateBackendMessage } from '@/i18n';

export function SmartContextSection() {
  const {
    config,
    status,
    fetchConfig,
    fetchStatus,
    toggleAppProfiles,
    toggleGameMode,
    toggleOledCare,
    setOledIdleMinutes,
    toggleRule,
    toggleOledHiddenManual,
    saveConfig,
  } = useSmartContextStore();
  const manifest = useCatalogStore((s) => s.manifest);
  const loadCatalog = useCatalogStore((s) => s.loadCatalog);
  const hasPro = useLicenseStore((s) => s.tier !== 'Free');
  const collections = manifest?.collections ?? [];
  const presets = usePresetStore((s) => s.presets);
  const profiles = presets.filter((preset) => preset.desktop);
  const [exe, setExe] = useState('');
  const [appTarget, setAppTarget] = useState('');

  useEffect(() => {
    if (!manifest) void loadCatalog();
  }, [manifest, loadCatalog]);

  const setRuleTheme = (ruleId: string, themeId: string) => {
    void saveConfig({
      ...config,
      rules: config.rules.map((r) => r.id === ruleId
        ? { ...r, theme_id: themeId.startsWith('profile:') ? r.theme_id : themeId,
            profile_id: themeId.startsWith('profile:') ? themeId.slice(8) : null }
        : r),
    });
  };

  useEffect(() => {
    void fetchConfig();
    void fetchStatus();

    const statusTimer = setInterval(() => {
      void fetchStatus();
    }, 2000);

    return () => {
      clearInterval(statusTimer);
    };
  }, [fetchConfig, fetchStatus]);

  return (
    <div className="space-y-4">
      {/* 3 Bento Cards: App-Linked, Game Mode, OLED Care */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 items-stretch">
        {/* Card 1 (7 cols): App-Linked Profiles */}
        <Card className="lg:col-span-7 flex flex-col justify-between gap-4 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
          <div className="space-y-3.5">
            {/* Header */}
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2.5">
                <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-tr from-violet-500/20 via-fuchsia-500/20 to-indigo-500/20 border border-white/10 text-base shadow-sm">
                  ⚡
                </div>
                <div>
                  <div className="flex items-center gap-2">
                    <h3 className="text-sm font-bold tracking-tight text-white">{t('Hồ sơ theo ứng dụng')}</h3>
                  </div>
                  <p className="text-[11px] text-white/40">
                    {t('Tự đổi theme theo ứng dụng đang mở (VS Code → Dark Matrix, Word → Eye-Care)')}
                  </p>
                </div>
              </div>

              {/* Master Switch */}
              <button
                type="button"
                role="switch"
                aria-label={t('Hồ sơ theo ứng dụng')}
                aria-checked={config.app_profiles_enabled}
                onClick={() => {
                  playClickSound();
                  void toggleAppProfiles(!config.app_profiles_enabled);
                }}
                className={`relative inline-flex h-5 w-9 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ease-in-out ${
                  config.app_profiles_enabled ? 'bg-violet-600' : 'bg-white/15'
                }`}
              >
                <span
                  className={`pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow-md ring-0 transition duration-200 ease-in-out ${
                    config.app_profiles_enabled ? 'translate-x-4' : 'translate-x-0.5'
                  } mt-0.5`}
                />
              </button>
            </div>

            {/* Foreground Process Realtime Indicator */}
            <div className="flex items-center justify-between rounded-xl border border-white/[0.06] bg-black/30 px-3 py-2">
              <div className="flex items-center gap-2 text-xs">
                <span className="h-2 w-2 rounded-full bg-emerald-400 animate-pulse" />
                <span className="text-white/50">{t('Cửa sổ đang làm việc:')}</span>
                <span className="font-mono font-bold text-white">{status.current_foreground_exe}</span>
              </div>
              {status.active_profile_id && (
                <span className="rounded-full bg-violet-400/20 text-violet-300 border border-violet-400/30 px-2 py-0.5 text-[10px] font-bold">
                  {t('Hồ sơ:')} {status.active_profile_id}
                </span>
              )}
            </div>

            {/* Rules List */}
            <form className="flex flex-wrap items-center gap-2" onSubmit={async (event) => {
              event.preventDefault();
              const pattern = exe.trim().toLowerCase();
              if (!/^[^\\/:*?"<>|]+\.exe$/.test(pattern) || !appTarget || !hasPro) return;
              const id = `custom_${pattern}`;
              await saveConfig({
                ...config,
                rules: [{ id, name: pattern, exe_patterns: [pattern], theme_id: '', profile_id: appTarget, is_enabled: true },
                  ...config.rules.filter((rule) => rule.id !== id)],
              });
              setExe('');
            }}>
              <input value={exe} onChange={(event) => setExe(event.target.value)}
                aria-label={t('Tên tệp ứng dụng')} placeholder="notepad.exe"
                className="min-w-0 rounded-md border border-white/10 bg-black/40 px-2 py-1 text-xs text-white" />
              <select value={appTarget} onChange={(event) => setAppTarget(event.target.value)}
                aria-label={t('Hồ sơ Pro cho ứng dụng')}
                className="min-w-0 rounded-md border border-white/10 bg-black/40 px-2 py-1 text-xs text-white">
                <option value="">{t('Chọn hồ sơ Pro')}</option>
                {profiles.map((profile) => <option key={profile.id} value={profile.id}>{profile.name}</option>)}
              </select>
              <button type="submit" disabled={!/^[^\\/:*?"<>|]+\.exe$/i.test(exe.trim()) || !appTarget || !hasPro}
                className="rounded-md bg-violet-600 px-2 py-1 text-xs text-white disabled:opacity-45">
                {t('Thêm quy tắc')}
              </button>
            </form>
            <div className="space-y-2">
              {config.rules.map((rule) => {
                const isMatching = status.active_profile_id === rule.id;
                const ruleTheme = collections.find((c) => c.id === rule.theme_id);
                const value = rule.profile_id ? `profile:${rule.profile_id}` : rule.theme_id;
                const needsPro = !hasPro && (Boolean(rule.profile_id) || (!!ruleTheme && collectionRequiresPro(ruleTheme)));
                return (
                  <div
                    key={rule.id}
                    className={`flex items-center justify-between gap-3 rounded-xl border p-2.5 transition-all ${
                      isMatching
                        ? 'border-violet-500/50 bg-violet-500/10 shadow-sm'
                        : 'border-white/[0.06] bg-white/[0.01] hover:bg-white/[0.03]'
                    }`}
                  >
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center gap-2">
                        <span className="text-xs font-bold text-white truncate">{translateBackendMessage(rule.name)}</span>
                        {isMatching && (
                          <span className="rounded-full bg-emerald-400/20 text-emerald-300 px-1.5 text-[8px] font-bold">
                            {t('Đang khớp')}
                          </span>
                        )}
                      </div>
                      <div className="font-mono text-[10px] text-white/40 truncate">
                        {rule.exe_patterns.join(', ')}
                      </div>
                      <div className="mt-1.5 flex items-center gap-2">
                        <span className="text-[10px] text-white/45">{t('Bộ phối:')}</span>
                        <select
                          value={value}
                          onChange={(e) => setRuleTheme(rule.id, e.target.value)}
                          aria-label={t('Bộ phối cho hồ sơ {0}', rule.name)}
                          className="min-w-0 max-w-[220px] rounded-md border border-white/10 bg-black/40 px-1.5 py-0.5 text-[11px] text-white/85 focus:border-[var(--accent)] focus:outline-none"
                        >
                          {rule.profile_id && !profiles.some((profile) => profile.id === rule.profile_id) && (
                            <option value={value}>{t('Hồ sơ không còn khả dụng')}</option>
                          )}
                          {!ruleTheme && !rule.profile_id && <option value={value}>{value}</option>}
                          {profiles.map((profile) => (
                            <option key={profile.id} value={`profile:${profile.id}`} disabled={!hasPro} className="bg-zinc-900">
                              {profile.name} · Pro
                            </option>
                          ))}
                          {collections.map((c) => {
                            const locked = collectionRequiresPro(c) && !hasPro;
                            return (
                              <option
                                key={c.id}
                                value={c.id}
                                disabled={locked && c.id !== rule.theme_id}
                                className="bg-zinc-900"
                              >
                                {c.name}
                                {collectionRequiresPro(c) ? ' · Pro' : ''}
                              </option>
                            );
                          })}
                        </select>
                        {needsPro && (
                          <span className="text-[10px] font-medium text-amber-300">
                            {t('Cần Pro — chọn bộ phối khác')}
                          </span>
                        )}
                      </div>
                    </div>

                    {rule.id.startsWith('custom_') && <button type="button" aria-label={t('Xóa quy tắc {0}', rule.name)}
                      onClick={() => void saveConfig({ ...config, rules: config.rules.filter((r) => r.id !== rule.id) })}
                      className="rounded px-1 text-white/65">×</button>}
                    <button
                      type="button"
                      role="switch"
                      aria-checked={rule.is_enabled}
                      onClick={() => {
                        playClickSound();
                        void toggleRule(rule.id, !rule.is_enabled);
                      }}
                      className={`relative inline-flex h-4 w-7 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ${
                        rule.is_enabled ? 'bg-violet-500' : 'bg-white/10'
                      }`}
                    >
                      <span
                        className={`pointer-events-none inline-block h-3 w-3 transform rounded-full bg-white shadow-sm transition duration-200 ${
                          rule.is_enabled ? 'translate-x-3.5' : 'translate-x-0.5'
                        } mt-0.5`}
                      />
                    </button>
                  </div>
                );
              })}
            </div>
          </div>

          <div className="flex items-center justify-between border-t border-white/[0.06] pt-3 text-[10px] text-white/40">
            <span>{t('Kiến trúc Event-Driven · Tự hoàn nguyên khi chuyển sang app khác')}</span>
            <span>0% CPU Idle</span>
          </div>
        </Card>

        {/* Cột phải (5 cols): Xếp chồng Game Mode & Smart OLED Care */}
        <div className="lg:col-span-5 flex flex-col gap-4">
          {/* Card 2: Game Mode / Fullscreen Freeze */}
          <Card className="flex flex-col justify-between gap-3 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
            <div className="space-y-3">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <span className="text-base">🎮</span>
                  <h4 className="text-xs font-bold text-white">Game Mode (Fullscreen Freeze)</h4>
                </div>
                <button
                  type="button"
                  role="switch"
                  aria-checked={config.game_mode_enabled}
                  onClick={() => {
                    playClickSound();
                    void toggleGameMode(!config.game_mode_enabled);
                  }}
                  className={`relative inline-flex h-5 w-9 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ${
                    config.game_mode_enabled ? 'bg-rose-500' : 'bg-white/15'
                  }`}
                >
                  <span
                    className={`pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow-md transition duration-200 ${
                      config.game_mode_enabled ? 'translate-x-4' : 'translate-x-0.5'
                    } mt-0.5`}
                  />
                </button>
              </div>

              {/* Status Indicator */}
              <div
                className={`flex items-center gap-2 rounded-xl border p-2 text-xs font-semibold ${
                  status.is_game_mode
                    ? 'border-rose-500/40 bg-rose-500/15 text-rose-300'
                    : 'border-white/[0.06] bg-black/30 text-white/60'
                }`}
              >
                <span>{status.is_game_mode ? t('🔥 Đang chạy Toàn màn hình (Đã đóng băng)') : t('🟢 Chế độ Desktop thông thường')}</span>
              </div>

              <ul className="space-y-1 text-[11px] text-white/50 list-disc list-inside">
                <li>{t('Tự động ẩn Floating Island khi chơi game/xem phim.')}</li>
                <li>{t('Tạm dừng đo sóng nhạc & timer để trả 100% tài nguyên CPU/GPU.')}</li>
              </ul>
            </div>
          </Card>

          {/* Card 3: Smart OLED Care */}
          <Card className="flex flex-col justify-between gap-3 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
            <div className="space-y-3">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <span className="text-base">🛡️</span>
                  <h4 className="text-xs font-bold text-white">Smart OLED Care</h4>
                </div>
                <button
                  type="button"
                  role="switch"
                  aria-checked={config.oled_care_enabled}
                  onClick={() => {
                    playClickSound();
                    void toggleOledCare(!config.oled_care_enabled);
                  }}
                  className={`relative inline-flex h-5 w-9 shrink-0 cursor-pointer rounded-full transition-colors duration-200 ${
                    config.oled_care_enabled ? 'bg-amber-500' : 'bg-white/15'
                  }`}
                >
                  <span
                    className={`pointer-events-none inline-block h-4 w-4 transform rounded-full bg-white shadow-md transition duration-200 ${
                      config.oled_care_enabled ? 'translate-x-4' : 'translate-x-0.5'
                    } mt-0.5`}
                  />
                </button>
              </div>

              <div className="flex items-center justify-between rounded-xl border border-white/[0.06] bg-black/30 px-3 py-2 text-xs">
                <span className="text-white/50">{t('Không di chuột:')}</span>
                <span className="font-mono font-bold text-amber-300">
                  {status.idle_seconds}s {status.is_oled_hidden && t('· Đang ẩn Icons')}
                </span>
              </div>

              <div className="flex items-center justify-between gap-2 text-xs">
                <span className="text-[11px] text-white/50">{t('Tự ẩn icon sau:')}</span>
                <select
                  value={config.oled_idle_minutes}
                  onChange={(e) => {
                    playClickSound();
                    void setOledIdleMinutes(Number(e.target.value));
                  }}
                  className="rounded-lg border border-white/10 bg-white/5 px-2 py-1 text-xs text-white focus:outline-none focus:ring-1 focus:ring-amber-400"
                >
                  <option value={1} className="bg-zinc-900">{t('1 phút (Thử nghiệm)')}</option>
                  <option value={3} className="bg-zinc-900">{t('3 phút')}</option>
                  <option value={5} className="bg-zinc-900">{t('5 phút (Khuyên dùng)')}</option>
                  <option value={10} className="bg-zinc-900">{t('10 phút')}</option>
                </select>
              </div>

              {/* Manual Test Button */}
              <div className="flex items-center justify-between border-t border-white/[0.06] pt-2">
                <span className="text-[10px] text-white/40">{t('Chống lưu ảnh màn hình')}</span>
                <button
                  type="button"
                  onClick={() => {
                    playClickSound();
                    void toggleOledHiddenManual(!status.is_oled_hidden);
                    playSuccessSound();
                  }}
                  className="rounded-lg border border-white/10 bg-white/[0.03] px-2.5 py-1 text-[10px] font-semibold text-white/80 transition-all hover:bg-white/10 hover:text-white active:scale-95"
                >
                  {status.is_oled_hidden ? t('👁️ Hiện lại Desktop') : t('🙈 Thử ẩn Desktop')}
                </button>
              </div>
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
}
