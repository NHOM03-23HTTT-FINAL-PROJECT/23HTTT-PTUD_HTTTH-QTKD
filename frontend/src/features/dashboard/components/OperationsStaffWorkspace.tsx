import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { ROUTES } from '@/constants/routes';
import { PeriodBadge } from '@/features/outputs/components/OutputStatus';
import { operationsDashboardApi, type OperationsStaffDashboard } from '../api/operationsDashboardApi';
import type { OperationsStaffDashboardData, QuickLink, StatItem } from '../types/dashboard';
import { AreaTreeCard, DashboardHeader, PanelCard, QuickLinksCard, StatGrid, TableCard } from './DashboardCards';
import { AREA_COLUMNS, MISSING_INFO_AREAS_PATH } from './OperationsWorkspaces';
import { FirstTaskCard, TaskQueueCard, WaitingCard, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';

const QUICK_LINKS: QuickLink[] = [
  { label: 'Ghi nhận sản lượng', icon: 'activity', to: ROUTES.outputCreate },
  { label: 'Sản lượng theo khu vực', icon: 'list', to: ROUTES.outputs },
  { label: 'Tra cứu khu vực', icon: 'map-pin', to: ROUTES.areaLookup },
  { label: 'Sơ đồ phân cấp', icon: 'layers', to: ROUTES.areaHierarchy },
  { label: 'Tạo khu vực', icon: 'file-plus', to: ROUTES.areaCreate },
];

type OutputRow = OperationsStaffDashboard['outputs'][number];

const periodLabel = (billingPeriod: string) => `T${billingPeriod.slice(5)}/${billingPeriod.slice(0, 4)}`;

const OUTPUT_COLUMNS: Column<OutputRow>[] = [
  { key: 'area', header: 'Khu vực', render: (row) => row.areaName },
  { key: 'period', header: 'Kỳ', width: 110, render: (row) => periodLabel(row.billingPeriod) },
  { key: 'status', header: 'Trạng thái kỳ', width: 150, render: (row) => <PeriodBadge status={row.status} /> },
  { key: 'quantity', header: 'Sản lượng', width: 150, render: (row) => `${row.quantity.toLocaleString('vi-VN')} ${row.unit}`.trim() },
];

type Props = {
  user: CurrentUser;
  forbidden?: string;
  areas: OperationsStaffDashboardData | null;
  areasError: boolean;
  onRetryAreas: () => void;
};

function AreaBlockMessage({ error, onRetry }: { error: boolean; onRetry: () => void }) {
  return error ? (
    <div className="pending-records__message">
      <strong>Không tải được dữ liệu</strong>
      <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
    </div>
  ) : (
    <p className="pending-records__message">Đang tải khu vực…</p>
  );
}

export function OperationsStaffWorkspace({ user, forbidden, areas, areasError, onRetryAreas }: Props) {
  const { state, reload } = useWorkspaceData(user, operationsDashboardApi.getStaff);
  const data = state.kind === 'ready' ? state.data : null;

  const stats: StatItem[] = data
    ? [
        { label: 'Kỳ đang mở', value: String(data.counts.openPeriods), hint: 'Khu vực của tôi', icon: 'activity', to: ROUTES.outputPeriods },
        { label: 'Thiếu thông tin', value: String(data.counts.incompleteAreas), hint: 'Diện tích, sức chứa', icon: 'edit', to: MISSING_INFO_AREAS_PATH, alert: data.counts.incompleteAreas > 0 },
        { label: 'Khu vực của tôi', value: String(data.counts.areas), hint: `${data.counts.activeAreas} đang hoạt động`, icon: 'map-pin', to: ROUTES.areaLookup },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={data
          ? `Bạn có ${data.tasks.length} việc chờ xử lý tại các khu vực được phân công; việc đến theo phân công khu vực.`
          : 'Theo dõi khu vực được phân công và mở nhanh đúng việc cần làm.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink to={ROUTES.outputs} variant="secondary">Sản lượng theo khu vực</ButtonLink>
            <ButtonLink to={ROUTES.outputCreate}>+ Ghi nhận sản lượng</ButtonLink>
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} />
          <FirstTaskCard task={data.tasks[0]} />
          <TaskQueueCard tasks={data.tasks} types={['Area', 'VolumePeriod']} showAssignment viewAllTo={ROUTES.outputPeriods} />
          <WaitingCard rows={data.waiting} />
        </>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Khu vực cập nhật gần đây" subtitle="5 khu vực cập nhật gần nhất" viewAllTo={ROUTES.areaLookup}>
            {areas && areas.recentAreas.length > 0 ? (
              <DataTable columns={AREA_COLUMNS} rows={areas.recentAreas} rowKey={(row) => row.code} />
            ) : areas ? (
              <p className="pending-records__message">Chưa có khu vực nào.</p>
            ) : (
              <AreaBlockMessage error={areasError} onRetry={onRetryAreas} />
            )}
          </TableCard>
          {data && (
            <TableCard title="Sản lượng theo kỳ" subtitle="Khu vực được phân công, kỳ gần nhất trước" viewAllTo={ROUTES.outputs}>
              <DataTable
                columns={OUTPUT_COLUMNS}
                rows={data.outputs}
                rowKey={(row) => `${row.areaCode}:${row.billingPeriod}:${row.status}:${row.unit}`}
                emptyText="Chưa có sản lượng ở các khu vực được phân công."
              />
            </TableCard>
          )}
        </div>
        <div className="dash-main__side">
          {areas ? (
            <AreaTreeCard nodes={areas.areaTree} counts={{ level1: areas.level1Count, level2: areas.level2Count, level3: areas.level3Count }} />
          ) : (
            <PanelCard title="Sơ đồ phân cấp mặt bằng"><AreaBlockMessage error={areasError} onRetry={onRetryAreas} /></PanelCard>
          )}
          <QuickLinksCard links={QUICK_LINKS} />
        </div>
      </div>
    </>
  );
}
