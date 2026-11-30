import { useEffect, useRef } from 'react';
import type { ReactNode } from 'react';
import { motion } from 'framer-motion';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

interface DialogProps {
  /** id của tiêu đề bên trong hộp thoại (aria-labelledby). */
  labelledBy: string;
  /** Gọi khi người dùng nhấn Esc hoặc bấm ra ngoài; bỏ qua khi `dismissible = false`. */
  onClose: () => void;
  dismissible?: boolean;
  /** Bấm vào nền tối có đóng hộp thoại không (mặc định: không, tránh mất thao tác dở dang). */
  closeOnBackdrop?: boolean;
  className?: string;
  children: ReactNode;
}

/**
 * Hộp thoại modal dùng chung: giữ focus trong hộp (Tab/Shift+Tab), Esc để đóng,
 * trả focus về phần tử đã mở hộp thoại khi đóng. Phần tử có `data-autofocus` được focus đầu tiên.
 * Không dùng portal để kế thừa biến CSS (--accent) của `.aura-shell`.
 */
export function Dialog({
  labelledBy,
  onClose,
  dismissible = true,
  closeOnBackdrop = false,
  className = '',
  children,
}: DialogProps) {
  const panelRef = useRef<HTMLDivElement>(null);
  const onCloseRef = useRef(onClose);
  onCloseRef.current = onClose;
  const dismissibleRef = useRef(dismissible);
  dismissibleRef.current = dismissible;

  useEffect(() => {
    const previouslyFocused = document.activeElement as HTMLElement | null;
    const panel = panelRef.current;
    const initial =
      panel?.querySelector<HTMLElement>('[data-autofocus]') ??
      panel?.querySelector<HTMLElement>(FOCUSABLE) ??
      panel;
    initial?.focus();

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        if (dismissibleRef.current) {
          e.stopPropagation();
          onCloseRef.current();
        }
        return;
      }
      if (e.key !== 'Tab' || !panelRef.current) return;
      const focusables = Array.from(panelRef.current.querySelectorAll<HTMLElement>(FOCUSABLE)).filter(
        (el) => el.offsetParent !== null
      );
      if (focusables.length === 0) {
        e.preventDefault();
        return;
      }
      const first = focusables[0];
      const last = focusables[focusables.length - 1];
      const active = document.activeElement;
      if (e.shiftKey && (active === first || !panelRef.current.contains(active))) {
        e.preventDefault();
        last.focus();
      } else if (!e.shiftKey && active === last) {
        e.preventDefault();
        first.focus();
      }
    };

    document.addEventListener('keydown', handleKeyDown, true);
    return () => {
      document.removeEventListener('keydown', handleKeyDown, true);
      previouslyFocused?.focus?.({ preventScroll: true });
    };
  }, []);

  return (
    <div
      className="fixed inset-0 z-[60] flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm"
      onMouseDown={(e) => {
        if (closeOnBackdrop && dismissible && e.target === e.currentTarget) onClose();
      }}
    >
      <motion.div
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={labelledBy}
        tabIndex={-1}
        initial={{ opacity: 0, scale: 0.96, y: 8 }}
        animate={{ opacity: 1, scale: 1, y: 0 }}
        transition={{ duration: 0.2, ease: 'easeOut' }}
        className={`relative w-full rounded-2xl border border-white/10 bg-[#0c0d14] shadow-2xl focus:outline-none ${className}`}
      >
        {children}
      </motion.div>
    </div>
  );
}
