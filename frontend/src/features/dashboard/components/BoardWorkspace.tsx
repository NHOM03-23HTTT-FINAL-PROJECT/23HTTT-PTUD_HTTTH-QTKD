import type { CurrentUser } from '@/app/providers/AuthProvider';
import { Link } from 'react-router-dom';
import { Icon } from '@/components/icon/Icon';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { boardDashboardApi, type BoardDashboard, type BoardDecision, type BoardPendingContract, type BoardUnassigned } from '../api/boardDashboardApi';
import { OutputUnlockQueueCard } from '@/features/outputs/components/OutputUnlockQueueCard';
import type { SalesProgressState } from '../api/salesDashboardApi';
import type { ActivityItem, Badge, ContractProgress, StatItem } from '../types/dashboard';
import { WorkloadCard } from './assignmentShared';
import { ActivityCard, PanelCard, ProgressCard, TableCard } from './DashboardCards';
import { DashboardRecordQueue, FirstTaskCard, WorkspaceNotices, useWorkspaceData } from './WorkQueue';
import { CodeLink, documentBreakdown } from './workspaceShared';
import './SalesOverview.css';

const LEGAL_BADGE: Record<BoardDecision, { label: string; tone: BadgeTone }> = {
  Approve: { label: 'Đạt', tone: 'success' },
  RequestRevision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Reject: { label: 'Từ chối', tone: 'danger' },
};

const RESULT: Record<BoardDecision, { label: string; tone: ActivityItem['tone'] }> = {
  Approve: { label: 'Đã phê duyệt', tone: 'success' },
  RequestRevision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Reject: { label: 'Từ chối', tone: 'danger' },
};

const CONTRACT_COLUMNS: Column<BoardPendingContract>[] = [
  { key: 'code', header: 'Mã', width: 120, render: (row) => <CodeLink code={row.code} to={approvalReviewPath(row.id, 'board')} /> },
  { key: 'customer', header: 'Khách hàng', render: (row) => row.customer },
  { key: 'value', header: 'Giá trị', width: 140, align: 'end', render: (row) => (row.value ? formatMoney(row.value) : '—') },
  {
    key: 'legal',
    header: 'Kết luận pháp lý',
    render: (row) => (row.legalDecision ? (
      <div className="cell-stack">
        <StatusBadge {...LEGAL_BADGE[row.legalDecision]} />
        {row.legalNote && <span className="cell-stack__secondary">{row.legalNote}</span>}
      </div>
    ) : 'Chưa có kết luận'),
  },
];

const PROGRESS_BADGE: Record<SalesProgressState, Badge> = {
  done: { label: 'Đã duyệt', tone: 'success' },
  reviewing: { label: 'Đang xử lý', tone: 'accent' },
  'pending-accept': { label: 'Chờ tiếp nhận', tone: 'info' },
  unassigned: { label: 'Chờ phân công', tone: 'warning' },
  waiting: { label: 'Chờ', tone: 'neutral' },
};

function progressOf(data: NonNullable<BoardDashboard['progress']>): ContractProgress {
  return {
    code: data.code,
    customer: data.customer,
    steps: data.steps.map((step) => ({
      title: step.label,
      meta: step.person ? `${step.person}${step.at ? ` · ${formatDate(step.at)}` : ''}` : 'Chưa đến lượt',
      state: step.state === 'done' ? 'done' : step.state === 'waiting' ? 'waiting' : 'current',
      badge: PROGRESS_BADGE[step.state],
    })),
  };
}

const RESULT_TITLE = 'Kết quả phê duyệt gần nhất';

function unassignedColumns(): Column<BoardUnassigned>[] {
  const target = (row: BoardUnassigned) => row.recordType === 'PriceList'
    ? ROUTES.priceListDetail(row.code)
    : `${ROUTES.approvalAssignments}?${new URLSearchParams({ 'ho-so': row.id })}`;
  return [
    { key: 'code', header: 'Mã', width: 125, render: (row) => <CodeLink code={row.code} to={target(row)} /> },
    { key: 'customer', header: 'Khách hàng', render: (row) => row.customer },
    { key: 'type', header: 'Loại', width: 120, render: (row) => row.recordLabel },
    { key: 'value', header: 'Giá trị', width: 140, align: 'end', render: (row) => (row.value ? formatMoney(row.value) : '—') },
    { key: 'since', header: 'Đến bước lúc', width: 120, render: (row) => formatDate(row.since) },
  ];
}

type OverviewRow = { label: string; total: number; detail: string };

