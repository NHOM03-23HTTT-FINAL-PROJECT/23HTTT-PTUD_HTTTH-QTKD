import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { ROUTES } from '@/constants/routes';
import { PeriodBadge } from '@/features/outputs/components/OutputStatus';
import { operationsDashboardApi, type OperationsStaffDashboard } from '../api/operationsDashboardApi';
import type { OperationsStaffDashboardData, StatItem } from '../types/dashboard';
import { AreaTreeCard, DashboardHeader, PanelCard, StatGrid, TableCard } from './DashboardCards';
import { AREA_COLUMNS } from './OperationsWorkspaces';
import { FirstTaskCard, DashboardRecordQueue, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { TodoOverview } from './TaskCharts';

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

  const volumeTasks = data ? data.tasks.filter((task) => task.recordType === 'VolumePeriod') : [];
  const returned = volumeTasks.filter((task) => task.kind === 'VolumeReturned').length;
  const myAreas = (filter: string) => `${ROUTES.areaLookup}?${filter}&scope=assigned`;
  const stats: StatItem[] = data
    ? [
        { label: 'Kỳ sản lượng chưa khóa', value: String(data.counts.openPeriods), hint: `${volumeTasks.length} kỳ cần xử lý`, icon: 'activity', to: `${ROUTES.outputPeriods}?trang-thai=Draft` },
        { label: 'Kỳ cần hoàn thiện', value: String(returned), hint: 'Trưởng phòng trả lại', icon: 'edit', to: `${ROUTES.outputPeriods}?trang-thai=returned`, alert: returned > 0 },
        { label: 'Kỳ chờ xem xét', value: String(data.waiting.length), hint: 'Đã trình khóa kỳ', icon: 'clock', to: `${ROUTES.outputPeriods}?trang-thai=Confirmed` },
        { label: 'Khu vực của tôi', value: String(data.counts.areas), hint: `${data.counts.activeAreas} đang hoạt động`, icon: 'map-pin', to: myAreas('status=all') },
        { label: 'Khu vực thiếu thông tin', value: String(data.counts.incompleteAreas), hint: 'Diện tích hoặc sức chứa', icon: 'alert', to: myAreas('status=all&missing=info'), alert: data.counts.incompleteAreas > 0 },
        { label: 'Khu vực tạm ngưng', value: String(data.counts.areas - data.counts.activeAreas), hint: 'Được phân công cho tôi', icon: 'pause', to: myAreas('status=suspended') },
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
          <TodoOverview tasks={data.tasks}><FirstTaskCard task={data.tasks[0]} /></TodoOverview>
          <DashboardRecordQueue tasks={data.tasks} waiting={data.waiting} showAssignment />
        </>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Khu vực cập nhật gần đây" subtitle="5 khu vực cập nhật gần nhất" viewAllTo={ROUTES.areaLookup}>
            {areas && areas.recentAreas.length > 0 ? (
              <DataTable openRowLink columns={AREA_COLUMNS} rows={areas.recentAreas} rowKey={(row) => row.code} />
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
        </div>
      </div>
    </>
  );
}
