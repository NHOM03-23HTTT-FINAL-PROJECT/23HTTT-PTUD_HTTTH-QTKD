import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { ACCOUNT_NAV } from '@/constants/navigation';
import { formatDateTime } from '@/utils/format';
import { PanelCard } from './DashboardCards';
import { PriceTasksCard } from './PriceTasksCard';

export function AccountingWorkspace({ user }: { user: CurrentUser }) {
  const fields = [
    { label: 'Họ tên', value: user.fullName },
    { label: 'Tài khoản', value: user.username },
    { label: 'Phòng ban', value: user.departmentInfo.name },
    { label: 'Vai trò', value: user.primaryRole.name },
    { label: 'Đăng nhập gần nhất', value: formatDateTime(user.signedInAt) },
  ];

  return (
    <>
    <PriceTasksCard />
    <div className="dash-main">
      <div className="dash-main__primary">
        <section className="card empty-card">
          <span className="icon-box">
            <Icon name="inbox" size={30} />
          </span>
          <p className="empty-card__title">Chưa có chức năng nghiệp vụ được cấp</p>
          <p className="empty-card__body">
            Tài khoản {user.primaryRole.name} hiện chỉ có quyền truy cập chung: xem thông báo, đổi mật khẩu và đăng
            xuất. Liên hệ Quản trị hệ thống nếu bạn cần thêm quyền.
          </p>
          <div className="empty-card__action">
            <ButtonLink to={ACCOUNT_NAV.contactAdmin.path} variant="secondary">
              {ACCOUNT_NAV.contactAdmin.label}
            </ButtonLink>
          </div>
        </section>
      </div>
      <div className="dash-main__side">
        <PanelCard title="Thông tin tài khoản" className="account-card">
          {fields.map((field) => (
            <div key={field.label} className="account-field">
              <span className="account-field__label">{field.label}</span>
              <span className="account-field__value">{field.value}</span>
            </div>
          ))}
          <div>
            <ButtonLink to={ACCOUNT_NAV.changePassword.path} variant="secondary">
              Đổi mật khẩu
            </ButtonLink>
          </div>
        </PanelCard>
      </div>
    </div>
    </>
  );
}

/* ---------- 05.4 · Pháp chế · 05.5 · Ban Giám đốc ---------- */
