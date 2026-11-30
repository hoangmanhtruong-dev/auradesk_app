import { IconCloudSun, IconGrid, IconMonitor, IconPalette, IconShield, IconSparkles, IconClock } from '@/components/common/Icons';
import { t } from '@/i18n';

export type NavId = 'overview' | 'appearance' | 'atmosphere' | 'library' | 'widgets' | 'automation' | 'license';

export const NAV_ITEMS = [
  { id: 'overview', label: t('Desktop của tôi'), icon: IconMonitor },
  { id: 'library', label: t('Thư viện'), icon: IconSparkles },
  { id: 'widgets', label: t('Widget'), icon: IconGrid },
  { id: 'appearance', label: t('Giao diện'), icon: IconPalette },
  { id: 'automation', label: t('Tự động hóa'), icon: IconClock },
  { id: 'atmosphere', label: t('Thời tiết'), icon: IconCloudSun },
  { id: 'license', label: t('Cài đặt'), icon: IconShield },
] as const;

interface SidebarProps {
  active: NavId;
  onNavigate: (id: NavId) => void;
  appearance: string;
  onAppearanceChange: (appearance: 'light' | 'dark') => void;
}

export function Sidebar({ active, onNavigate, appearance, onAppearanceChange }: SidebarProps) {
  return (
    <aside className="aura-sidebar aura-glass">
      <div className="aura-brand">
        <span className="aura-mark"><IconSparkles width={21} height={21} /></span>
        <span>AuraDesk</span>
      </div>
      <nav aria-label={t('Điều hướng chính')} className="aura-navigation">
        {NAV_ITEMS.map(({ id, label, icon: Icon }) => (
          <button
            key={id}
            type="button"
            aria-current={active === id ? 'page' : undefined}
            onClick={() => onNavigate(id)}
          >
            <Icon />
            <span>{label}</span>
          </button>
        ))}
      </nav>
      <div className="aura-appearance-switch" role="group" aria-label={t('Giao diện ứng dụng')}>
        <button type="button" aria-pressed={appearance === 'light'} onClick={() => onAppearanceChange('light')}>{t('Sáng')}</button>
        <button type="button" aria-pressed={appearance === 'dark'} onClick={() => onAppearanceChange('dark')}>{t('Tối')}</button>
      </div>
    </aside>
  );
}