const CONTRACT_OVERVIEW: [string, string[]][] = [
  ['Nháp', ['Draft']],
  ['Đang duyệt', ['Submitted', 'UnderReview']],
  ['Yêu cầu chỉnh sửa', ['RevisionRequested']],
  ['Đã duyệt', ['Approved']],
  ['Đang ký', ['Signing']],
  ['Có hiệu lực', ['Active', 'Signed']],
  ['Hết hiệu lực', ['Expired']],
  ['Bị từ chối', ['Rejected']],
  ['Đã hủy', ['Cancelled']],
];

function overviewRows(overview: BoardDashboard['overview']): OverviewRow[] {
  const row = (label: string, group: BoardDashboard['overview'][number]['group'], parts: [string, string[]][]): OverviewRow => {
    const counted = parts.map(([name, keys]) => ({
      name,
      count: overview.filter((item) => item.group === group && keys.includes(item.key)).reduce((sum, item) => sum + item.count, 0),
    }));
    return {
      label,
      total: counted.reduce((sum, item) => sum + item.count, 0),
      detail: counted.filter((item) => item.count > 0).map((item) => `${item.name} ${item.count}`).join(' · ') || '—',
    };
  };
  return [
    row('Hợp đồng theo trạng thái', 'Contract', CONTRACT_OVERVIEW),
    row('Bảng giá chờ duyệt', 'PriceList', [['Chờ Trưởng phòng Kinh doanh', ['1']], ['Chờ Ban Giám đốc', ['2']]]),
    row('Bảng thanh toán chờ duyệt hoặc ký', 'Payment', [['Chờ duyệt', ['Submitted']], ['Đang ký', ['Signing']]]),
  ];
}

const OVERVIEW_COLUMNS: Column<OverviewRow>[] = [
  { key: 'label', header: 'Chỉ tiêu', width: 260, render: (row) => row.label },
  { key: 'total', header: 'Số lượng', width: 110, render: (row) => <strong>{row.total}</strong> },
  { key: 'detail', header: 'Chi tiết', render: (row) => row.detail },
];

