import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';

export function EntryTabs({ sources }: { sources: boolean }) {
  return <nav className="out-actions" aria-label="Nguồn ghi nhận">
    <ButtonLink to={ROUTES.outputCreate} variant={sources ? 'secondary' : 'primary'}>Chứng từ vận hành</ButtonLink>
    <ButtonLink to={ROUTES.outputSources} variant={sources ? 'primary' : 'secondary'}>Dữ liệu khu vực đã xác nhận</ButtonLink>
  </nav>;
}
