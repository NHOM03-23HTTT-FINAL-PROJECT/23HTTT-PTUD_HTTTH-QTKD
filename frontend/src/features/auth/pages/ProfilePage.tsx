import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { ACCOUNT_NAV } from '@/constants/navigation';
import { ROUTES } from '@/constants/routes';
import { formatDateTime, initials } from '@/utils/format';
import { authApi } from '../api/authApi';
import './ProfilePage.css';

export function ProfilePage() {
  const { user } = useAuth();
  if (!user) return null;

  const changedAt = authApi.getPasswordChangedAt(user.id);
  const fields = [
    { label: 'Họ và tên', value: user.fullName },
    { label: 'Tên đăng nhập', value: user.username },
    { label: 'Email công ty', value: user.email },
    { label: 'Phòng ban', value: user.departmentInfo.name },
    { label: 'Vai trò', value: user.primaryRole.name },
    { label: 'Đăng nhập lúc', value: formatDateTime(user.signedInAt) },
    { label: 'Đổi mật khẩu gần nhất', value: changedAt ? formatDateTime(changedAt) : 'Chưa đổi kể từ khi được cấp' },
  ];

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Tài khoản</span>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">Thông tin cá nhân</span>
      </nav>

      <div className="page-header">
        <div className="page-header__title">
          <h1>Thông tin cá nhân</h1>
          <p>Thông tin tài khoản đang đăng nhập.</p>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.changePassword} variant="secondary">{ACCOUNT_NAV.changePassword.label}</ButtonLink>
        </div>
      </div>

      <div className="profile">
        <section className="profile__card">
          <div className="profile__identity">
            <span className="profile__avatar" aria-hidden>{initials(user.fullName)}</span>
            <div>
              <h2 className="profile__name">{user.fullName}</h2>
              <p className="profile__role">{user.primaryRole.name} · {user.departmentInfo.shortName}</p>
            </div>
          </div>
          <dl className="profile__grid">
            {fields.map((field) => (
              <div key={field.label} className="profile__item">
                <dt>{field.label}</dt>
                <dd>{field.value}</dd>
              </div>
            ))}
          </dl>
        </section>

        <aside className="profile__side">
          <section className="side-card">
            <h2 className="side-card__title">Cần chỉnh sửa thông tin?</h2>
            <p className="side-card__subtitle">
              Họ tên, email, phòng ban và vai trò do Quản trị hệ thống quản lý. Vui lòng liên hệ Quản trị hệ thống để cập nhật.
            </p>
          </section>
        </aside>
      </div>
    </>
  );
}
