import type { ReactNode } from 'react';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import type { Permission, RoleCode } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { RequirePermission } from './guards';
import './PlaceholderPages.css';

/** Các màn nghiệp vụ: chỉ mount khi phân hệ đã có Backend API (Khu vực - ARE, Hợp đồng - CTR...). */
export function BusinessRoute({ permission, roles, label, children, apiReady = false }: {
  permission?: Permission | readonly Permission[];
  roles?: readonly RoleCode[];
  label: string;
  children: ReactNode;
  apiReady?: boolean;
}) {
  const isAvailable = apiReady || (typeof permission === 'string'
    ? permission.startsWith('areas.')
    : Boolean(permission?.some((item) => item.startsWith('areas.'))));
  return (
    <RequirePermission permission={permission} roles={roles} label={label}>
      {isAvailable ? children : (
        <div className="placeholder-page">
          <h1 className="placeholder-page__title">{label}</h1>
          <Alert tone="info" title="Chức năng chưa sẵn sàng">
            Chức năng này chưa được kết nối với hệ thống. Bạn vẫn đang đăng nhập và có thể tiếp tục sử dụng các chức năng khác.
          </Alert>
          <ButtonLink to={ROUTES.dashboard} variant="secondary">Về bảng điều khiển</ButtonLink>
        </div>
      )}
    </RequirePermission>
  );
}
