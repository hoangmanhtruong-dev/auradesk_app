import { useState } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { useWorkstationStore } from '@/stores/workstationStore';
import type { PomodoroMode } from '@/stores/workstationStore';
import type { AmbientSoundType } from '@/lib/ambientAudio';
import { t } from '@/i18n';

const AMBIENT_CHANNELS: { type: AmbientSoundType; label: string; icon: string }[] = [
  { type: 'rain', label: t('Mưa'), icon: '🌧️' },
  { type: 'fire', label: t('Củi'), icon: '🔥' },
  { type: 'wind', label: t('Rừng'), icon: '🌲' },
  { type: 'keyboard', label: t('Phím'), icon: '⌨️' },
];

export function PomodoroTab() {
  const {
    pomodoroMode,
    timeLeft,
    isPomodoroRunning,
    sessionsCompleted,
    focusModeEnabled,
    setFocusModeEnabled,
    setPomodoroMode,
    startPomodoro,
    pausePomodoro,
    resetPomodoro,
    ambientSounds,
    toggleAmbientSound,
    setAmbientVolume,
    stopAllAmbientSounds,
  } = useWorkstationStore();

  const [confirmAction, setConfirmAction] = useState<'pause' | 'reset' | null>(null);
  const [selectedAmbientForVol, setSelectedAmbientForVol] = useState<AmbientSoundType | null>(null);

  const totalDuration =
    pomodoroMode === 'focus' ? 25 * 60 : pomodoroMode === 'short_break' ? 5 * 60 : 15 * 60;
  const progressPercent = Math.max(0, Math.min(100, ((totalDuration - timeLeft) / totalDuration) * 100));

  const formatTime = (secs: number) => {
    const m = Math.floor(secs / 60);
    const s = secs % 60;
    return `${m.toString().padStart(2, '0')}:${s.toString().padStart(2, '0')}`;
  };

  const handleStartOrPause = () => {
    if (isPomodoroRunning) {
      // Yêu cầu xác nhận trước khi tạm dừng nếu đang trong phiên
      setConfirmAction('pause');
    } else {
      startPomodoro();
    }
  };

  const handleReset = () => {
    if (isPomodoroRunning) {
      setConfirmAction('reset');
    } else {
      resetPomodoro();
    }
  };

  const executeConfirmedAction = () => {
    if (confirmAction === 'pause') {
      pausePomodoro();
    } else if (confirmAction === 'reset') {
      resetPomodoro();
    }
    setConfirmAction(null);
  };

  const isAnyAmbientActive = Object.values(ambientSounds).some((s) => s.active);

  return (
    <div className="relative flex flex-col h-[152px] rounded-2xl border border-white/[0.08] bg-white/[0.03] p-2.5 justify-between overflow-hidden">
      {/* Lớp xác nhận tạm dừng / hủy phiên (Chống bấm nhầm & xao nhãng) */}
      <AnimatePresence>
        {confirmAction && (
          <motion.div
            initial={{ opacity: 0, scale: 0.95 }}
            animate={{ opacity: 1, scale: 1 }}
            exit={{ opacity: 0, scale: 0.95 }}
            className="absolute inset-0 z-30 flex flex-col items-center justify-center bg-black/90 p-3 text-center backdrop-blur-md"
          >
            <div className="text-base">⚠️</div>
            <div className="mt-0.5 text-[11px] font-bold text-amber-300">
              {t('Bạn có việc quan trọng cần tạm dừng?')}
            </div>
            <p className="mt-0.5 text-[9px] text-white/60 max-w-[260px]">
              {t('Duy trì tập trung giúp bạn hoàn thành công việc nhanh hơn. Bạn có chắc muốn gián đoạn không?')}
            </p>
            <div className="mt-2 flex items-center gap-2">
              <button
                type="button"
                onClick={() => setConfirmAction(null)}
                className="rounded-lg bg-emerald-500/20 border border-emerald-400/40 px-2.5 py-1 text-[10px] font-bold text-emerald-300 hover:bg-emerald-500/30"
              >
                {t('Tiếp tục tập trung')}
              </button>
              <button
                type="button"
                onClick={executeConfirmedAction}
                className="rounded-lg bg-white/10 px-2.5 py-1 text-[10px] font-medium text-white/70 hover:bg-white/20 hover:text-white"
              >
                {t('Xác nhận')} {confirmAction === 'pause' ? t('tạm dừng') : t('đặt lại')}
              </button>
            </div>
          </motion.div>
        )}
      </AnimatePresence>

      {/* 1. Thanh trên: Bộ chọn Mode & Tùy chọn DND Chặn Thông báo */}
      <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] pb-1.5">
        {/* Mode Pills */}
        <div className="flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5 text-[9px]">
          {(
            [
              ['focus', '🎯 25m', t('Tập trung')],
              ['short_break', '☕ 5m', t('Nghỉ ngắn')],
              ['long_break', '🌴 15m', t('Nghỉ dài')],
            ] as [PomodoroMode, string, string][]
          ).map(([m, lbl, fullLbl]) => (
            <button
              key={m}
              type="button"
              disabled={isPomodoroRunning}
              onClick={() => setPomodoroMode(m)}
              title={fullLbl}
              className={`rounded px-1.5 py-0.5 font-medium transition-all ${
                pomodoroMode === m
                  ? 'bg-white/20 text-white font-bold shadow-sm'
                  : 'text-white/40 hover:text-white/70 disabled:opacity-40'
              }`}
            >
              {lbl}
            </button>
          ))}
        </div>

        {/* Nút Chặn thông báo (Focus Assist / DND) */}
        <button
          type="button"
          onClick={() => setFocusModeEnabled(!focusModeEnabled)}
          title={
            focusModeEnabled
              ? t('Đang bật chặn thông báo Zalo, Messenger, Teams khi tập trung')
              : t('Click để tự động tắt thông báo khi bắt đầu phiên')
          }
          className={`flex items-center gap-1 rounded-lg px-1.5 py-0.5 text-[9px] font-semibold border transition-all ${
            focusModeEnabled
              ? 'bg-emerald-400/15 border-emerald-400/30 text-emerald-300'
              : 'bg-white/[0.04] border-white/[0.08] text-white/40 hover:text-white/70'
          }`}
        >
          <span>{focusModeEnabled ? '🔕' : '🔔'}</span>
          <span>{focusModeEnabled ? t('Chặn TB') : t('Nhận TB')}</span>
        </button>

        {/* Số phiên hoàn thành */}
        <div className="text-[9px] font-semibold text-white/50" title={t('Số phiên hoàn thành hôm nay')}>
          🍅 <span className="font-mono text-white/80">{sessionsCompleted}</span>
        </div>
      </div>

      {/* 2. Phần giữa: Đồng hồ to rõ + Nút điều khiển */}
      <div className="flex items-center justify-between gap-3 py-1">
        {/* Đồng hồ số to, rõ ràng, dễ nhìn */}
        <div className="flex flex-col min-w-[120px]">
          <div className="flex items-center gap-2">
            <span
              className={`font-mono text-2xl font-black tracking-tight tabular-nums ${
                isPomodoroRunning ? 'text-emerald-400 drop-shadow-[0_0_12px_rgba(52,211,153,0.4)]' : 'text-white'
              }`}
            >
              {formatTime(timeLeft)}
            </span>
            {isPomodoroRunning && (
              <span className="flex h-2 w-2 rounded-full bg-emerald-400 animate-ping" />
            )}
          </div>
          {/* Progress bar trực quan */}
          <div className="mt-1 h-1 w-full rounded-full bg-white/10 overflow-hidden">
            <motion.div
              className="h-full bg-gradient-to-r from-emerald-400 to-teal-300"
              style={{ width: `${progressPercent}%` }}
              transition={{ ease: 'linear', duration: 0.5 }}
            />
          </div>
        </div>

        {/* Nút hành động Start / Pause / Reset */}
        <div className="flex items-center gap-1.5">
          <motion.button
            whileTap={{ scale: 0.92 }}
            type="button"
            onClick={handleStartOrPause}
            className={`flex items-center gap-1 rounded-xl px-3 py-1.5 text-[11px] font-bold shadow-md transition-all ${
              isPomodoroRunning
                ? 'bg-amber-400/25 text-amber-200 border border-amber-400/40 hover:bg-amber-400/35'
                : 'bg-emerald-500 text-black hover:bg-emerald-400 hover:brightness-105'
            }`}
          >
            <span>{isPomodoroRunning ? t('⏸ Tạm dừng') : t('▶ Bắt đầu')}</span>
          </motion.button>

          <motion.button
            whileTap={{ scale: 0.92 }}
            type="button"
            onClick={handleReset}
            className="flex h-8 w-8 items-center justify-center rounded-xl bg-white/[0.06] text-white/50 hover:bg-white/[0.14] hover:text-white text-xs transition-colors"
            title={t('Đặt lại đồng hồ')}
          >
            ↺
          </motion.button>
        </div>
      </div>

      {/* 3. Phần dưới: Âm thanh nền (Ambient Sound Quick Chips - Tinh gọn, không chiếm chỗ) */}
      <div className="flex items-center justify-between gap-1 border-t border-white/[0.06] pt-1.5">
        <div className="flex items-center gap-1 flex-1 overflow-x-auto">
          {AMBIENT_CHANNELS.map(({ type, label, icon }) => {
            const sound = ambientSounds[type];
            return (
              <div key={type} className="relative group">
                <button
                  type="button"
                  onClick={() => {
                    toggleAmbientSound(type);
                    setSelectedAmbientForVol(type);
                  }}
                  title={t('{0}: Click để bật/tắt', label)}
                  className={`flex items-center gap-1 rounded-lg px-2 py-0.5 text-[9px] font-medium border transition-all ${
                    sound.active
                      ? 'border-emerald-400/40 bg-emerald-400/20 text-emerald-200 shadow-sm'
                      : 'border-white/[0.06] bg-white/[0.02] text-white/40 hover:text-white/70 hover:bg-white/[0.05]'
                  }`}
                >
                  <span>{icon}</span>
                  <span>{label}</span>
                  {sound.active && <span className="h-1 w-1 rounded-full bg-emerald-400 animate-pulse" />}
                </button>
              </div>
            );
          })}
        </div>

        {/* Thanh âm lượng nhỏ gọn nếu có âm thanh đang mở */}
        {isAnyAmbientActive && (
          <div className="flex items-center gap-1 shrink-0 ml-1">
            {selectedAmbientForVol && ambientSounds[selectedAmbientForVol]?.active && (
              <input
                type="range"
                min="0"
                max="1"
                step="0.05"
                value={ambientSounds[selectedAmbientForVol].volume}
                onChange={(e) => setAmbientVolume(selectedAmbientForVol, parseFloat(e.target.value))}
                title={t('Âm lượng {0}', selectedAmbientForVol)}
                className="h-1 w-12 accent-emerald-400 bg-white/20 rounded cursor-pointer"
              />
            )}
            <button
              type="button"
              onClick={stopAllAmbientSounds}
              title={t('Tắt toàn bộ âm thanh nền')}
              className="flex h-5 w-5 items-center justify-center rounded-md bg-white/[0.06] text-[8px] text-white/40 hover:text-rose-400 hover:bg-rose-500/10 transition-colors"
            >
              ⏹
            </button>
          </div>
        )}
      </div>
    </div>
  );
}