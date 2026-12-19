import { CheckboxFilter, ListFilters, FilterResults } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { adminDashboardApi, type AdminUser } from '@/features/dashboard/api/adminDashboardApi';
import { AdminListLayout } from '../components/AdminListLayout';
import { CreateUserDialog, ReactivateUserDialog, SuspendUserDialog } from '../components/UserAccountDialogs';
import '../components/UserAccountDialogs.css';
import { USER_STATUS_BADGE, departmentName, roleName } from '../utils/userPresentation';

const COLUMNS: Column<AdminUser>[] = [
  { key: 'name', header: 'Họ tên', render: (row) => row.fullName },
  { key: 'username', header: 'Tên đăng nhập', width: 190, render: (row) => <span className="cell-code">{row.username}</span> },
  { key: 'department', header: 'Phòng ban', width: 190, render: (row) => departmentName(row.department) },
  { key: 'role', header: 'Vai trò', width: 220, render: (row) => roleName(row.roles[0]) },
  { key: 'status', header: 'Trạng thái', width: 160, render: (row) => <StatusBadge {...(USER_STATUS_BADGE[row.status] ?? { label: row.status, tone: 'neutral' })} /> },
];

const normalize = (value: string) => value.normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().trim();

type Pending = { kind: 'create' } | { kind: 'suspend' | 'reactivate'; user: AdminUser } | null;

export function UserListPage() {
  const [params, setParams] = useSearchParams();
  const { can, user: me } = useAuth();
  const [pending, setPending] = useState<Pending>(null);
  const manage = can('users.manage');
  const selectedId = params.get('tai-khoan');
  const statuses = params.getAll('trang-thai');
  const keyword = params.get('q') ?? '';
  const [draft, setDraft] = useState(keyword);
  const [sort, setSort] = useState<TableSort>();

  function update(key: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    setParams(next, { replace: true });
  }

  return (
    <AdminListLayout title={selectedId ? 'Chi tiết tài khoản' : 'Tài khoản người dùng'} load={adminDashboardApi.users}
      actions={!selectedId && manage && <Button onClick={() => setPending({ kind: 'create' })}>Tạo tài khoản</Button>}>
      {(users, reload) => {
        const done = () => { setPending(null); reload(); };
        const selected = users.find(row => row.id === selectedId);
        if (selectedId) return <>
          <section className="contract-results">
            <div className="contract-results__header contract-results__header--row">
              <h2>{selected?.fullName ?? 'Không tìm thấy tài khoản'}</h2>
              <Button variant="ghost" className="btn--icon" aria-label="Quay lại" title="Quay lại" onClick={() => update('tai-khoan', '')}><Icon name="arrow-right" /></Button>
            </div>
            {selected && <div className="contract-results__message">
              <dl className="contract-summary">{COLUMNS.slice(1).map(column => <div key={column.key}>
                <dt>{column.header}</dt><dd>{column.render(selected)}</dd>
              </div>)}</dl>
              <div className="page-header__actions">
                {can('audit.view') && <ButtonLink variant="secondary" to={`${ROUTES.auditLogs}?${new URLSearchParams({ actorId: selected.id, actorName: selected.fullName })}`}>Nhật ký</ButtonLink>}
                {manage && selected.status === 'Disabled' && <Button onClick={() => setPending({ kind: 'reactivate', user: selected })}>Kích hoạt lại</Button>}
                {manage && selected.status !== 'Disabled' && selected.id !== me?.id && <Button variant="danger-outline" onClick={() => setPending({ kind: 'suspend', user: selected })}>Vô hiệu hóa</Button>}
              </div>
            </div>}
          </section>
          {pending?.kind === 'suspend' && <SuspendUserDialog user={pending.user} onClose={() => setPending(null)} onDone={done} />}
          {pending?.kind === 'reactivate' && <ReactivateUserDialog user={pending.user} onClose={() => setPending(null)} onDone={done} />}
        </>;
        const search = normalize(keyword);
        const rows = users.filter((row) => (!statuses.length || statuses.includes(row.status)) && normalize(`${row.fullName} ${row.username} ${row.email}`).includes(search));
        return (
          <>
            <ListFilters onSearch={event => { event.preventDefault(); update("q", draft.trim()); }} search={
              <label className="contract-filters__search"><Icon name="search" /><span className="visually-hidden">Từ khóa</span>
                <input type="search" value={draft} placeholder="Tìm theo họ tên, tên đăng nhập hoặc email" onChange={event => setDraft(event.target.value)} />
              </label>
            }>
              <CheckboxFilter label="Trạng thái" value={statuses} options={Object.entries(USER_STATUS_BADGE).map(([value, badge]) => ({ value, label: badge.label }))}
                onChange={values => { const next = new URLSearchParams(params); next.delete("trang-thai"); values.forEach(value => next.append("trang-thai", value)); setParams(next); }} />
            </ListFilters>
            <FilterResults total={rows.length} onClearAll={() => { setDraft(''); const next = new URLSearchParams(params); next.delete('q'); next.delete('trang-thai'); setParams(next); }} chips={[
              ...(keyword ? [{ key: 'q', label: `Từ khóa: "${keyword}"`, clear: () => { setDraft(''); update('q', ''); } }] : []),
              ...statuses.map(value => ({ key: `status:${value}`, label: `Trạng thái: ${USER_STATUS_BADGE[value]?.label ?? value}`, clear: () => {
                const next = new URLSearchParams(params); next.delete('trang-thai'); statuses.filter(item => item !== value).forEach(item => next.append('trang-thai', item)); setParams(next);
              } })),
            ]}>
              <DataTable columns={COLUMNS} onRowClick={row => update('tai-khoan', row.id)} rows={sortRows(rows, sort, { name: row => row.fullName, username: row => row.username, department: row => departmentName(row.department),
                role: row => roleName(row.roles[0]), status: row => USER_STATUS_BADGE[row.status]?.label ?? row.status })}
                sort={sort} onSort={setSort} sortableKeys={COLUMNS.map(column => column.key)} rowKey={(row) => row.id} emptyText="Không có tài khoản phù hợp bộ lọc." />
            </FilterResults>
            {pending?.kind === 'create' && <CreateUserDialog onClose={() => setPending(null)} onCreated={done} />}
          </>
        );
      }}
    </AdminListLayout>
  );
}
