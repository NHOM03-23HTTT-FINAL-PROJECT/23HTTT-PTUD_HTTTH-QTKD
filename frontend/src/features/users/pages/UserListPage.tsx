import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { adminDashboardApi, type AdminUser } from '@/features/dashboard/api/adminDashboardApi';
import { AdminListLayout } from '../components/AdminListLayout';
import { USER_STATUS_BADGE, departmentName, roleName } from '../utils/userPresentation';

const COLUMNS: Column<AdminUser>[] = [
  { key: 'name', header: 'Họ tên', render: (row) => row.fullName },
  { key: 'username', header: 'Tên đăng nhập', width: 190, render: (row) => <span className="cell-code">{row.username}</span> },
  { key: 'department', header: 'Phòng ban', width: 190, render: (row) => departmentName(row.department) },
  { key: 'role', header: 'Vai trò', width: 220, render: (row) => roleName(row.roles[0]) },
  { key: 'status', header: 'Trạng thái', width: 160, render: (row) => <StatusBadge {...(USER_STATUS_BADGE[row.status] ?? { label: row.status, tone: 'neutral' })} /> },
];

const ACTIVITY_COLUMN: Column<AdminUser> = {
  key: 'activity', header: '', width: 110, align: 'end',
  render: (row) => <ButtonLink variant="secondary" to={`${ROUTES.auditLogs}?${new URLSearchParams({ actorId: row.id, actorName: row.fullName })}`}>Nhật ký</ButtonLink>,
};

const normalize = (value: string) => value.normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().trim();

export function UserListPage() {
  const [params, setParams] = useSearchParams();
  const { can } = useAuth();
  const columns = can('audit.view') ? [...COLUMNS, ACTIVITY_COLUMN] : COLUMNS;
  const status = params.get('trang-thai') ?? '';
  const keyword = params.get('q') ?? '';

  function update(key: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    setParams(next, { replace: true });
  }

  return (
    <AdminListLayout title="Tài khoản người dùng" subtitle="Danh sách tài khoản, phòng ban, vai trò và trạng thái." load={adminDashboardApi.users}>
      {(users) => {
        const search = normalize(keyword);
        const rows = users.filter((row) => (!status || row.status === status) && normalize(`${row.fullName} ${row.username} ${row.email}`).includes(search));
        return (
          <>
            <form className="contract-filters" role="search" onSubmit={(event) => event.preventDefault()}>
              <label className="contract-filters__search">
                <Icon name="search" />
                <span className="visually-hidden">Từ khóa</span>
                <input type="search" value={keyword} placeholder="Tìm theo họ tên, tên đăng nhập hoặc email" onChange={(event) => update('q', event.target.value)} />
              </label>
              <label className="contract-filters__select">
                <span className="visually-hidden">Trạng thái</span>
                <select value={status} onChange={(event) => update('trang-thai', event.target.value)}>
                  <option value="">Tất cả trạng thái</option>
                  {Object.entries(USER_STATUS_BADGE).map(([value, badge]) => <option key={value} value={value}>{badge.label}</option>)}
                </select>
                <Icon name="chevron" />
              </label>
            </form>
            <section className="contract-results">
              <div className="contract-results__header"><h2>{rows.length} tài khoản</h2></div>
              <DataTable columns={columns} rows={rows} rowKey={(row) => row.id} emptyText="Không có tài khoản phù hợp bộ lọc." />
            </section>
          </>
        );
      }}
    </AdminListLayout>
  );
}