export function BoardWorkspace({ user, forbidden, chair = false }: { user: CurrentUser; forbidden?: string; chair?: boolean }) {
  const { state, reload } = useWorkspaceData(user, boardDashboardApi.get);
  const data = state.kind === 'ready' ? state.data : null;
  const month = new Date(data?.generatedAt ?? Date.now());

  const isDocument = (row: { recordType: string }) => row.recordType === 'Contract' || row.recordType === 'Appendix';
  const documents = (kind: string) => data?.tasks.filter((task) => task.kind === kind && isDocument(task)) ?? [];
  const accepting = documents('Accept');
  const approving = documents('Approve');
  const signing = documents('Sign');
  const unassignedDocuments = data?.unassigned.filter(isDocument) ?? [];
  const unassignedPrices = data?.unassigned.filter((row) => row.recordType === 'PriceList').length ?? 0;
  const priceApprovals = data?.tasks.filter((task) => task.kind === 'Approve' && task.recordType === 'PriceList').length ?? 0;
  const monthLabel = `Tháng ${month.getMonth() + 1}/${month.getFullYear()}`;
  const thisMonth = `${ROUTES.approvalBoardDone}?period=month`;

  const workStats: StatItem[] = data
    ? [
        { label: 'HĐ/PL chờ tiếp nhận', value: String(accepting.length), hint: documentBreakdown(accepting), icon: 'inbox', to: `${ROUTES.approvalBoard}?state=pending-accept` },
        { label: 'HĐ/PL đang phê duyệt', value: String(approving.length), hint: documentBreakdown(approving), icon: 'eye', to: `${ROUTES.approvalBoard}?state=reviewing` },
        { label: 'Bảng giá chờ duyệt', value: String(priceApprovals), hint: 'Chờ tôi duyệt', icon: 'list', to: `${ROUTES.priceLists}?trang-thai=cho-toi-xu-ly` },
        { label: 'HĐ/PL chờ tôi ký', value: String(signing.length), hint: documentBreakdown(signing), icon: 'edit', to: `${ROUTES.signingInbox}?ready=true`, alert: !chair && signing.length > 0 },
        { label: 'Đã phê duyệt trong tháng', value: String(data.counts.approvedThisMonth), hint: monthLabel, icon: 'check', to: `${thisMonth}&result=Approve` },
      ]
    : [];
  const stats: StatItem[] = !data
    ? []
    : chair
      ? [
          { label: 'HĐ/PL chờ phân công', value: String(unassignedDocuments.length), hint: documentBreakdown(unassignedDocuments), icon: 'users', to: ROUTES.approvalAssignments, alert: unassignedDocuments.length > 0 },
          { label: 'Bảng giá chờ phân công', value: String(unassignedPrices), hint: 'Chưa có người duyệt', icon: 'users', to: `${ROUTES.priceLists}?trang-thai=cho-phan-cong`, alert: unassignedPrices > 0 },
          ...workStats,
        ]
      : [...workStats, { label: 'Đang yêu cầu sửa hoặc bị từ chối', value: String(data.counts.negativeThisMonth), hint: monthLabel, icon: 'alert', to: `${thisMonth}&result=open` }];

  return (
    <div className="sales-overview">
      <header className="page-header">
        <div className="page-header__title">
          <h1>Tổng quan Ban Giám đốc</h1>
          {data && <p>{new Intl.DateTimeFormat('vi-VN', { dateStyle: 'full', timeZone: 'Asia/Ho_Chi_Minh' }).format(month)}</p>}
        </div>
      </header>
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {data && <>
        <div className="sales-overview__stats">{stats.map(stat => {
          const content = <>
            <div className="sales-overview__heading"><span>{stat.label}</span>{stat.icon && <Icon name={stat.icon} size={16} />}</div>
            <strong className="sales-overview__value" data-tone={stat.alert ? 'warning' : undefined}>{stat.value}</strong>
            <p>{stat.hint}</p>
          </>;
          return stat.to
            ? <Link key={stat.label} className="sales-overview__panel stat-card--link" to={stat.to}>{content}</Link>
            : <section key={stat.label} className="sales-overview__panel">{content}</section>;
        })}</div>
        {data.tasks[0] && <FirstTaskCard task={data.tasks[0]} />}
        <DashboardRecordQueue tasks={data.tasks} waiting={data.waiting} showAssignment />
      </>}
      {!forbidden && user.permissions.has('outputs.view') && user.permissions.has('outputs.unlock.decide') && <OutputUnlockQueueCard />}
      {data && (
        <>
          {chair ? (
            <>
              <TableCard title="Hồ sơ chờ phân công" subtitle="Hồ sơ đến bước Phê duyệt, chưa có người được giao" viewAllTo={ROUTES.approvalAssignments}>
                <DataTable openRowLink columns={unassignedColumns()} rows={data.unassigned} rowKey={(row) => row.id} emptyText="Không có hồ sơ chờ phân công." />
              </TableCard>
              <WorkloadCard user={user} stepKey="board" title="Khối lượng phê duyệt theo người" subtitle="Thành viên Ban Giám đốc đang hoạt động" doingLabel="Đang phê duyệt" />
              <TableCard title="Tổng quan toàn công ty" subtitle="Số hợp đồng theo trạng thái và hồ sơ cần quyết định" viewAllTo={ROUTES.contracts}>
                <DataTable columns={OVERVIEW_COLUMNS} rows={overviewRows(data.overview)} rowKey={(row) => row.label} />
              </TableCard>
            </>
          ) : (
            <div className="dash-main">
              <div className="dash-main__primary">
                <TableCard title="Hợp đồng chờ phê duyệt" subtitle="Giao cho tôi" viewAllTo={ROUTES.approvalBoard}>
                  <DataTable openRowLink columns={CONTRACT_COLUMNS} rows={data.pendingContracts} rowKey={(row) => row.id} emptyText="Bạn không có hợp đồng nào cần phê duyệt." />
                </TableCard>
                {data.results.length > 0 ? (
                  <ActivityCard
                    title={RESULT_TITLE}
                    subtitle="5 kết quả gần nhất của tôi"
                    items={data.results.map((item) => ({
                      title: `${item.code} · ${item.customer} · ${RESULT[item.decision].label}`,
                      meta: `${item.comment ? `${item.comment} · ` : ''}${formatDateTime(item.at)}`,
                      tone: RESULT[item.decision].tone,
                    }))}
                  />
                ) : (
                  <PanelCard title={RESULT_TITLE}><p className="pending-records__message">Bạn chưa có kết quả phê duyệt.</p></PanelCard>
                )}
              </div>
              <div className="dash-main__side">
                {data.progress ? (
                  <ProgressCard progress={progressOf(data.progress)} />
                ) : (
                  <PanelCard title="Tiến độ phê duyệt"><p className="pending-records__message">Không có hợp đồng đang chờ bạn phê duyệt.</p></PanelCard>
                )}
              </div>
            </div>
          )}
        </>
      )}
    </div>
  );
}
