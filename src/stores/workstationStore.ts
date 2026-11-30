import { create } from 'zustand';
import { invoke } from '@/lib/invoke';
import { ambientEngine } from '@/lib/ambientAudio';
import type { AmbientSoundType } from '@/lib/ambientAudio';
import { isTauri } from '@/lib/env';

export interface DropShelfItem {
  id: string;
  name: string;
  size?: number;
  type: string;
  path?: string;
  content?: string;
  timestamp: number;
}

export interface ClipboardItem {
  id: string;
  content: string;
  content_type: 'text' | 'color' | 'url' | 'code' | string;
  preview: string;
  timestamp: number;
}

export type PomodoroMode = 'focus' | 'short_break' | 'long_break';

const POMODORO_DURATIONS: Record<PomodoroMode, number> = {
  focus: 25 * 60,
  short_break: 5 * 60,
  long_break: 15 * 60,
};

export type WorkstationTab = 'media' | 'dropshelf' | 'pomodoro' | 'clipboard';

interface WorkstationState {
  // Navigation
  activeTab: WorkstationTab;
  setActiveTab: (tab: WorkstationTab) => void;

  // Drop Shelf
  shelfItems: DropShelfItem[];
  isDraggingOver: boolean;
  setIsDraggingOver: (dragging: boolean) => void;
  addShelfItem: (item: Omit<DropShelfItem, 'id' | 'timestamp'>) => void;
  removeShelfItem: (id: string) => void;
  clearShelf: () => void;
  openFileInExplorer: (path?: string) => Promise<void>;
  revealFileInExplorer: (path?: string) => Promise<void>;

  // Pomodoro
  pomodoroMode: PomodoroMode;
  timeLeft: number;
  isPomodoroRunning: boolean;
  sessionsCompleted: number;
  focusModeEnabled: boolean;
  setFocusModeEnabled: (enabled: boolean) => void;
  setPomodoroMode: (mode: PomodoroMode) => void;
  startPomodoro: () => void;
  pausePomodoro: () => void;
  resetPomodoro: () => void;
  tickPomodoro: () => void;

  // Ambient Sounds
  ambientSounds: Record<AmbientSoundType, { active: boolean; volume: number }>;
  toggleAmbientSound: (type: AmbientSoundType) => void;
  setAmbientVolume: (type: AmbientSoundType, volume: number) => void;
  stopAllAmbientSounds: () => void;

  // Clipboard
  clipboardItems: ClipboardItem[];
  loadClipboardHistory: () => Promise<void>;
  pushClipboardContent: (content: string) => Promise<void>;
  clearClipboardHistory: () => Promise<void>;
  pasteClipboardItem: (item: ClipboardItem) => Promise<void>;
}

let pomodoroTimerId: ReturnType<typeof setInterval> | null = null;
let pomodoroCompletionId: ReturnType<typeof setTimeout> | null = null;
let pomodoroDeadline: number | null = null;

function stopPomodoroTimers() {
  if (pomodoroTimerId !== null) {
    clearInterval(pomodoroTimerId);
    pomodoroTimerId = null;
  }
  if (pomodoroCompletionId !== null) {
    clearTimeout(pomodoroCompletionId);
    pomodoroCompletionId = null;
  }
  pomodoroDeadline = null;
}

