import { create } from 'zustand';

export type ToastKind = 'success' | 'error' | 'info';

export interface ToastAction {
  label: string;
  run: () => void | Promise<unknown>;
}

export interface Toast {
  id: number;
  kind: ToastKind;
  message: string;
  action?: ToastAction;
  /** ms; 0 = giữ đến khi người dùng đóng. */
  duration: number;
}

interface ToastState {
  toasts: Toast[];
  push: (toast: Omit<Toast, 'id' | 'duration'> & { duration?: number }) => number;
  dismiss: (id: number) => void;
}

const MAX_VISIBLE = 4;
let nextId = 1;

export const useToastStore = create<ToastState>((set) => ({
  toasts: [],
  push: (toast) => {
    const id = nextId++;
    const duration = toast.duration ?? (toast.kind === 'error' ? 7000 : toast.action ? 6000 : 4000);
    set((s) => ({ toasts: [...s.toasts, { ...toast, id, duration }].slice(-MAX_VISIBLE) }));
    return id;
  },
  dismiss: (id) => set((s) => ({ toasts: s.toasts.filter((t) => t.id !== id) })),
}));

/** API gọn để dùng ngoài React (store, handler sự kiện). */
export const toast = {
  success: (message: string, action?: ToastAction) =>
    useToastStore.getState().push({ kind: 'success', message, action }),
  error: (message: string, action?: ToastAction) =>
    useToastStore.getState().push({ kind: 'error', message, action }),
  info: (message: string, action?: ToastAction) =>
    useToastStore.getState().push({ kind: 'info', message, action }),
};
