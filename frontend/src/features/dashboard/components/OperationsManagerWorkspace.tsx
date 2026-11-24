import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { operationsDashboardApi, type OperationsManagerDashboard } from '../api/operationsDashboardApi';
import type { OperationsManagerDashboardData, QuickLink, StatItem } from '../types/dashboard';
import { DashboardHeader, QuickLinksCard, StatGrid, TableCard } from './DashboardCards';
import { SUSPENDED_AREA_COLUMNS } from './OperationsWorkspaces';
import { FirstTaskCard, TaskQueueCard, WaitingCard, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';

const QUICK_LINKS: QuickLink[] = [
  { label: 'Tra cứu khu vực', icon: 'map-pin', to: ROUTES.areaLookup },
  { label: 'Sơ đồ phân cấp', icon: 'layers', to: ROUTES.areaHierarchy },
  { label: 'Tạo khu vực', icon: 'file-plus', to: ROUTES.areaCreate },
  { label: 'Đổi khu vực cha', icon: 'git-compare', to: ROUTES.areaChangeParent },
  { label: 'Phân công nhân sự khu vực', icon: 'users', to: ROUTES.areaAssignStaff },
  { label: 'Khóa kỳ sản lượng', icon: 'lock', to: ROUTES.outputReviewQueue },
];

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

  const stats: StatItem[] = data
    ? [
        { label: 'Chờ phân công', value: String(data.counts.unassignedAreas), hint: 'Khu vực chưa có người', icon: 'users', to: ROUTES.areaAssignStaff, alert: data.counts.unassignedAreas > 0 },
        { label: 'Chờ khóa kỳ', value: String(data.counts.pendingLock), hint: 'Tổng hợp đã trình', icon: 'lock', to: ROUTES.outputReviewQueue },
        { label: 'Khu vực tạm ngưng', value: String(data.counts.suspendedAreas), hint: 'Cần phương án', icon: 'pause', to: `${ROUTES.areaLookup}?status=suspended` },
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
          <StatGrid stats={stats} />
          <FirstTaskCard task={data.tasks[0]} />
          <TaskQueueCard tasks={data.tasks} types={['Area', 'VolumePeriod']} showAssignment viewAllTo={ROUTES.areaLookup} />
          <WaitingCard rows={data.waiting} />
        </>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Khu vực tạm ngưng" subtitle="Lý do, người và thời điểm chuyển" viewAllTo={`${ROUTES.areaLookup}?status=suspended`}>
            {areas ? (
              <DataTable columns={SUSPENDED_AREA_COLUMNS} rows={areas.suspendedAreas} rowKey={(row) => row.area.code} emptyText="Không có khu vực tạm ngưng." />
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
        <div className="dash-main__side">
          <QuickLinksCard links={QUICK_LINKS} />
        </div>
      </div>
    </>
  );
}
