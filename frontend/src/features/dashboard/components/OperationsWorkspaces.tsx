import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { AreaRow, AreaTreeNode, SuspendedAreaRow } from '../types/dashboard';
import { AreaTreeCard, TableCard } from './DashboardCards';
import { CodeLink } from './workspaceShared';

/** Danh sách đã lọc khớp với thẻ "Thiếu thông tin" (gồm cả khu vực tạm ngưng). */
export const MISSING_INFO_AREAS_PATH = `${ROUTES.areaLookup}?status=all&missing=info`;

export const AREA_COLUMNS: Column<AreaRow>[] = [
  { key: 'code', header: 'Mã khu vực', width: 120, render: (r) => <CodeLink code={r.code} to={`/khu-vuc/${encodeURIComponent(r.code)}`} /> },
  { key: 'name', header: 'Tên khu vực', render: (r) => r.name },
  { key: 'level', header: 'Cấp', width: 70, render: (r) => r.level },
  { key: 'parent', header: 'Khu vực cha', width: 150, render: (r) => r.parent },
  { key: 'status', header: 'Trạng thái', width: 135, render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (r) => <ButtonLink to={ROUTES.areaDetail(r.code)} variant="ghost">Xem</ButtonLink>,
  },
];

export const SUSPENDED_AREA_COLUMNS: Column<SuspendedAreaRow>[] = [
  {
    key: 'code',
    header: 'Khu vực',
    width: 210,
    render: (row) => (
      <div>
        <CodeLink code={row.area.code} to={ROUTES.areaDetail(row.area.code)} />
        <div>{row.area.name}</div>
      </div>
    ),
  },
  { key: 'reason', header: 'Lý do tạm ngưng', render: (row) => row.reason },
  { key: 'changedBy', header: 'Người chuyển', width: 170, render: (row) => row.changedBy },
  { key: 'changedAt', header: 'Thời điểm', width: 155, render: (row) => row.changedAt },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (row) => <ButtonLink to={ROUTES.areaDetail(row.area.code)} variant="ghost">Xem</ButtonLink>,
  },
];

export function OperationsWorkspace({
  areas,
  areaTree,
}: {
  areas?: AreaRow[];
  areaTree?: AreaTreeNode[];
} = {}) {
  const currentAreas = areas ?? [];
  const currentTree = areaTree ?? [];

  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard title="Khu vực cập nhật gần đây" subtitle="Tạo mới hoặc chỉnh sửa thông số trong 7 ngày qua" viewAllTo={ROUTES.areaLookup}>
          <DataTable columns={AREA_COLUMNS} rows={currentAreas} rowKey={(r) => r.code} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <AreaTreeCard nodes={currentTree} />
      </div>
    </div>
  );
}

/* ---------- 05.3 · Kế toán ---------- */