export const useWorkstationStore = create<WorkstationState>((set, get) => ({
  activeTab: 'media',
  setActiveTab: (tab) => set({ activeTab: tab }),

  // Drop Shelf
  shelfItems: [],
  isDraggingOver: false,
  setIsDraggingOver: (isDraggingOver) => set({ isDraggingOver }),
  addShelfItem: (item) => {
    const newItem: DropShelfItem = {
      ...item,
      id: `shelf_${Date.now()}_${Math.random().toString(36).substring(2, 7)}`,
      timestamp: Date.now(),
    };
    set((state) => ({
      shelfItems: [newItem, ...state.shelfItems],
      activeTab: 'dropshelf',
    }));
  },
  removeShelfItem: (id) =>
    set((state) => ({
      shelfItems: state.shelfItems.filter((i) => i.id !== id),
    })),
  clearShelf: () => set({ shelfItems: [] }),

  openFileInExplorer: async (path) => {
    if (!path || !isTauri) return;
    try {
      await invoke('workstation_open_file', { path });
    } catch (e) {
      console.warn('Cannot open file', e);
    }
  },

  revealFileInExplorer: async (path) => {
    if (!path || !isTauri) return;
    try {
      await invoke('workstation_reveal_in_explorer', { path });
    } catch (e) {
      console.warn('Cannot reveal file', e);
    }
  },

  // Pomodoro
  pomodoroMode: 'focus',
  timeLeft: POMODORO_DURATIONS.focus,
  isPomodoroRunning: false,
  sessionsCompleted: 0,
  focusModeEnabled: true,

  setFocusModeEnabled: (enabled) => set({ focusModeEnabled: enabled }),

  setPomodoroMode: (mode) => {
    stopPomodoroTimers();
    if (isTauri) {
      void invoke('workstation_set_focus_mode', { enabled: false }).catch(console.warn);
    }
    set({
      pomodoroMode: mode,
      timeLeft: POMODORO_DURATIONS[mode],
      isPomodoroRunning: false,
    });
  },

  startPomodoro: () => {
    const { focusModeEnabled, timeLeft, isPomodoroRunning } = get();
    if (isPomodoroRunning) return;
    if (focusModeEnabled && isTauri) {
      void invoke('workstation_set_focus_mode', { enabled: true }).catch(console.warn);
    }
    stopPomodoroTimers();
    const duration = timeLeft * 1000;
    pomodoroDeadline = performance.now() + duration;
    set({ isPomodoroRunning: true });
    // A hidden WebView can throttle display ticks, so use a deadline and a
    // separate completion callback for each Pomodoro session.
    const tick = () => get().tickPomodoro();
    pomodoroTimerId = setInterval(tick, 1000);
    pomodoroCompletionId = setTimeout(tick, duration);
  },

  pausePomodoro: () => {
    const timeLeft = pomodoroDeadline === null
      ? get().timeLeft
      : Math.ceil((pomodoroDeadline - performance.now()) / 1000);
    if (timeLeft <= 0 && get().isPomodoroRunning) {
      get().tickPomodoro();
      return;
    }
    stopPomodoroTimers();
    if (isTauri) {
      void invoke('workstation_set_focus_mode', { enabled: false }).catch(console.warn);
    }
    set({ isPomodoroRunning: false, timeLeft });
  },

  resetPomodoro: () => {
    stopPomodoroTimers();
    if (isTauri) {
      void invoke('workstation_set_focus_mode', { enabled: false }).catch(console.warn);
    }
    set((state) => ({
      timeLeft: POMODORO_DURATIONS[state.pomodoroMode],
      isPomodoroRunning: false,
    }));
  },

  tickPomodoro: () => {
    const { timeLeft, isPomodoroRunning, pomodoroMode, sessionsCompleted } = get();
    if (!isPomodoroRunning || pomodoroDeadline === null) {
      stopPomodoroTimers();
      return;
    }

    const remaining = Math.ceil((pomodoroDeadline - performance.now()) / 1000);
    if (remaining <= 0) {
      stopPomodoroTimers();
      if (isTauri) {
        void invoke('workstation_set_focus_mode', { enabled: false }).catch(console.warn);
      }
      // Finished session
      if (pomodoroMode === 'focus') {
        const nextSessions = sessionsCompleted + 1;
        const nextMode = nextSessions % 4 === 0 ? 'long_break' : 'short_break';
        set({
          sessionsCompleted: nextSessions,
          pomodoroMode: nextMode,
          timeLeft: POMODORO_DURATIONS[nextMode],
          isPomodoroRunning: false,
        });
      } else {
        set({
          pomodoroMode: 'focus',
          timeLeft: POMODORO_DURATIONS.focus,
          isPomodoroRunning: false,
        });
      }
    } else if (remaining !== timeLeft) {
      set({ timeLeft: remaining });
    }
  },

  // Ambient Sounds
  ambientSounds: {
    rain: { active: false, volume: 0.6 },
    fire: { active: false, volume: 0.4 },
    wind: { active: false, volume: 0.5 },
    keyboard: { active: false, volume: 0.5 },
  },

  toggleAmbientSound: (type) => {
    const { ambientSounds } = get();
    const current = ambientSounds[type];
    const nextActive = !current.active;

    ambientEngine.setSoundActive(type, nextActive);
    set({
      ambientSounds: {
        ...ambientSounds,
        [type]: { ...current, active: nextActive },
      },
    });
  },

  setAmbientVolume: (type, volume) => {
    const { ambientSounds } = get();
    ambientEngine.setVolume(type, volume);
    set({
      ambientSounds: {
        ...ambientSounds,
        [type]: { ...ambientSounds[type], volume },
      },
    });
  },

  stopAllAmbientSounds: () => {
    ambientEngine.stopAll();
    set((state) => ({
      ambientSounds: {
        rain: { ...state.ambientSounds.rain, active: false },
        fire: { ...state.ambientSounds.fire, active: false },
        wind: { ...state.ambientSounds.wind, active: false },
        keyboard: { ...state.ambientSounds.keyboard, active: false },
      },
    }));
  },

  // Clipboard
  clipboardItems: [],

  loadClipboardHistory: async () => {
    if (isTauri) {
      try {
        const items = await invoke<ClipboardItem[]>('workstation_clipboard_get_history');
        set({ clipboardItems: items });
      } catch (e) {
        console.warn('Failed to load clipboard history', e);
      }
    }
  },

  pushClipboardContent: async (content) => {
    if (!content.trim()) return;
    if (isTauri) {
      try {
        const updated = await invoke<ClipboardItem[]>('workstation_clipboard_push', { content });
        set({ clipboardItems: updated });
      } catch (e) {
        console.warn('Failed to push clipboard content', e);
      }
    } else {
      // Browser fallback in memory
      const newItem: ClipboardItem = {
        id: `clip_${Date.now()}`,
        content,
        content_type: content.startsWith('#') ? 'color' : 'text',
        preview: content.length > 50 ? `${content.substring(0, 50)}...` : content,
        timestamp: Math.floor(Date.now() / 1000),
      };
      set((state) => ({
        clipboardItems: [newItem, ...state.clipboardItems.filter((i) => i.content !== content)].slice(0, 15),
      }));
    }
  },

  clearClipboardHistory: async () => {
    if (isTauri) {
      try {
        await invoke('workstation_clipboard_clear');
      } catch (e) {
        console.warn('Failed to clear clipboard history', e);
      }
    }
    set({ clipboardItems: [] });
  },

  pasteClipboardItem: async (item) => {
    try {
      if (typeof navigator !== 'undefined' && navigator.clipboard) {
        await navigator.clipboard.writeText(item.content);
      }
      if (isTauri) {
        await invoke('workstation_simulate_paste');
      }
    } catch (e) {
      console.warn('Failed to paste clipboard item', e);
    }
  },
}));
