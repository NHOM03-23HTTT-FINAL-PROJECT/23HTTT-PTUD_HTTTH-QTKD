import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { operationsDashboardApi, type OperationsManagerDashboard } from '../api/operationsDashboardApi';
import type { OperationsManagerDashboardData, StatItem } from '../types/dashboard';
import { DashboardHeader, StatGrid, TableCard } from './DashboardCards';
import { SUSPENDED_AREA_COLUMNS } from './OperationsWorkspaces';
import { FirstTaskCard, DashboardRecordQueue, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { TodoOverview } from './TaskCharts';

type WorkloadRow = OperationsManagerDashboard['workload'][number];

const WORKLOAD_COLUMNS: Column<WorkloadRow>[] = [
  { key: 'name', header: 'Nhân viên', render: (row) => row.name },
  {
    key: 'areas',
    header: 'Khu vực',
    width: 140,
    render: (row) => (row.areas === 0 ? <StatusBadge label="Chưa có khu vực" tone="warning" /> : <strong>{row.areas}</strong>),
  },
  { key: 'periods', header: 'Kỳ đang mở', width: 140, render: (row) => <strong>{row.openPeriods}</strong> },
];

type Props = {
  user: CurrentUser;
  forbidden?: string;
  areas: OperationsManagerDashboardData | null;
  areasError: boolean;
  onRetryAreas: () => void;
};

export function OperationsManagerWorkspace({ user, forbidden, areas, areasError, onRetryAreas }: Props) {
  const { state, reload } = useWorkspaceData(user, operationsDashboardApi.getManager);
  const data = state.kind === 'ready' ? state.data : null;

  const tasksOfKind = (kind: string) => data?.tasks.filter((task) => task.kind === kind) ?? [];
  const expiringAreas = new Set(tasksOfKind('AreaAssignmentExpiring').map((task) => task.code)).size;
  const suspendedWithChildren = tasksOfKind('AreaSuspendedWithChildren').length;
  const stats: StatItem[] = data
    ? [
        { label: 'Khu vực chờ phân công', value: String(data.counts.unassignedAreas), hint: 'Chưa có người phụ trách', icon: 'users', to: `${ROUTES.areaAssignStaff}?staffing=unassigned`, alert: data.counts.unassignedAreas > 0 },
        { label: 'Khu vực sắp hết phân công', value: String(expiringAreas), hint: 'Trong 30 ngày tới', icon: 'clock', to: `${ROUTES.areaAssignStaff}?staffing=expiring`, alert: expiringAreas > 0 },
        { label: 'Kỳ chờ khóa', value: String(data.counts.pendingLock), hint: 'Nhân viên đã trình', icon: 'lock', to: `${ROUTES.outputReviewQueue}?trang-thai=Confirmed` },
        { label: 'Kỳ chờ hoàn thiện', value: String(data.waiting.length), hint: 'Đã trả lại nhân viên', icon: 'edit', to: `${ROUTES.outputReviewQueue}?trang-thai=returned` },
        { label: 'Khu vực tạm ngưng', value: String(data.counts.suspendedAreas), hint: `${suspendedWithChildren} còn khu con hoạt động`, icon: 'pause', to: `${ROUTES.areaLookup}?status=suspended` },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={data
          ? `Bạn có ${data.tasks.length} việc chờ xử lý: ${data.counts.unassignedAreas} khu vực đang chờ phân công nhân sự.`
          : 'Theo dõi khu vực, phân công nhân sự và khóa kỳ sản lượng của phòng.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink to={ROUTES.areaAssignStaff} variant="secondary">Phân công nhân sự</ButtonLink>
            <ButtonLink to={ROUTES.areaCreate}>+ Tạo khu vực</ButtonLink>
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} compact />
          <TodoOverview tasks={data.tasks}><FirstTaskCard task={data.tasks[0]} /></TodoOverview>
          <DashboardRecordQueue tasks={data.tasks} waiting={data.waiting} showAssignment />
        </>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Khu vực tạm ngưng" subtitle="Lý do, người và thời điểm chuyển" viewAllTo={`${ROUTES.areaLookup}?status=suspended`}>
            {areas ? (
              <DataTable openRowLink columns={SUSPENDED_AREA_COLUMNS} rows={areas.suspendedAreas} rowKey={(row) => row.area.code} emptyText="Không có khu vực tạm ngưng." />
            ) : areasError ? (
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={onRetryAreas}>Tải lại</button>
              </div>
            ) : (
              <p className="pending-records__message">Đang tải khu vực tạm ngưng…</p>
            )}
          </TableCard>
          {data && (
            <TableCard title="Khối lượng việc theo nhân viên" subtitle="Nhân viên Khai thác đang hoạt động" viewAllTo={ROUTES.areaAssignStaff}>
              <DataTable columns={WORKLOAD_COLUMNS} rows={data.workload} rowKey={(row) => row.name} emptyText="Phòng chưa có nhân viên Khai thác đang hoạt động." />
            </TableCard>
          )}
        </div>
      </div>
    </>
  );
}
