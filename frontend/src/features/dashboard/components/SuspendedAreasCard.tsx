import type { CurrentUser } from '@/app/providers/AuthProvider';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import type { AreaDashboardDto, SuspendedAreaDashboardDto } from '@/features/areas/api/areasApi';
import { apiRequest } from '@/lib/http/client';
import { formatDate } from '@/utils/format';
import { TableCard } from './DashboardCards';
import { useWorkspaceData } from './WorkQueue';
import { Stack } from './workspaceShared';

const loadAreas = (signal?: AbortSignal) => apiRequest<AreaDashboardDto>('/areas/dashboard', { signal });

const COLUMNS: Column<SuspendedAreaDashboardDto>[] = [
  { key: 'area', header: 'Khu vực', width: 260, render: (row) => <Stack primary={row.area.areaName} secondary={row.area.areaCode} /> },
  { key: 'status', header: 'Trạng thái', width: 130, render: () => <StatusBadge label="Tạm ngưng" tone="warning" /> },
  { key: 'reason', header: 'Lý do tạm ngưng', render: (row) => <strong>{row.reason || 'Không ghi lý do'}</strong> },
  { key: 'since', header: 'Từ ngày', width: 130, render: (row) => (row.changedAt ? formatDate(row.changedAt) : '—') },
];

export function SuspendedAreasCard({ user }: { user: CurrentUser }) {
  const { state, reload } = useWorkspaceData(user, loadAreas);
  const areas = state.kind === 'ready' ? state.data.suspendedAreas : [];
  return (
    <TableCard
      title={state.kind === 'ready' ? `Khu vực đang tạm ngưng (${areas.length})` : 'Khu vực đang tạm ngưng'}
      subtitle="Khu vực tạm thời không khai thác và lý do tạm ngưng"
    >
      {state.kind === 'error' ? (
        <div className="pending-records__message">
          <strong>Không tải được dữ liệu</strong>
          <button type="button" className="btn btn--ghost" onClick={reload}>Tải lại</button>
        </div>
      ) : state.kind === 'loading' ? (
        <p className="pending-records__message">Đang tải khu vực…</p>
      ) : (
        <DataTable columns={COLUMNS} rows={areas} rowKey={(row) => row.area.areaCode} emptyText="Không có khu vực nào đang tạm ngưng." />
      )}
    </TableCard>
  );
}
