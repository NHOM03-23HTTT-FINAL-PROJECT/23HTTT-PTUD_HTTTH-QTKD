import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ROUTES } from '@/constants/routes';
import '@/features/customers/pages/CustomerRecords.css';

const tabs = [
  { id: 'all', label: 'Tất cả hồ sơ', to: ROUTES.contracts },
  { id: 'expiring', label: 'Sắp hết hạn (30 ngày)', to: ROUTES.contracts + '?status=expiring' },
  { id: 'revision', label: 'Cần chỉnh sửa', to: ROUTES.contractRevision, tone: 'warning' },
  { id: 'exits', label: 'Hủy / chấm dứt', to: ROUTES.contractExits, tone: 'danger' },
] as const;

type Tab = typeof tabs[number]['id'];

export function ContractWorkspaceTabs({ active, showExpiring = true, onNavigate }: {
  active?: Tab;
  showExpiring?: boolean;
  onNavigate?: (to: string) => void;
}) {
  const { user, can } = useAuth();
  const sales = user?.departmentInfo.workspace === 'kinh-doanh';
  if (!can('contracts.view') || (!sales && active && active !== 'all' && active !== 'expiring')) return null;

  return <nav className="profile-tabs contract-workspace-tabs" aria-label="Các mục hợp đồng">
    {tabs.filter(tab => tab.id === 'all' || (tab.id === 'expiring' ? showExpiring : sales && can('contracts.create'))).map(tab => (
      <Link key={tab.id} to={tab.to} onClick={event => {
        if (!onNavigate || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (active !== tab.id) onNavigate(tab.to);
      }} aria-current={active === tab.id ? 'page' : undefined}
        className={active === tab.id ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
        data-tone={'tone' in tab ? tab.tone : undefined}>{tab.label}</Link>
    ))}
  </nav>;
}
