import type { ReactNode } from 'react';
import { Icon } from '@/components/icon/Icon';
import './AuthLayout.css';

/** Khung các màn xác thực: thanh tiêu đề, hộp biểu mẫu ở giữa, chân trang. */
export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <div className="auth-layout" data-ui-theme="contract">
      <header className="auth-header">
        <div className="auth-header__brand">
          <span className="auth-header__mark">
            <Icon name="layers" />
          </span>
          ABC Logistics
        </div>
        <p className="auth-header__system">Hệ thống quản trị kinh doanh</p>
      </header>
      <main className="auth-panel">
        <div className="auth-card">{children}</div>
      </main>
      <footer className="auth-footer">
        <span>Phiên bản 1.0</span>
        <span>Tài khoản do Quản trị hệ thống cấp</span>
      </footer>
    </div>
  );
}
