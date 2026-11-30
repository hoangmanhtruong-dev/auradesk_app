import { DynamicIsland } from '@/components/layout/DynamicIsland';
import { isTauri } from '@/lib/env';
import type { NavId } from '@/components/layout/Sidebar';
import { t } from '@/i18n';

interface TopBarProps {
  activeTab: NavId;
  onNavigate: (id: NavId) => void;
}

export function TopBar({ activeTab, onNavigate }: TopBarProps) {
  return (
    <header className="aura-toolbar">
      <DynamicIsland activeTab={activeTab} onNavigate={onNavigate} />
      {!isTauri && <span className="aura-preview-label">{t('Xem trước web')}</span>}
    </header>
  );
}
