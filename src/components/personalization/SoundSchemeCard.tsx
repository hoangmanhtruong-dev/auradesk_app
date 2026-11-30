import { useEffect, useState } from 'react';
import { Card } from '@/components/common/Card';
import { usePersonalizationStore } from '@/stores/personalizationStore';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { t, translateBackendMessage } from '@/i18n';

const EVENT_ICONS: Record<string, string> = {
  DeviceConnect: '🔌',
  DeviceDisconnect: '⏏️',
  'Notification.Default': '🔔',
  EmptyRecycleBin: '🗑️',
  SystemAsterisk: 'ℹ️',
  SystemHand: '⚠️',
};

export function SoundSchemeCard() {
  const {
    soundSchemes,
    isLoadingSounds,
    previewingSound,
    fetchSoundSchemes,
    applySoundScheme,
    previewSound,
  } = usePersonalizationStore();

  const [selectedScheme, setSelectedScheme] = useState<string>('retro_8bit');

  useEffect(() => {
    void fetchSoundSchemes();
  }, [fetchSoundSchemes]);

  // Sync selectedScheme với active scheme ban đầu
  useEffect(() => {
    const active = soundSchemes.find((s) => s.is_active);
    if (active) {
      setSelectedScheme(active.id);
    }
  }, [soundSchemes]);

  const handleApply = async (schemeId: string) => {
    playClickSound();
    await applySoundScheme(schemeId);
    playSuccessSound();
  };

  const currentSchemeObj = soundSchemes.find((s) => s.id === selectedScheme);
  const isActive = currentSchemeObj?.is_active ?? false;

  const eventList = [
    { id: 'DeviceConnect', name: t('Cắm USB / Sạc') },
    { id: 'DeviceDisconnect', name: t('Rút USB / Sạc') },
    { id: 'Notification.Default', name: t('Thông báo ứng dụng') },
    { id: 'EmptyRecycleBin', name: t('Dọn sạch Thùng rác') },
    { id: 'SystemAsterisk', name: t('Thông tin & Chú ý') },
    { id: 'SystemHand', name: t('Lỗi nghiêm trọng') },
  ];

  return (
    <Card className="flex flex-col gap-4 border-white/[0.08] bg-white/[0.03] p-5 backdrop-blur-2xl">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-tr from-pink-500/20 via-purple-500/20 to-cyan-500/20 border border-white/10 text-base shadow-sm">
            🔊
          </div>
          <div>
            <div className="flex items-center gap-2">
              <h3 className="text-sm font-bold tracking-tight text-white">{t('Tùy biến Âm thanh Hệ thống')}</h3>
              <span className="rounded-full bg-emerald-500/20 border border-emerald-400/30 px-2 py-0.5 text-[9px] font-semibold text-emerald-300">
                HKCU Sound Schemes
              </span>
            </div>
            <p className="text-[11px] text-white/40">
              {t('Đổi âm thanh cắm USB, thông báo, dọn thùng rác theo chủ đề an toàn 100%')}
            </p>
          </div>
        </div>
      </div>

      {/* Scheme Selection Tabs */}
      <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
        {soundSchemes.map((scheme) => {
          const isSelected = selectedScheme === scheme.id;
          return (
            <button
              key={scheme.id}
              type="button"
              onClick={() => {
                playClickSound();
                setSelectedScheme(scheme.id);
              }}
              className={`flex flex-col items-start gap-1 rounded-xl border p-2.5 text-left transition-all ${
                isSelected
                  ? 'border-indigo-400/50 bg-indigo-500/15 shadow-md shadow-indigo-500/10'
                  : 'border-white/[0.08] bg-white/[0.02] hover:bg-white/[0.05]'
              }`}
            >
              <div className="flex w-full items-center justify-between">
                <span className="text-sm">
                  {scheme.id === 'retro_8bit' && '🎮'}
                  {scheme.id === 'matcha_pastel' && '🍵'}
                  {scheme.id === 'cyber_neon' && '⚡'}
                  {scheme.id === 'windows_default' && '🪟'}
                </span>
                {scheme.is_active && (
                  <span className="rounded-full bg-emerald-400/20 text-emerald-300 border border-emerald-400/30 px-1.5 text-[8px] font-bold">
                    {t('Đang dùng')}
                  </span>
                )}
              </div>
              <div className="text-xs font-bold text-white truncate max-w-full">{translateBackendMessage(scheme.name)}</div>
              <div className="text-[10px] text-white/40 line-clamp-1">{translateBackendMessage(scheme.description)}</div>
            </button>
          );
        })}
      </div>

      {/* Events Preview Grid */}
      <div className="rounded-2xl border border-white/[0.08] bg-black/30 p-3.5 space-y-2.5">
        <div className="flex items-center justify-between text-[11px] text-white/50">
          <span>{t('Nghe thử các sự kiện âm thanh (')}{currentSchemeObj?.name || t('Đang chọn')})</span>
          <span className="text-[10px] text-white/30">16-bit 44.1kHz PCM</span>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-2">
          {eventList.map((ev) => {
            const isPlaying = previewingSound === `${selectedScheme}:${ev.id}`;
            return (
              <div
                key={ev.id}
                className="flex items-center justify-between gap-2 rounded-xl border border-white/[0.06] bg-white/[0.02] px-2.5 py-1.5"
              >
                <div className="flex items-center gap-1.5 min-w-0">
                  <span className="text-xs">{EVENT_ICONS[ev.id] || '🎵'}</span>
                  <span className="text-[11px] font-medium text-white/80 truncate">{translateBackendMessage(ev.name)}</span>
                </div>
                <button
                  type="button"
                  title={t('Nghe thử âm thanh này')}
                  onClick={() => void previewSound(selectedScheme, ev.id)}
                  disabled={isPlaying}
                  className={`flex h-6 w-6 items-center justify-center rounded-lg border text-[10px] transition-all ${
                    isPlaying
                      ? 'border-indigo-400 bg-indigo-500 text-white animate-pulse'
                      : 'border-white/10 bg-white/5 text-white/70 hover:bg-white/15 hover:text-white'
                  }`}
                >
                  {isPlaying ? '■' : '▶'}
                </button>
              </div>
            );
          })}
        </div>
      </div>

      {/* Action Footer */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-white/[0.06] pt-3">
        <div className="flex items-center gap-2 text-[11px] text-emerald-400/80">
          <span className="h-2 w-2 rounded-full bg-emerald-400" />
          <span>{t('Ghi an toàn vào HKCU\\AppEvents · Không chạm file hệ thống')}</span>
        </div>

        <div className="flex items-center gap-2">
          {selectedScheme !== 'windows_default' && (
            <button
              type="button"
              onClick={() => void handleApply('windows_default')}
              disabled={isLoadingSounds}
              className="rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-xs font-semibold text-white/70 transition-all hover:bg-white/10 hover:text-white active:scale-95 disabled:opacity-50"
            >
              {t('Khôi phục gốc')}
            </button>
          )}

          <button
            type="button"
            onClick={() => void handleApply(selectedScheme)}
            disabled={isLoadingSounds || isActive}
            className={`flex items-center gap-1.5 rounded-lg px-4 py-1.5 text-xs font-bold transition-all shadow-md active:scale-95 ${
              isActive
                ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-400/30 cursor-default'
                : 'bg-indigo-600 text-white hover:bg-indigo-500'
            }`}
          >
            <span>{isActive ? t('✓ Đang áp dụng') : t('Áp dụng vào Windows')}</span>
          </button>
        </div>
      </div>
    </Card>
  );
}
