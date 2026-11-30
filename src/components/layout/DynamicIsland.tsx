import { useState, useEffect, useRef, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { useShallow } from 'zustand/react/shallow';
import {
  IconSun,
  IconMoon,
  IconCloudSun,
  IconCloud,
  IconRefresh,
} from '@/components/common/Icons';
import { AudioVisualizer } from '@/components/common/AudioVisualizer';
import { useTheme } from '@/hooks/useTheme';
import { useWeather } from '@/hooks/useWeather';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import { useCatalogStore } from '@/stores/catalogStore';
import { useMedia } from '@/hooks/useMedia';
import {
  islandToggleFloating,
  islandResizeFloating,
  islandIsFloatingActive,
  islandOpenMainApp,
} from '@/lib/api';
import {
  playPopSound,
  playClickSound,
  playSuccessSound,
  isSoundEnabled,
  setSoundEnabled,
} from '@/lib/sound';
import { NAV_ITEMS, type NavId } from '@/components/layout/Sidebar';
import { useWorkstationStore } from '@/stores/workstationStore';
import type { WorkstationTab } from '@/stores/workstationStore';
import { useSmartContextStore } from '@/stores/smartContextStore';
import { DropShelfTab } from '@/components/workstation/DropShelfTab';
import { PomodoroTab } from '@/components/workstation/PomodoroTab';
import { ClipboardTab } from '@/components/workstation/ClipboardTab';
import { localeTag, t } from '@/i18n';

interface DynamicIslandProps {
  activeTab?: NavId;
  onNavigate?: (id: NavId) => void;
  isFloatingStandalone?: boolean;
}

const WEATHER_ICONS: Record<string, typeof IconSun> = {
  morning: IconCloudSun,
  day: IconSun,
  evening: IconCloudSun,
  night: IconMoon,
  rain: IconCloud,
};

const WEATHER_LABEL: Record<string, string> = {
  morning: t('Buổi sáng'),
  day: t('Ngày'),
  evening: t('Hoàng hôn'),
  night: t('Đêm'),
  rain: t('Mưa'),
};

// Hook đồng hồ thời gian thực HH:mm - Chỉ re-render khi số phút thay đổi; tạm dừng khi Game Mode bật
function useRealtimeClock(paused = false) {
  const [timeStr, setTimeStr] = useState(() => {
    const now = new Date();
    return now.toLocaleTimeString(localeTag, { hour: '2-digit', minute: '2-digit' });
  });

  useEffect(() => {
    if (paused) return;
    const syncClock = () => {
      const now = new Date();
      const nextStr = now.toLocaleTimeString(localeTag, { hour: '2-digit', minute: '2-digit' });
      setTimeStr((prev) => (prev !== nextStr ? nextStr : prev));
    };
    syncClock();
    const timer = setInterval(syncClock, 1000);
    return () => clearInterval(timer);
  }, [paused]);

  return timeStr;
}

// 1. Spring Physics chuẩn iOS: Nảy nhẹ ~3% khi mở, dứt khoát khi thu
const expandSpring = {
  type: 'spring' as const,
  stiffness: 440,
  damping: 30,
  mass: 0.75,
};

const collapseSpring = {
  type: 'spring' as const,
  stiffness: 520,
  damping: 38,
  mass: 0.7,
};

export function DynamicIsland({
  activeTab = 'overview',
  onNavigate,
  isFloatingStandalone = false,
}: DynamicIslandProps) {
  const [isExpanded, setIsExpanded] = useState(false);
  const [isPinned, setIsPinned] = useState(false);
  const [toastMessage, setToastMessage] = useState<string | null>(null);
  const [soundActive, setSoundActive] = useState(() => isSoundEnabled());
  const [isFloatingOnDesktop, setIsFloatingOnDesktop] = useState(false);
  const [isSyncRotating, setIsSyncRotating] = useState(false);

  // Workstation Store (chọn lọc để tránh re-render dư thừa)
  const {
    activeTab: workstationTab,
    setActiveTab: setWorkstationTab,
    shelfItems,
    isPomodoroRunning,
    timeLeft,
    clipboardItems,
    setIsDraggingOver,
  } = useWorkstationStore(
    useShallow((s) => ({
      activeTab: s.activeTab,
      setActiveTab: s.setActiveTab,
      shelfItems: s.shelfItems,
      isPomodoroRunning: s.isPomodoroRunning,
      timeLeft: s.timeLeft,
      clipboardItems: s.clipboardItems,
      setIsDraggingOver: s.setIsDraggingOver,
    }))
  );

  // Timers cho Hover Intent (45ms) và Graceful Mouse Leave (220ms)
  const hoverIntentTimer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const leaveGraceTimer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const isExpandedRef = useRef(isExpanded);
  isExpandedRef.current = isExpanded;

  const isGameMode = useSmartContextStore((s) => s.status.is_game_mode);
  const timeStr = useRealtimeClock(isGameMode);
  const { mode, accent, setMode } = useTheme();
  const { temperatureC, state: weatherState, lastUpdated } = useWeather();
  const { syncNow, isApplying, config } = useWeatherThemeStore(
    useShallow((s) => ({ syncNow: s.syncNow, isApplying: s.isApplying, config: s.config }))
  );
  const { hasUndo, undoLastApply } = useCatalogStore(
    useShallow((s) => ({ hasUndo: s.hasUndo, undoLastApply: s.undoLastApply }))
  );
  const { media, isPlaying, playPause, next, prev, volumeUp, volumeDown, volumeMute } = useMedia();
  const isVisualizerActive = isPlaying && !isGameMode;

  const WeatherIcon = WEATHER_ICONS[weatherState] ?? IconSun;
  const isEyeCare = accent.prevalence === 0;

  // Mở rộng Island (ổn định reference bằng useCallback + ref, không bao giờ stale closure)
  const openIsland = useCallback(async () => {
    if (leaveGraceTimer.current) {
      clearTimeout(leaveGraceTimer.current);
      leaveGraceTimer.current = null;
    }
    if (hoverIntentTimer.current) {
      clearTimeout(hoverIntentTimer.current);
      hoverIntentTimer.current = null;
    }

    if (!isExpandedRef.current) {
      playPopSound(true);
      isExpandedRef.current = true;
      setIsExpanded(true);

      if (isFloatingStandalone) {
        try {
          await islandResizeFloating(true);
        } catch {
          // Ignore
        }
      }
    }
  }, [isFloatingStandalone]);

  // Phím tắt toàn cục Alt + V: Mở thẳng Tab Clipboard trên Dynamic Island
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.altKey && (e.key === 'v' || e.key === 'V')) {
        e.preventDefault();
        setWorkstationTab('clipboard');
        void openIsland();
      }
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [openIsland, setWorkstationTab]);

  // Kiểm tra trạng thái ghim nổi desktop khi khởi động
  useEffect(() => {
    void (async () => {
      try {
        const active = await islandIsFloatingActive();
        setIsFloatingOnDesktop(active);
      } catch {
        // Ignore khi chạy trên browser preview
      }
    })();
  }, []);

  // Tự động đóng toast sau 1.2 giây (giảm từ 2.2s để không che giao diện lâu)
  useEffect(() => {
    if (toastMessage) {
      const timer = setTimeout(() => setToastMessage(null), 1200);
      return () => clearTimeout(timer);
    }
  }, [toastMessage]);

  // Clean-up timers khi unmount
  useEffect(() => {
    return () => {
      if (hoverIntentTimer.current) clearTimeout(hoverIntentTimer.current);
      if (leaveGraceTimer.current) clearTimeout(leaveGraceTimer.current);
    };
  }, []);

  // Thu gọn Island (chỉ chặn tự thu gọn khi người dùng Ghim mở `isPinned`, không chặn bởi `isFloatingOnDesktop`)
  const closeIsland = async (force = false) => {
    if (hoverIntentTimer.current) {
      clearTimeout(hoverIntentTimer.current);
      hoverIntentTimer.current = null;
    }
    if (leaveGraceTimer.current) {
      clearTimeout(leaveGraceTimer.current);
      leaveGraceTimer.current = null;
    }

    if (!force && isPinned) {
      return;
    }

    if (isExpandedRef.current) {
      playPopSound(false);
      isExpandedRef.current = false;
      setIsExpanded(false);

      if (isFloatingStandalone) {
        try {
          await islandResizeFloating(false);
        } catch {
          // Ignore
        }
      }
    }
  };

  // Click trực tiếp vào Pill mở ngay lập tức (không đợi hover)
  const handlePillClick = () => {
    if (!isExpanded) {
      void openIsland();
    }
  };

  // Hover Intent: Giữ chuột 45ms là mở tức thì (không tạo cảm giác trễ)
  const handleMouseEnter = () => {
    if (leaveGraceTimer.current) {
      clearTimeout(leaveGraceTimer.current);
      leaveGraceTimer.current = null;
    }

    if (!isExpanded) {
      hoverIntentTimer.current = setTimeout(() => {
        void openIsland();
      }, 45);
    }
  };

  // Graceful Mouse Leave: Khi chuột lỡ trượt ra ngoài, đợi 220ms mới đóng
  const handleMouseLeave = () => {
    if (hoverIntentTimer.current) {
      clearTimeout(hoverIntentTimer.current);
      hoverIntentTimer.current = null;
    }

    if (isExpanded && !isPinned) {
      leaveGraceTimer.current = setTimeout(() => {
        void closeIsland();
      }, 220);
    }
  };

  const handleTogglePin = (e: React.MouseEvent) => {
    e.stopPropagation();
    playClickSound();
    const nextPin = !isPinned;
    setIsPinned(nextPin);
    setToastMessage(nextPin ? t('📌 Đã ghim mở Island') : t('Đã bỏ ghim'));
  };

  const handleToggleFloatingDesktop = async (e: React.MouseEvent) => {
    e.stopPropagation();
    playClickSound();
    const nextState = !isFloatingOnDesktop;
    try {
      await islandToggleFloating(nextState);
      setIsFloatingOnDesktop(nextState);
      playSuccessSound();
      setToastMessage(nextState ? t('🖥️ Đã ghim Desktop') : t('Đã ẩn Desktop'));
    } catch (err) {
      setToastMessage(t('Lỗi ghim desktop: {0}', String(err)));
    }
  };

  const handleOpenMainApp = async (e: React.MouseEvent) => {
    e.stopPropagation();
    playClickSound();
    try {
      await islandOpenMainApp();
      setToastMessage(t('Đã mở cửa sổ AuraDesk'));
    } catch {
      setToastMessage(t('Mở cửa sổ chính...'));
    }
  };

  const handleSyncWeather = async (e?: React.MouseEvent) => {
    e?.stopPropagation();
    playClickSound();
    setIsSyncRotating(true);
    setTimeout(() => setIsSyncRotating(false), 500);
    try {
      await syncNow();
      playSuccessSound();
      setToastMessage(t('Đã đồng bộ theme khí quyển!'));
    } catch {
      setToastMessage(t('Đang đồng bộ khí quyển...'));
    }
  };

  const handleUndo = async (e?: React.MouseEvent) => {
    e?.stopPropagation();
    playClickSound();
    try {
      await undoLastApply();
      playSuccessSound();
      setToastMessage(t('Đã hoàn tác (Undo) thành công!'));
    } catch (err) {
      setToastMessage(t('Lỗi hoàn tác: {0}', String(err)));
    }
  };

  const handleToggleMode = (e: React.MouseEvent) => {
    e.stopPropagation();
    playClickSound();
    const nextMode = mode === 'Light' ? 'Dark' : 'Light';
    void setMode(nextMode);
    setToastMessage(t('Đã chuyển sang chế độ {0}', nextMode === 'Dark' ? t('Tối') : t('Sáng')));
  };

  const handleToggleSound = (e: React.MouseEvent) => {
    e.stopPropagation();
    const nextVal = !soundActive;
    setSoundEnabled(nextVal);
    setSoundActive(nextVal);
    if (nextVal) playSuccessSound();
    setToastMessage(nextVal ? t('Bật âm thanh giao diện') : t('Tắt âm thanh giao diện'));
  };

  const compactWidth = isPomodoroRunning
    ? 276
    : shelfItems.length > 0
    ? 254
    : 236;

  return (
    <div
      className={
        isFloatingStandalone
          ? 'fixed top-1.5 left-0 right-0 flex justify-center select-none z-50 pointer-events-none'
          : 'relative flex items-center justify-center select-none pointer-events-none'
      }
    >
      <motion.div
        initial={false}
        animate={{
          width: isExpanded ? 418 : compactWidth,
          height: isExpanded ? 245 : 36,
          borderRadius: isExpanded ? 24 : 9999,
        }}
        transition={isExpanded ? expandSpring : collapseSpring}
        onMouseEnter={handleMouseEnter}
        onMouseLeave={handleMouseLeave}
        onClick={handlePillClick}
        onDragOver={(e) => {
          e.preventDefault();
          e.stopPropagation();
          if (!isExpanded) {
            void openIsland();
          }
          setWorkstationTab('dropshelf');
          setIsDraggingOver(true);
        }}
        className="pointer-events-auto relative cursor-pointer select-none overflow-hidden"
        style={{
          background:
            'linear-gradient(155deg, rgba(22, 26, 42, 0.78), rgba(10, 12, 20, 0.88))',
          backdropFilter: 'blur(24px) saturate(180%)',
          WebkitBackdropFilter: 'blur(24px) saturate(180%)',
          border: '1px solid rgba(255, 255, 255, 0.17)',
          boxShadow: isExpanded
            ? '0 22px 52px -10px rgba(0, 0, 0, 0.75), 0 0 0 1px rgba(255, 255, 255, 0.08), inset 0 1px 0 rgba(255, 255, 255, 0.18)'
            : '0 10px 28px -4px rgba(0, 0, 0, 0.65), 0 0 0 1px rgba(255, 255, 255, 0.08), inset 0 1px 0 rgba(255, 255, 255, 0.18)',
          transform: 'translateZ(0)',
          willChange: 'width, height, border-radius',
        }}
      >
        {/* Toast Alert bên trong Island - Click để đóng tức thì */}
        <AnimatePresence>
          {toastMessage && (
            <motion.div
              initial={{ opacity: 0, y: -4 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: -4 }}
              transition={{ duration: 0.12 }}
              onClick={(e) => {
                e.stopPropagation();
                setToastMessage(null);
              }}
              title={t('Click để tắt thông báo nhanh')}
              className="cursor-pointer absolute inset-x-0 top-0 z-40 flex h-full items-center justify-center bg-[#090a0f] px-4"
            >
              <div className="flex items-center gap-1.5 text-[11px] font-semibold text-emerald-300">
                <span className="flex h-3.5 w-3.5 items-center justify-center rounded-full bg-emerald-400/20 text-[9px]">
                  ✓
                </span>
                <span className="truncate">{toastMessage}</span>
              </div>
            </motion.div>
          )}
        </AnimatePresence>

        {/* 1. TRẠNG THÁI THU GỌN (COMPACT PILL - 36px) */}
        <div
          className="absolute inset-0 flex h-[36px] items-center justify-between px-3 text-xs select-none transition-all duration-150"
          style={{
            opacity: isExpanded ? 0 : 1,
            transform: isExpanded ? 'scale(0.94)' : 'scale(1)',
            pointerEvents: isExpanded ? 'none' : 'auto',
          }}
        >
          {/* Điểm 1: Đồng hồ thời gian thực HH:mm */}
          <div className="flex items-center gap-1.5 font-mono tabular-nums text-[12px] font-semibold text-white tracking-tight shrink-0">
            <span>{timeStr}</span>
            <span className="h-1.5 w-1.5 rounded-full bg-emerald-400 animate-pulse" />
          </div>

          {/* Pomodoro running indicator if active */}
          {isPomodoroRunning && (
            <div className="flex items-center gap-1 rounded-full bg-emerald-400/15 px-1.5 py-0.5 border border-emerald-400/20 text-[10px] font-mono font-bold text-emerald-300 shrink-0">
              <span>⏱️</span>
              <span>{Math.floor(timeLeft / 60)}:{(timeLeft % 60).toString().padStart(2, '0')}</span>
            </div>
          )}

          {/* Drop Shelf item count if has items */}
          {shelfItems.length > 0 && !isPomodoroRunning && (
            <div className="flex items-center gap-1 rounded-full bg-blue-400/15 px-1.5 py-0.5 border border-blue-400/20 text-[10px] font-semibold text-blue-300 shrink-0">
              <span>📥</span>
              <span>{shelfItems.length}</span>
            </div>
          )}

          <span className="text-white/20 text-[10px]">·</span>

          {/* Điểm 2: Thời tiết (23°) */}
          <div className="flex items-center gap-1 text-white/90 shrink-0">
            <WeatherIcon width={13} height={13} className="text-amber-400 shrink-0" />
            <span className="font-semibold text-white text-[12px] tabular-nums">
              {lastUpdated ? `${Math.round(temperatureC)}°` : '--°'}
            </span>
          </div>

          <span className="text-white/20 text-[10px]">·</span>

          {/* Điểm 3: Chỉ báo động bên phải (Equalizer nếu phát nhạc, hoặc Eye-Care/Mode badge) */}
          <div className="flex items-center gap-1.5 shrink-0">
            {isPlaying ? (
              <div
                className="flex items-center gap-1 rounded-full bg-white/[0.08] px-1.5 py-0.5 border border-white/[0.1]"
                title={
                  isGameMode
                    ? t('Game Mode đang đóng băng hiệu ứng sóng nhạc')
                    : t('Đang phát: {0}', media.title || t('Âm thanh'))
                }
              >
                <AudioVisualizer isPlaying={isVisualizerActive} barCount={4} size="sm" />
              </div>
            ) : (
              <div className="flex items-center gap-1.5">
                <span
                  className="h-2 w-2 rounded-full shrink-0 shadow-[0_0_6px_var(--accent)]"
                  style={{ backgroundColor: `rgb(${accent.r} ${accent.g} ${accent.b})` }}
                  title={`Accent: rgb(${accent.r}, ${accent.g}, ${accent.b})`}
                />
                <span className="text-[9px] font-bold uppercase tracking-wider text-emerald-400">
                  {isEyeCare ? 'Eye' : mode}
                </span>
              </div>
            )}
          </div>
        </div>

        {/* 2. TRẠNG THÁI MỞ RỘNG (EXPANDED ISLAND - INNER FIXED 394px) */}
        <div
          className="absolute top-0 left-1/2 -translate-x-1/2 w-[394px] p-2.5 space-y-2 select-none transition-all duration-200"
          style={{
            opacity: isExpanded ? 1 : 0,
            transform: isExpanded ? 'translateX(-50%) translateY(0)' : 'translateX(-50%) translateY(6px)',
            pointerEvents: isExpanded ? 'auto' : 'none',
          }}
          onClick={(e) => e.stopPropagation()}
        >
          {/* Header Row: Live clock, City/Weather, Action tools */}
          <div className="flex items-center justify-between border-b border-white/[0.08] pb-1.5 text-xs">
            <div className="flex items-center gap-2 min-w-0">
              <div className="flex items-center gap-1 font-mono font-bold text-white text-[11px] tabular-nums">
                <span>{timeStr}</span>
                <span className="h-1 w-1 rounded-full bg-emerald-400" />
              </div>
              <span className="text-white/20">·</span>
              <div className="flex items-center gap-1 text-white/80 text-[10px] truncate">
                <WeatherIcon width={12} height={12} className="text-amber-400 shrink-0" />
                <span className="font-semibold text-white tabular-nums">
                  {lastUpdated ? `${Math.round(temperatureC)}°C` : '--'}
                </span>
                <span className="text-white/40">
                  ({config?.city_name || t('Hà Nội')} · {WEATHER_LABEL[weatherState] || weatherState})
                </span>
              </div>
            </div>

            {/* Action Icons: Pin open, Desktop Pin, Sound, Main App, Collapse */}
            <div className="flex items-center gap-1 shrink-0">
              {/* Nút Ghim mở Island */}
              <motion.button
                whileTap={{ scale: 0.92 }}
                type="button"
                onClick={handleTogglePin}
                title={isPinned ? t('Đang ghim mở (Click để bỏ ghim)') : t('Ghim giữ luôn mở')}
                className={`flex h-6 w-6 items-center justify-center rounded-lg text-[10px] transition-colors ${
                  isPinned
                    ? 'bg-[var(--accent)] text-white shadow-sm'
                    : 'bg-white/[0.06] text-white/50 hover:bg-white/[0.12] hover:text-white'
                }`}
              >
                📌
              </motion.button>

              {/* Nút Ghim nổi Desktop */}
              <motion.button
                whileTap={{ scale: 0.92 }}
                type="button"
                onClick={handleToggleFloatingDesktop}
                title={
                  isFloatingOnDesktop
                    ? t('Đang ghim nổi ngoài Desktop (Click để tắt)')
                    : t('Ghim Island nổi ngoài Desktop')
                }
                className={`flex h-6 w-6 items-center justify-center rounded-lg text-[10px] transition-colors ${
                  isFloatingOnDesktop
                    ? 'bg-amber-400/25 text-amber-300 border border-amber-400/30'
                    : 'bg-white/[0.06] text-white/50 hover:bg-white/[0.12] hover:text-white'
                }`}
              >
                🖥️
              </motion.button>

              {/* Bật/Tắt âm thanh UI */}
              <motion.button
                whileTap={{ scale: 0.92 }}
                type="button"
                onClick={handleToggleSound}
                title={soundActive ? t('Tắt âm thanh UI') : t('Bật âm thanh UI')}
                className="flex h-6 w-6 items-center justify-center rounded-lg bg-white/[0.06] text-white/50 hover:bg-white/[0.12] hover:text-white text-[10px] transition-colors"
              >
                {soundActive ? '🔔' : '🔕'}
              </motion.button>

              {/* Mở cửa sổ chính nếu đang ở island desktop */}
              {isFloatingStandalone && (
                <motion.button
                  whileTap={{ scale: 0.92 }}
                  type="button"
                  onClick={handleOpenMainApp}
                  title={t('Mở cửa sổ chính AuraDesk')}
                  className="flex h-6 w-6 items-center justify-center rounded-lg bg-white/[0.06] text-white/60 hover:bg-white/[0.12] hover:text-white text-[10px] transition-colors"
                >
                  🪟
                </motion.button>
              )}

              {/* Thu gọn */}
              <motion.button
                whileTap={{ scale: 0.92 }}
                type="button"
                onClick={() => void closeIsland(true)}
                className="flex h-6 w-6 items-center justify-center rounded-full bg-white/10 text-white/60 hover:bg-white/20 hover:text-white text-[9px] transition-colors"
                title={t('Thu gọn')}
              >
                ▲
              </motion.button>
            </div>
          </div>

          {/* Workstation Mode Switcher Tabs */}
          <div className="flex items-center justify-between rounded-xl bg-white/[0.04] p-0.5 text-[10px] border border-white/[0.06]">
            {(
              [
                { id: 'media', label: 'Media', icon: '🎵' },
                { id: 'dropshelf', label: 'Drop Shelf', icon: '📥', count: shelfItems.length },
                { id: 'pomodoro', label: 'Pomodoro', icon: '⏱️', dot: isPomodoroRunning },
                { id: 'clipboard', label: 'Clipboard', icon: '📋', count: clipboardItems.length },
              ] as Array<{ id: WorkstationTab; label: string; icon: string; count?: number; dot?: boolean }>
            ).map((tab) => {
              const isTabActive = workstationTab === tab.id;
              return (
                <button
                  key={tab.id}
                  type="button"
                  onClick={() => {
                    playClickSound();
                    setWorkstationTab(tab.id);
                  }}
                  className={`flex flex-1 items-center justify-center gap-1 rounded-lg py-1 font-semibold transition-all ${
                    isTabActive
                      ? 'bg-white/15 text-white shadow-sm ring-1 ring-white/10'
                      : 'text-white/40 hover:text-white/70'
                  }`}
                >
                  <span className="text-[11px]">{tab.icon}</span>
                  <span className="truncate">{tab.label}</span>
                  {tab.count !== undefined && tab.count > 0 && (
                    <span className="rounded-full bg-emerald-400/20 text-emerald-300 px-1 py-0.5 text-[8px] font-bold">
                      {tab.count}
                    </span>
                  )}
                  {tab.dot && (
                    <span className="h-1.5 w-1.5 rounded-full bg-emerald-400 animate-pulse" />
                  )}
                </button>
              );
            })}
          </div>

          {/* Workstation Tab Content Display */}
          {workstationTab === 'dropshelf' && <DropShelfTab />}
          {workstationTab === 'pomodoro' && <PomodoroTab />}
          {workstationTab === 'clipboard' && <ClipboardTab />}

          {workstationTab === 'media' && (
            <>
              {/* Media Card: Micro-interactions với Sóng nhạc & Windows Media */}
              <div className="flex items-center justify-between gap-2 rounded-2xl border border-white/[0.08] bg-white/[0.03] px-2.5 py-1.5 shadow-inner">
                <div className="flex items-center gap-2 min-w-0 flex-1">
                  <div className="flex h-6 w-6 items-center justify-center rounded-lg bg-black/40 border border-white/10 shrink-0">
                    <AudioVisualizer isPlaying={isVisualizerActive} barCount={4} size="sm" />
                  </div>
                  <div className="min-w-0">
                    <div className="text-[10px] font-bold text-white truncate max-w-[145px]">
                      {media.title || 'Windows Media Player'}
                    </div>
                    <div className="text-[9px] text-white/40 truncate max-w-[130px]">
                      {media.artist || (isPlaying ? t('Đang phát...') : t('Đã tạm dừng'))}
                    </div>
                  </div>
                </div>

                {/* Media controls buttons */}
                <div className="flex items-center gap-1 shrink-0">
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      prev();
                    }}
                    title={t('Bài trước')}
                    className="flex h-5 w-5 items-center justify-center rounded-md bg-white/[0.06] text-white/60 hover:bg-white/[0.14] hover:text-white text-[9px]"
                  >
                    ⏮
                  </motion.button>
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      playPause();
                    }}
                    title={isPlaying ? t('Tạm dừng') : t('Phát')}
                    className="flex h-5 w-6 items-center justify-center rounded-md bg-[var(--accent)] text-white font-bold hover:brightness-110 text-[9px] shadow-sm"
                  >
                    {isPlaying ? '⏸' : '▶'}
                  </motion.button>
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      next();
                    }}
                    title={t('Bài tiếp')}
                    className="flex h-5 w-5 items-center justify-center rounded-md bg-white/[0.06] text-white/60 hover:bg-white/[0.14] hover:text-white text-[9px]"
                  >
                    ⏭
                  </motion.button>
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      volumeDown();
                    }}
                    title={t('Giảm âm lượng')}
                    className="flex h-5 w-[18px] items-center justify-center rounded-md bg-white/[0.06] text-white/50 hover:bg-white/[0.14] text-[9px]"
                  >
                    🔉
                  </motion.button>
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      volumeMute();
                    }}
                    title={t('Tắt/Mở âm lượng')}
                    className="flex h-5 w-[18px] items-center justify-center rounded-md bg-white/[0.06] text-white/50 hover:bg-white/[0.14] text-[9px]"
                  >
                    🔇
                  </motion.button>
                  <motion.button
                    whileTap={{ scale: 0.9 }}
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      volumeUp();
                    }}
                    title={t('Tăng âm lượng')}
                    className="flex h-5 w-[18px] items-center justify-center rounded-md bg-white/[0.06] text-white/50 hover:bg-white/[0.14] text-[9px]"
                  >
                    🔊
                  </motion.button>
                </div>
              </div>

              {/* Quick Action Pills Row */}
              <div className="flex items-center gap-1.5 text-[10px]">
                {/* Nút Đồng bộ thời tiết với hiệu ứng quay spin */}
                <motion.button
                  whileTap={{ scale: 0.92 }}
                  type="button"
                  onClick={handleSyncWeather}
                  disabled={isApplying}
                  className="flex-1 flex items-center justify-center gap-1 rounded-xl bg-white/[0.08] py-1 font-semibold text-white hover:bg-white/[0.15] transition-colors disabled:opacity-50"
                >
                  <IconRefresh
                    width={10}
                    height={10}
                    className={`transition-transform duration-500 ${
                      isApplying ? 'animate-spin' : isSyncRotating ? 'rotate-180' : ''
                    }`}
                  />
                  <span>{isApplying ? t('Đang sync...') : t('Đồng bộ')}</span>
                </motion.button>

                {/* Chế độ Sáng/Tối */}
                <motion.button
                  whileTap={{ scale: 0.92 }}
                  type="button"
                  onClick={handleToggleMode}
                  className="flex-1 flex items-center justify-center gap-1 rounded-xl bg-white/[0.08] py-1 font-semibold text-white/90 hover:bg-white/[0.15] transition-colors"
                >
                  <span>{mode === 'Dark' ? t('🌙 Tối') : t('☀️ Sáng')}</span>
                </motion.button>

                {/* Nút Undo hoặc Khôi phục */}
                {hasUndo ? (
                  <motion.button
                    whileTap={{ scale: 0.92 }}
                    type="button"
                    onClick={handleUndo}
                    className="flex-1 flex items-center justify-center gap-1 rounded-xl border border-amber-400/30 bg-amber-400/10 py-1 font-bold text-amber-200 hover:bg-amber-400/20 transition-colors"
                  >
                    <span>↩ Undo</span>
                  </motion.button>
                ) : (
                  <div className="flex-1 flex items-center justify-center gap-1 rounded-xl bg-white/[0.04] py-1 text-emerald-400/80 font-medium">
                    <span>✓ Eye-Care</span>
                  </div>
                )}
              </div>
            </>
          )}

          {/* Quick Navigation Dots */}
          {onNavigate && (
            <div className="flex items-center justify-around border-t border-white/[0.06] pt-1 text-[9px] text-white/40">
              {NAV_ITEMS.map((item) => {
                const Icon = item.icon;
                const isActive = activeTab === item.id;
                return (
                  <motion.button
                    key={item.id}
                    whileTap={{ scale: 0.92 }}
                    type="button"
                    onClick={() => {
                      playClickSound();
                      onNavigate(item.id);
                      void closeIsland(true);
                    }}
                    className={`flex items-center gap-1 rounded-lg px-2 py-0.5 transition-colors ${
                      isActive
                        ? 'bg-white/15 text-white font-bold'
                        : 'hover:text-white hover:bg-white/[0.05]'
                    }`}
                  >
                    <Icon width={10} height={10} />
                    <span>{item.label}</span>
                  </motion.button>
                );
              })}
            </div>
          )}
        </div>
      </motion.div>
    </div>
  );
}
