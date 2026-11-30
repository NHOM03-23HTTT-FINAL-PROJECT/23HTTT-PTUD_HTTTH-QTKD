import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import type { ContractStatus } from '@/features/contracts/types/contract';
import { formatDate, formatMoney } from '@/utils/format';
import { salesDashboardApi, type SalesDashboard, type SalesProgressState } from '../api/salesDashboardApi';
import type { ContractProgress, StatItem } from '../types/dashboard';
import { DashboardHeader, PanelCard, ProgressCard, StatGrid, TableCard } from './DashboardCards';
import { SuspendedAreasCard } from './SuspendedAreasCard';
import { FirstTaskCard, TaskQueueCard, WaitingCard, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { CodeLink, Stack, documentBreakdown } from './workspaceShared';

const PROGRESS_BADGE: Record<SalesProgressState, ContractProgress['steps'][number]['badge']> = {
  done: { label: 'Đã duyệt', tone: 'success' },
  reviewing: { label: 'Đang xử lý', tone: 'accent' },
  'pending-accept': { label: 'Chờ tiếp nhận', tone: 'info' },
  unassigned: { label: 'Chờ phân công', tone: 'warning' },
  waiting: { label: 'Chờ', tone: 'neutral' },
};

function progressOf(data: NonNullable<SalesDashboard['progress']>): ContractProgress {
  return {
    code: data.code,
    customer: data.customer,
    steps: data.steps.map((step) => ({
      title: step.label,
      meta: step.person ? `${step.person}${step.at ? ` · ${formatDate(step.at)}` : ''}` : step.state === 'unassigned' ? 'Chưa phân công' : 'Chưa đến lượt',
      state: step.state === 'done' ? 'done' : step.state === 'waiting' ? 'waiting' : 'current',
      badge: PROGRESS_BADGE[step.state],
    })),
  };
}

type ContractRow = SalesDashboard['contracts'][number];

const CONTRACT_COLUMNS: Column<ContractRow>[] = [
  { key: 'code', header: 'Mã', width: 115, render: (row) => <CodeLink code={row.code} to={ROUTES.contractDetail(row.code)} /> },
  { key: 'title', header: 'Hợp đồng · Khách hàng', render: (row) => <Stack primary={row.title} secondary={row.customer} /> },
  { key: 'value', header: 'Giá trị', width: 125, align: 'end', render: (row) => formatMoney(row.value) },
  { key: 'status', header: 'Trạng thái', width: 135, render: (row) => <StatusBadge {...CONTRACT_STATUS_BADGE[row.status as ContractStatus]} /> },
  {
    key: 'action',
    header: 'Thao tác',
    width: 112,
    align: 'end',
    render: (row) => {
      if (row.status === 'revision-requested') return <ButtonLink to={ROUTES.contractEdit(row.code)} variant="secondary">Chỉnh sửa</ButtonLink>;
      if (row.status === 'draft') return <ButtonLink to={ROUTES.contractDetail(row.code)} variant="secondary">Trình duyệt</ButtonLink>;
      return <ButtonLink to={ROUTES.contractDetail(row.code)} variant="ghost">Xem</ButtonLink>;
    },
  },
];

export function SalesStaffWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { state, reload } = useWorkspaceData(user, salesDashboardApi.get);
  const data = state.kind === 'ready' ? state.data : null;
  const urgent = data ? data.tasks.filter((task) => task.priority === 1).length : 0;

  const stats: StatItem[] = data
    ? [
        { label: 'HĐ/PL nháp', value: String(data.counts.draft), hint: documentBreakdown(data.tasks.filter((task) => task.kind === 'Draft')), icon: 'file', to: `${ROUTES.contracts}?status=draft` },
        { label: 'HĐ/PL cần chỉnh sửa', value: String(data.counts.needsRevision), hint: documentBreakdown(data.tasks.filter((task) => task.kind === 'Revision')), icon: 'edit', to: `${ROUTES.contracts}?status=revision-requested` },
        { label: 'HĐ/PL đang duyệt', value: String(data.counts.inReview), hint: documentBreakdown(data.waiting.filter((row) => row.kind === 'Review')), icon: 'workflow', to: `${ROUTES.contracts}?status=in-progress` },
        { label: 'Hợp đồng sắp hết hạn', value: String(data.counts.expiring), hint: 'Còn tối đa 30 ngày', icon: 'clock', to: `${ROUTES.contracts}?status=expiring`, alert: data.counts.expiring > 0 },
        { label: 'Bảng giá cần xử lý', value: String(data.counts.priceTasks), hint: 'Gửi, trình, sửa hoặc lập mới', icon: 'list', to: `${ROUTES.priceLists}?trang-thai=cho-toi-xu-ly` },
        { label: 'Bảng giá đang duyệt', value: String(data.waiting.filter((row) => row.recordType === 'PriceList' && row.kind === 'Review').length), hint: 'Chờ các cấp duyệt', icon: 'eye', to: `${ROUTES.priceLists}?trang-thai=${encodeURIComponent('Chờ duyệt')}` },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={data
          ? `Bạn có ${data.tasks.length} hồ sơ chờ xử lý, trong đó ${urgent} việc đã đến hạn hoặc sắp đến hạn.`
          : 'Theo dõi hồ sơ bạn phụ trách và mở nhanh đúng việc cần làm.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink to={ROUTES.customerCreate} variant="secondary">Tạo khách hàng</ButtonLink>
            <ButtonLink to={ROUTES.priceListCreate} variant="secondary">Lập bảng giá</ButtonLink>
            <ButtonLink to={ROUTES.contractCreate}>+ Tạo hợp đồng</ButtonLink>
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} />
          <FirstTaskCard task={data.tasks[0]} />
          <TaskQueueCard tasks={data.tasks} types={['Contract', 'Appendix', 'PriceList']} viewAllTo={ROUTES.contracts} />
          <WaitingCard rows={data.waiting} />
          <div className="dash-main">
            <div className="dash-main__primary">
              <TableCard title="Hợp đồng của tôi" subtitle="5 hợp đồng cập nhật gần nhất trong phạm vi bạn phụ trách" viewAllTo={ROUTES.contracts}>
                <DataTable columns={CONTRACT_COLUMNS} rows={data.contracts} rowKey={(row) => row.code} emptyText="Bạn chưa có hợp đồng phụ trách." />
              </TableCard>
              <SuspendedAreasCard user={user} />
            </div>
            <div className="dash-main__side">
              {data.progress ? (
                <ProgressCard progress={progressOf(data.progress)} />
              ) : (
                <PanelCard title="Tiến độ phê duyệt"><p className="pending-records__message">Chưa có hồ sơ đang duyệt.</p></PanelCard>
              )}
            </div>
          </div>
        </>
      )}
    </>
  );
}
