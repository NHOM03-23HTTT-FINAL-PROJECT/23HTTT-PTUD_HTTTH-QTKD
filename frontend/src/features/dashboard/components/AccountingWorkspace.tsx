import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatMoney } from '@/utils/format';
import { accountingDashboardApi, type AccountingDashboard, type PaymentStatementRow } from '../api/accountingDashboardApi';
import type { SalesProgressState } from '../api/salesDashboardApi';
import type { Badge, ContractProgress, StatItem } from '../types/dashboard';
import { DashboardHeader, PanelCard, ProgressCard, StatGrid, TableCard } from './DashboardCards';
import { PriceTasksCard } from './PriceTasksCard';
import { FirstTaskCard, DashboardRecordQueue, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { Stack } from './workspaceShared';
import { TodoOverview } from './TaskCharts';

const badge = (label: string, tone: BadgeTone): Badge => ({ label, tone });

const APPROVED = badge('Đã duyệt', 'success');

const APPROVAL_BADGE: Record<string, Badge> = {
  Draft: badge('Nháp', 'neutral'),
  Calculated: badge('Đã tính tiền', 'info'),
  Reconciled: badge('Đã đối soát', 'info'),
  Submitted: badge('Trình duyệt', 'info'),
  Approved: APPROVED,
  Signing: APPROVED,
  Signed: APPROVED,
  Issued: APPROVED,
  Revision: badge('Yêu cầu sửa', 'warning'),
  Rejected: badge('Bị từ chối', 'danger'),
};

function signingBadge({ status, signingStatus }: PaymentStatementRow): Badge {
  if (status === 'Issued') return badge('Phát hành', 'success');
  if (status === 'Signed') return badge('Ký hoàn tất', 'success');
  if (signingStatus === 'Failed' || signingStatus === 'Declined') return badge('Ký thất bại', 'danger');
  if (status === 'Signing') return badge('Đang ký', 'info');
  if (status === 'Approved') return badge('Chờ gửi ký', 'neutral');
  return badge('Chưa ký', 'neutral');
}

const STATEMENT_COLUMNS: Column<PaymentStatementRow>[] = [
  { key: 'contract', header: 'Hợp đồng · Khách hàng', render: (row) => <Stack primary={row.contractCode} secondary={row.customer} /> },
  { key: 'period', header: 'Kỳ', width: 90, render: (row) => `T${row.billingPeriod.slice(5)}/${row.billingPeriod.slice(0, 4)}` },
  { key: 'total', header: 'Tổng tiền', width: 140, align: 'end', render: (row) => formatMoney(row.total) },
  { key: 'approval', header: 'Phê duyệt', width: 130, render: (row) => <StatusBadge {...APPROVAL_BADGE[row.status]} /> },
  { key: 'signing', header: 'Ký · phát hành', width: 130, render: (row) => <StatusBadge {...signingBadge(row)} /> },
];

const PROGRESS_BADGE: Record<SalesProgressState, Badge> = {
  done: APPROVED,
  reviewing: badge('Đang xử lý', 'accent'),
  'pending-accept': badge('Chờ tiếp nhận', 'info'),
  unassigned: badge('Chờ phân công', 'warning'),
  waiting: badge('Chờ', 'neutral'),
};

function progressOf(data: NonNullable<AccountingDashboard['progress']>): ContractProgress {
  return {
    code: data.code,
    customer: data.customer,
    steps: data.steps.map((step) => ({
      title: step.label,
      meta: step.person ?? (step.state === 'waiting' ? 'Chưa đến lượt' : ''),
      state: step.state === 'done' ? 'done' : step.state === 'waiting' ? 'waiting' : 'current',
      badge: PROGRESS_BADGE[step.state],
    })),
  };
}

export function AccountingWorkspace({ user, forbidden, manager = false }: { user: CurrentUser; forbidden?: string; manager?: boolean }) {
  const { state, reload } = useWorkspaceData(user, accountingDashboardApi.get);
  const data = state.kind === 'ready' ? state.data : null;
  const urgent = data ? data.tasks.filter((task) => task.priority === 1).length : 0;
  const reviewing = data?.tasks.some((task) => task.kind === 'Approve') ?? false;

  const stats: StatItem[] = !data
    ? []
    : manager
    ? [
        { label: 'Chờ phân công', value: String(data.counts.toAssign), hint: 'Chưa có người duyệt', icon: 'users', to: ROUTES.paymentAssignments, alert: data.counts.toAssign > 0 },
        { label: 'Cần sửa', value: String(data.counts.needsFix), hint: 'Sửa · từ chối', icon: 'edit' },
        { label: 'Chờ gửi ký', value: String(data.counts.toSign), hint: 'Đã duyệt', icon: 'mail' },
        { label: 'Chờ phát hành', value: String(data.counts.toIssue), hint: 'Ký hoàn tất', icon: 'check' },
        { label: 'Chưa lập bảng', value: String(data.counts.toCreate), hint: 'Kỳ đã khóa', icon: 'lock' },
      ]
    : [
        { label: 'Cảnh báo giá', value: String(data.counts.priceWarnings), hint: 'Chưa lập được bảng', icon: 'alert', alert: data.counts.priceWarnings > 0 },
        { label: 'Chờ lập bảng', value: String(data.counts.toCreate), hint: 'Kỳ đã khóa', icon: 'lock' },
        { label: 'Cần sửa', value: String(data.counts.needsFix), hint: 'Sửa · từ chối', icon: 'edit' },
        { label: 'Chờ gửi ký', value: String(data.counts.toSign), hint: 'Đã duyệt', icon: 'mail' },
        { label: 'Chờ phát hành', value: String(data.counts.toIssue), hint: 'Ký hoàn tất', icon: 'check' },
      ];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={data
          ? `Bạn có ${data.tasks.length} hồ sơ chờ xử lý, ${reviewing ? 'gồm bước duyệt đầu của bảng thanh toán được giao cho bạn' : `trong đó ${urgent} việc cần xử lý sớm`}.`
          : 'Theo dõi sản lượng đã khóa và bảng thanh toán.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink variant="secondary" to={ROUTES.paymentLookup}>Bảng thanh toán</ButtonLink>
            {user.permissions.has('payments.create') && <ButtonLink to={ROUTES.paymentCreate}>+ Lập bảng thanh toán</ButtonLink>}
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} />
          <TodoOverview tasks={data.tasks}><FirstTaskCard task={data.tasks[0]} /></TodoOverview>
          <DashboardRecordQueue tasks={data.tasks} waiting={data.waiting} showAssignment />
          <div className="dash-main">
            <div className="dash-main__primary">
              <TableCard title="Bảng thanh toán gần đây" subtitle="Tình trạng phê duyệt, ký điện tử và phát hành phân biệt rõ">
                <DataTable columns={STATEMENT_COLUMNS} rows={data.statements} rowKey={(row) => row.id} emptyText="Chưa có bảng thanh toán." />
              </TableCard>
            </div>
            <div className="dash-main__side">
              {data.progress ? (
                <ProgressCard progress={progressOf(data.progress)} />
              ) : (
                <PanelCard title="Tiến độ duyệt và ký"><p className="pending-records__message">Không có bảng thanh toán đang duyệt hoặc đang ký.</p></PanelCard>
              )}
            </div>
          </div>
        </>
      )}
      <PriceTasksCard />
    </>
  );
}
