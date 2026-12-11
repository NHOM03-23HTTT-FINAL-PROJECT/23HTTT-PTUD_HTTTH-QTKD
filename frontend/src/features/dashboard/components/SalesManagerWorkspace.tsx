import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { ContractStatus } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { renewalsApi, type PendingRenewal } from '@/features/contracts/api/renewalsApi';
import { customersApi } from '@/features/customers/api/customersApi';
import type { CustomerStatusDecisionItem } from '@/features/customers/types/customerList';
import { formatDate } from '@/utils/format';
import { salesDashboardApi, type SalesManagerDashboard } from '../api/salesDashboardApi';
import type { StatItem } from '../types/dashboard';
import { ActivityCard, DashboardHeader, PanelCard, StatGrid, TableCard } from './DashboardCards';
import { SuspendedAreasCard } from './SuspendedAreasCard';
import { FirstTaskCard, TaskQueueCard, WaitingCard, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { documentBreakdown } from './workspaceShared';

type StatusRow = SalesManagerDashboard['contractsByStatus'][number];

const STATUS_COLUMNS: Column<StatusRow>[] = [
  { key: 'status', header: 'Trạng thái', render: (row) => <StatusBadge {...CONTRACT_STATUS_BADGE[row.status as ContractStatus]} /> },
  { key: 'count', header: 'Số hợp đồng', width: 160, render: (row) => <strong>{row.count}</strong> },
  {
    key: 'open',
    header: 'Mở danh sách',
    width: 160,
    render: (row) => <ButtonLink to={`${ROUTES.contracts}?status=${row.status}`} variant="ghost">Xem danh sách</ButtonLink>,
  },
];

const DECISION_COLUMNS: Column<CustomerStatusDecisionItem>[] = [
  { key: 'customer', header: 'Khách hàng', render: (row) => row.customerName },
  {
    key: 'type',
    header: 'Quyết định',
    width: 140,
    render: (row) => <StatusBadge label={row.type === 'Suspend' ? 'Tạm ngưng' : 'Kích hoạt lại'} tone={row.type === 'Suspend' ? 'neutral' : 'success'} />,
  },
  { key: 'reason', header: 'Lý do', render: (row) => row.reason || 'Không ghi lý do' },
  { key: 'by', header: 'Người · thời điểm', width: 190, render: (row) => `${row.by} · ${formatDate(row.at)}` },
];

function RecentDecisionsCard({ user }: { user: CurrentUser }) {
  const load = useCallback(() => customersApi.recentStatusDecisions({ userId: user.id, signedInAt: user.signedInAt, size: 5 }), [user.id, user.signedInAt]);
  const { state, reload } = useWorkspaceData(user, load);
  return (
    <TableCard title="Quyết định tạm ngưng / kích hoạt lại khách hàng gần nhất" subtitle="5 quyết định gần nhất kèm lý do" viewAllTo={ROUTES.customers}>
      {state.kind === 'error' ? (
        <div className="pending-records__message">
          <strong>Không tải được dữ liệu</strong>
          <button type="button" className="btn btn--ghost" onClick={reload}>Tải lại</button>
        </div>
      ) : state.kind === 'loading' ? (
        <p className="pending-records__message">Đang tải quyết định…</p>
      ) : (
        <DataTable columns={DECISION_COLUMNS} rows={state.data} rowKey={(row) => `${row.customerCode}:${row.at}`} emptyText="Chưa có quyết định tạm ngưng hoặc kích hoạt lại." />
      )}
    </TableCard>
  );
}

const RENEWAL_COLUMNS: Column<PendingRenewal>[] = [
  { key: 'code', header: 'Đề xuất', width: 130, render: (row) => <Link to={ROUTES.renewalDetail(row.code)}>{row.code}</Link> },
  { key: 'contract', header: 'Hợp đồng', render: (row) => <>{row.contractCode} · {row.customerName}</> },
  { key: 'owner', header: 'Người phụ trách', width: 170, render: (row) => row.ownerName },
  { key: 'end', header: 'Kết thúc mới', width: 120, render: (row) => formatDate(row.newEndDate) },
  { key: 'debt', header: 'Công nợ', width: 150, render: (row) => row.overdueDebt ? <StatusBadge label="Quá hạn" tone="danger" /> : <StatusBadge label="Không quá hạn" tone="success" /> },
];

function PendingRenewalsCard() {
  const [rows, setRows] = useState<PendingRenewal[] | null>(null);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    let active = true;
    renewalsApi.pending().then((next) => active && setRows(next)).catch(() => active && setFailed(true));
    return () => { active = false; };
  }, []);
  return (
    <TableCard title="Đề xuất gia hạn chờ quyết định" subtitle="Quyết định trước khi người phụ trách lập phụ lục gia hạn">
      {failed ? <p className="pending-records__message">Không tải được đề xuất gia hạn.</p>
        : rows === null ? <p className="pending-records__message">Đang tải…</p>
        : rows.length === 0 ? <p className="pending-records__message">Không có đề xuất gia hạn chờ quyết định.</p>
        : <DataTable columns={RENEWAL_COLUMNS} rows={rows} rowKey={(row) => row.code} />}
    </TableCard>
  );
}

