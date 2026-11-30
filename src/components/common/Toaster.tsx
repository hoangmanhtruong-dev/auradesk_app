import { useEffect } from 'react';
import { AnimatePresence, motion } from 'framer-motion';
import { IconAlertTriangle, IconCheck, IconSparkles } from '@/components/common/Icons';
import { useToastStore, type Toast } from '@/stores/toastStore';
import { t } from '@/i18n';

const KIND_STYLE: Record<Toast['kind'], { icon: typeof IconCheck; tone: string }> = {
  success: { icon: IconCheck, tone: 'text-emerald-300' },
  error: { icon: IconAlertTriangle, tone: 'text-rose-300' },
  info: { icon: IconSparkles, tone: 'text-[var(--accent)]' },
};

export function Toaster() {
  const toasts = useToastStore((s) => s.toasts);

  return (
    <div
      aria-live="polite"
      aria-relevant="additions"
      className="pointer-events-none fixed bottom-5 right-5 z-[70] flex w-[min(360px,calc(100vw-40px))] flex-col gap-2"
    >
      <AnimatePresence initial={false}>
        {toasts.map((t) => (
          <ToastItem key={t.id} toast={t} />
        ))}
      </AnimatePresence>
    </div>
  );
}

function ToastItem({ toast }: { toast: Toast }) {
  const dismiss = useToastStore((s) => s.dismiss);
  const { icon: Icon, tone } = KIND_STYLE[toast.kind];

  useEffect(() => {
    if (toast.duration <= 0) return;
    const timer = window.setTimeout(() => dismiss(toast.id), toast.duration);
    return () => window.clearTimeout(timer);
  }, [toast.id, toast.duration, dismiss]);

  return (
    <motion.div
      layout
      role={toast.kind === 'error' ? 'alert' : 'status'}
      initial={{ opacity: 0, y: 12, scale: 0.98 }}
      animate={{ opacity: 1, y: 0, scale: 1 }}
      exit={{ opacity: 0, x: 24, transition: { duration: 0.15 } }}
      transition={{ duration: 0.2, ease: 'easeOut' }}
      className="pointer-events-auto flex items-start gap-3 rounded-xl border border-white/10 bg-[#11131d]/95 px-3.5 py-3 text-[12px] leading-[18px] text-white/85 shadow-xl backdrop-blur-xl"
    >
      <Icon width={16} height={16} className={`mt-px shrink-0 ${tone}`} />
      <span className="min-w-0 flex-1 break-words">{toast.message}</span>
      {toast.action && (
        <button
          type="button"
          onClick={() => {
            dismiss(toast.id);
            void toast.action?.run();
          }}
          className="shrink-0 rounded-md px-2 py-0.5 text-[11px] font-semibold text-[var(--accent)] transition hover:bg-white/10"
        >
          {toast.action.label}
        </button>
      )}
      <button
        type="button"
        aria-label={t('Đóng thông báo')}
        onClick={() => dismiss(toast.id)}
        className="shrink-0 rounded-md px-1 text-white/40 transition hover:bg-white/10 hover:text-white"
      >
        ✕
      </button>
    </motion.div>
  );
}
