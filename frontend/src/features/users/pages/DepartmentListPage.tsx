import { useState } from 'react';
import { CheckboxFilter, ListFilters } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useSearchParams } from 'react-router-dom';
import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { adminDashboardApi, type AdminDepartment } from '@/features/dashboard/api/adminDashboardApi';
import { AdminListLayout } from '../components/AdminListLayout';

const loadDepartments = async (signal: AbortSignal) => {
  const [departments, users] = await Promise.all([adminDashboardApi.departments(signal), adminDashboardApi.users(signal)]);
  return { departments, names: new Map(users.map((user) => [user.id, user.fullName])) };
};

export function DepartmentListPage() {
  const [params, setParams] = useSearchParams();
  const filters = params.getAll('truong-phong');
  const keyword = params.get('q') ?? '';
  const [draft, setDraft] = useState(keyword);
  const [sort, setSort] = useState<TableSort>();

  return (
    <AdminListLayout title="Phòng ban" subtitle="Phòng ban chưa có trưởng phòng làm hồ sơ không trình hoặc phân công được." load={loadDepartments}>
      {({ departments, names }) => {
        const rows = departments.filter(row => (!filters.length || filters.includes(row.managerId ? "co" : "chua-co")) &&
          [row.code, row.departmentName, row.managerId ? names.get(row.managerId) ?? "" : ""].some(value => value.toLocaleLowerCase("vi").includes(keyword.toLocaleLowerCase("vi"))));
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
            <ListFilters onSearch={event => {
              event.preventDefault(); const next = new URLSearchParams(params);
              if (draft.trim()) next.set("q", draft.trim()); else next.delete("q");
              setParams(next);
            }} search={<input className="price-input" type="search" aria-label="Tìm phòng ban" placeholder="Tìm mã, phòng ban hoặc trưởng phòng" value={draft} onChange={event => setDraft(event.target.value)} />}>
              <CheckboxFilter label="Trưởng phòng" value={filters} options={[{ value: "co", label: "Đã có trưởng phòng" }, { value: "chua-co", label: "Chưa có trưởng phòng" }]}
                onChange={values => { const next = new URLSearchParams(params); next.delete("truong-phong"); values.forEach(value => next.append("truong-phong", value)); setParams(next); }} />
            </ListFilters>
            <section className="contract-results">
              <div className="contract-results__header"><h2>{rows.length} phòng ban</h2></div>
              <DataTable columns={columns} rows={sortRows(rows, sort, { code: row => row.code, name: row => row.departmentName, manager: row => row.managerId ? names.get(row.managerId) : "" })}
                sort={sort} onSort={setSort} sortableKeys={columns.map(column => column.key)} rowKey={(row) => row.departmentId} emptyText="Không có phòng ban phù hợp." />
            </section>
          </>
        );
      }}
    </AdminListLayout>
  );
}
