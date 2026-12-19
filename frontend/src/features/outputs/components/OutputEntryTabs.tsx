import { Link } from 'react-router-dom';
import { ROUTES } from '@/constants/routes';
import '@/features/customers/pages/CustomerRecords.css';

export function EntryTabs({ sources }: { sources: boolean }) {
  const tab = (active: boolean) => ({
    className: active ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab',
    'aria-current': active ? 'page' as const : undefined,
  });
  return <nav className="profile-tabs" aria-label="Nguồn ghi nhận">
    <Link to={ROUTES.outputCreate} {...tab(!sources)}>Chứng từ vận hành</Link>
    <Link to={ROUTES.outputSources} {...tab(sources)}>Dữ liệu khu vực đã xác nhận</Link>
  </nav>;
}
