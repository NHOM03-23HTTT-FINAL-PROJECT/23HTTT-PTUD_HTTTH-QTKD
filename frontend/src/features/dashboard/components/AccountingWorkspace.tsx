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
import { FirstTaskCard, DashboardRecordQueue, WorkspaceNotices, useWorkspaceData } from './WorkQueue';
import { Stack } from './workspaceShared';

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

export function AccountingWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const canView = user.permissions.has('payments.view');
  const canCreate = user.permissions.has('payments.create');
  const manager = user.primaryRole.code === 'TP_KTOAN';
  const usesDashboard = !manager && user.permissions.has('outputs.view');
  const { state, reload } = useWorkspaceData(user, accountingDashboardApi.get, usesDashboard);
  const data = usesDashboard && state.kind === 'ready' ? state.data : null;

  const stats: StatItem[] = data
    ? [
        { label: 'Cảnh báo giá', value: String(data.counts.priceWarnings), hint: 'Chưa lập được bảng', icon: 'alert', alert: data.counts.priceWarnings > 0 },
        { label: 'Chờ lập bảng', value: String(data.counts.toCreate), hint: 'Kỳ đã khóa', icon: 'lock' },
        { label: 'Cần sửa', value: String(data.counts.needsFix), hint: 'Sửa · từ chối', icon: 'edit' },
        { label: 'Chờ gửi ký', value: String(data.counts.toSign), hint: 'Đã duyệt', icon: 'mail' },
        { label: 'Chờ phát hành', value: String(data.counts.toIssue), hint: 'Ký hoàn tất', icon: 'check' },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        customActions={
          <>
            {canView && <ButtonLink variant="secondary" to={ROUTES.payments}>Bảng thanh toán</ButtonLink>}
            {canView && manager && user.permissions.has('approvals.assign') &&
              <ButtonLink variant="secondary" to={ROUTES.paymentAssignments}>Bảng chờ phân công</ButtonLink>}
            {canView && user.permissions.has('approvals.approve') &&
              <ButtonLink variant="secondary" to={`${ROUTES.payments}?view=approval`}>Duyệt thanh toán</ButtonLink>}
            {canCreate && <ButtonLink to={ROUTES.paymentCreate}>Lập bảng thanh toán</ButtonLink>}
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={usesDashboard ? state : undefined} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} />
          <FirstTaskCard task={data.tasks[0]} />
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
      {!manager && <PriceTasksCard />}
    </>
  );
}
