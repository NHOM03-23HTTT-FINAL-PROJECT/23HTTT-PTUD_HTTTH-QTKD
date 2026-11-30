import { useSearchParams } from 'react-router-dom';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { adminDashboardApi, type AdminDepartment } from '@/features/dashboard/api/adminDashboardApi';
import { AdminListLayout } from '../components/AdminListLayout';

const loadDepartments = async (signal: AbortSignal) => {
  const [departments, users] = await Promise.all([adminDashboardApi.departments(signal), adminDashboardApi.users(signal)]);
  return { departments, names: new Map(users.map((user) => [user.id, user.fullName])) };
};

export function DepartmentListPage() {
  const [params, setParams] = useSearchParams();
  const missingOnly = params.get('truong-phong') === 'chua-co';

  return (
    <AdminListLayout title="Phòng ban" subtitle="Phòng ban chưa có trưởng phòng làm hồ sơ không trình hoặc phân công được." load={loadDepartments}>
      {({ departments, names }) => {
        const rows = departments.filter((row) => !missingOnly || !row.managerId);
        const columns: Column<AdminDepartment>[] = [
          { key: 'code', header: 'Mã', width: 130, render: (row) => <span className="cell-code">{row.code}</span> },
          { key: 'name', header: 'Phòng ban', render: (row) => row.departmentName },
          {
            key: 'manager',
            header: 'Trưởng phòng',
            width: 260,
            render: (row) => (row.managerId ? names.get(row.managerId) ?? '—' : <StatusBadge label="Chưa có trưởng phòng" tone="warning" />),
          },
        ];
        return (
          <>
            <form className="contract-filters" onSubmit={(event) => event.preventDefault()}>
              <label className="contract-filters__select">
                <span className="visually-hidden">Trưởng phòng</span>
                <select value={missingOnly ? 'chua-co' : ''} onChange={(event) => setParams(event.target.value ? { 'truong-phong': event.target.value } : {}, { replace: true })}>
                  <option value="">Tất cả phòng ban</option>
                  <option value="chua-co">Chưa có trưởng phòng</option>
                </select>
                <Icon name="chevron" />
              </label>
            </form>
            <section className="contract-results">
              <div className="contract-results__header"><h2>{rows.length} phòng ban</h2></div>
              <DataTable columns={columns} rows={rows} rowKey={(row) => row.departmentId} emptyText="Mọi phòng ban đều đã có trưởng phòng." />
            </section>
          </>
        );
      }}
    </AdminListLayout>
  );
}