export function SalesManagerWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { state, reload } = useWorkspaceData(user, salesDashboardApi.getManager);
  const data = state.kind === 'ready' ? state.data : null;

  const stats: StatItem[] = data
    ? [
        { label: 'HĐ/PL chờ tiếp nhận', value: String(data.counts.pendingAccept), hint: documentBreakdown(data.tasks.filter((task) => task.kind === 'Accept')), icon: 'inbox', to: `${ROUTES.approvalSales}?state=pending-accept`, alert: data.counts.pendingAccept > 0 },
        { label: 'HĐ/PL đang rà soát', value: String(data.counts.reviewing), hint: documentBreakdown(data.tasks.filter((task) => task.kind === 'Review')), icon: 'eye', to: `${ROUTES.approvalSales}?state=reviewing` },
        { label: 'Bảng giá chờ duyệt', value: String(data.counts.priceReview), hint: 'Chờ bạn duyệt', icon: 'list', to: `${ROUTES.priceLists}?trang-thai=cho-toi-xu-ly` },
        { label: 'HĐ/PL ở Pháp chế, BGĐ', value: String(data.counts.laterStep), hint: documentBreakdown(data.waiting.filter((row) => row.kind === 'Review')), icon: 'workflow', to: `${ROUTES.contracts}?status=later-step` },
        { label: 'Hợp đồng sắp hết hạn', value: String(data.counts.expiring), hint: 'Còn tối đa 30 ngày', icon: 'clock', to: `${ROUTES.contracts}?status=expiring`, alert: data.counts.expiring > 0 },
        { label: 'Khách hàng tạm ngưng', value: String(data.counts.suspendedCustomers), hint: 'Chờ xem xét lại', icon: 'pause', to: `${ROUTES.customers}?trang-thai=suspended` },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={data
          ? `Bạn có ${data.tasks.length} hồ sơ chờ rà soát hoặc quyết định; bước Rà soát kinh doanh được giao tự động cho bạn.`
          : 'Theo dõi hồ sơ của phòng và mở nhanh đúng việc cần làm.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink to={ROUTES.contracts} variant="secondary">Danh sách hợp đồng</ButtonLink>
            <ButtonLink to={ROUTES.approvalTracking}>Theo dõi tiến độ</ButtonLink>
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && (
        <>
          <StatGrid stats={stats} />
          <FirstTaskCard task={data.tasks[0]} />
          <TaskQueueCard
            tasks={data.tasks}
            types={['Contract', 'Appendix', 'PriceList', 'CancelRequest', 'WithdrawalRequest']}
            showAssignment
            viewAllTo={ROUTES.approvalSales}
          />
          <WaitingCard rows={data.waiting} />
          <div className="dash-main">
            <div className="dash-main__primary">
              <TableCard title="Hợp đồng của phòng theo trạng thái" subtitle="Mỗi số mở danh sách đã lọc" viewAllTo={ROUTES.contracts}>
                <DataTable columns={STATUS_COLUMNS} rows={data.contractsByStatus} rowKey={(row) => row.status} />
              </TableCard>
              <PendingRenewalsCard />
              <RecentDecisionsCard user={user} />
              <SuspendedAreasCard user={user} />
            </div>
            <div className="dash-main__side">
              {data.suspendedCustomers.length === 0 ? (
                <PanelCard title="Khách hàng tạm ngưng chờ xem xét">
                  <p className="pending-records__message">Phòng không có khách hàng tạm ngưng.</p>
                </PanelCard>
              ) : (
                <ActivityCard
                  title="Khách hàng tạm ngưng chờ xem xét"
                  subtitle="Xem xét và quyết định kích hoạt lại"
                  items={data.suspendedCustomers.map((customer) => ({
                    title: customer.name,
                    meta: `Tạm ngưng${customer.at ? ` ${formatDate(customer.at)}` : ''}${customer.reason ? ` · ${customer.reason}` : ''}`,
                    tone: 'warning',
                  }))}
                />
              )}
            </div>
          </div>
        </>
      )}
    </>
  );
}
