import type { ReactNode } from 'react';

interface CardProps {
  title?: string;
  subtitle?: string;
  icon?: ReactNode;
  action?: ReactNode;
  children: ReactNode;
  className?: string;
  bodyClassName?: string;
}

export function Card({
  title,
  subtitle,
  icon,
  action,
  children,
  className = '',
  bodyClassName = '',
}: CardProps) {
  return (
    <section
      className={`aura-card group relative overflow-hidden rounded-[22px] border border-white/[0.10] bg-[#12131b]/80 p-4 shadow-[inset_0_1px_0_rgba(255,255,255,0.06)] backdrop-blur-xl sm:p-5 ${className}`}
    >
      {/* iOS Ambient Top Highlight */}
      <div className="pointer-events-none absolute inset-x-0 top-0 h-px bg-gradient-to-r from-transparent via-white/20 to-transparent opacity-60 transition-opacity duration-300 group-hover:opacity-100" />
      
      {(title || action) && (
        <div className="mb-4 flex items-start justify-between gap-3">
          <div className="flex min-w-0 items-center gap-3.5">
            {icon && (
              <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-2xl border border-white/[0.09] bg-white/[0.05] text-white/80 shadow-inner backdrop-blur-md">
                {icon}
              </div>
            )}
            <div className="min-w-0">
              {title && (
                <h2 className="text-[15px] font-semibold tracking-tight text-white">
                  {title}
                </h2>
              )}
              {subtitle && (
                <p className="mt-0.5 text-xs text-white/60">
                  {subtitle}
                </p>
              )}
            </div>
          </div>
          {action && <div className="shrink-0">{action}</div>}
        </div>
      )}
      <div className={bodyClassName}>{children}</div>
    </section>
  );
}
