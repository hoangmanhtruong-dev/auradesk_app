import type { ButtonHTMLAttributes, ReactNode } from 'react';

type Variant = 'primary' | 'secondary' | 'ghost' | 'danger';
type Size = 'sm' | 'md';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
  size?: Size;
  icon?: ReactNode;
}

const variantClass: Record<Variant, string> = {
  primary:
    'bg-[var(--accent)] text-white shadow-[0_8px_24px_-8px_var(--accent)] hover:brightness-110 active:brightness-95',
  secondary:
    'border border-white/10 bg-white/[0.05] text-white/80 hover:bg-white/[0.09] hover:text-white',
  ghost: 'text-white/55 hover:bg-white/[0.06] hover:text-white',
  danger:
    'border border-red-500/25 bg-red-500/10 text-red-300 hover:bg-red-500/20 hover:text-red-200',
};

const sizeClass: Record<Size, string> = {
  sm: 'h-8 gap-1.5 px-3 text-xs',
  md: 'h-10 gap-2 px-4 text-sm',
};

export function Button({
  variant = 'secondary',
  size = 'md',
  icon,
  className = '',
  children,
  disabled,
  ...props
}: ButtonProps) {
  return (
    <button
      className={`inline-flex items-center justify-center rounded-xl font-medium transition-all duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/25 disabled:cursor-not-allowed disabled:opacity-45 ${variantClass[variant]} ${sizeClass[size]} ${className}`}
      disabled={disabled}
      {...props}
    >
      {icon}
      {children}
    </button>
  );
}