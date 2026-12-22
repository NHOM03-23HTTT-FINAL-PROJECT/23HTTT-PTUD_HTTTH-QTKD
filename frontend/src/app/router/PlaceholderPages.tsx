import type { ReactNode } from 'react';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import './PlaceholderPages.css';

type PlaceholderLayoutProps = {
  eyebrow: string;
  title: string;
  subtitle?: string;
  children: ReactNode;
};

function PlaceholderLayout({ eyebrow, title, subtitle, children }: PlaceholderLayoutProps) {
  return (
    <div className="placeholder-page">
      <p className="placeholder-page__eyebrow">{eyebrow}</p>
      <h1 className="placeholder-page__title">{title}</h1>
      {subtitle && <p className="placeholder-page__subtitle">{subtitle}</p>}
      {children}
      <div>
        <ButtonLink to={ROUTES.dashboard} variant="secondary">
          Về bảng điều khiển
        </ButtonLink>
      </div>
    </div>
  );
}

export function NotFoundPage() {
  return (
    <PlaceholderLayout eyebrow="404" title="Không tìm thấy trang">
      <Alert tone="warning" title="Đường dẫn không tồn tại">
        Kiểm tra lại đường dẫn hoặc quay về bảng điều khiển.
      </Alert>
    </PlaceholderLayout>
  );
}
