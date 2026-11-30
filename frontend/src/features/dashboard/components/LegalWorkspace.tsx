import type { CurrentUser } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import { approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { legalDashboardApi, type LegalDashboard, type LegalPendingDocument } from '../api/legalDashboardApi';
import type { WorkTask } from '../types/workQueue';
import type { ActivityItem, StatItem } from '../types/dashboard';
import { useSelfAssign, WorkloadCard } from './assignmentShared';
import { ActivityCard, DashboardHeader, PanelCard, StatGrid, TableCard } from './DashboardCards';
import { FirstTaskCard, TaskQueueCard, type SelfAssign, WaitingCard, WorkspaceNotices, useWorkspaceData, workspaceMeta } from './WorkQueue';
import { CodeLink, documentBreakdown, waitingDays } from './workspaceShared';

const DOCUMENT_LABEL: Record<string, string> = {
  Contract: 'Hợp đồng',
  Appendix: 'Phụ lục',
  CancellationAgreement: 'Thỏa thuận hủy',
  TerminationRecord: 'Biên bản chấm dứt',
};

const CONCLUSION: Record<LegalDashboard['conclusions'][number]['decision'], { label: string; tone: ActivityItem['tone'] }> = {
  Approve: { label: 'Đạt, chuyển Ban Giám đốc', tone: 'success' },
  RequestRevision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Reject: { label: 'Từ chối', tone: 'danger' },
};

const PENDING_COLUMNS: Column<LegalPendingDocument>[] = [
  { key: 'code', header: 'Mã', width: 125, render: (row) => <CodeLink code={row.code} to={approvalReviewPath(row.id, 'legal')} /> },
  { key: 'customer', header: 'Khách hàng', render: (row) => row.customer },
  { key: 'value', header: 'Giá trị', width: 140, align: 'end', render: (row) => (row.value ? formatMoney(row.value) : '—') },
  { key: 'type', header: 'Loại', width: 130, render: (row) => DOCUMENT_LABEL[row.documentType] },
  { key: 'assigned', header: 'Giao lúc · chờ', width: 170, render: (row) => `${formatDate(row.assignedAt)} · ${waitingDays(row.assignedAt)} ngày` },
  {
    key: 'action',
    header: 'Thao tác',
    width: 110,
    align: 'end',
    render: (row) => <ButtonLink to={approvalReviewPath(row.id, 'legal')} variant="secondary">{row.reviewing ? 'Rà soát' : 'Tiếp nhận'}</ButtonLink>,
  },
];

const CONCLUSION_TITLE = 'Kết luận pháp lý gần nhất';

function ConclusionsCard({ conclusions }: { conclusions: LegalDashboard['conclusions'] }) {
  return conclusions.length > 0 ? (
    <ActivityCard
      title={CONCLUSION_TITLE}
      subtitle="5 kết luận gần nhất của tôi"
      items={conclusions.map((item) => ({
        title: `${item.code} · ${CONCLUSION[item.decision].label}`,
        meta: `${item.comment ? `${item.comment} · ` : ''}${formatDateTime(item.at)}`,
        tone: CONCLUSION[item.decision].tone,
      }))}
    />
  ) : (
    <PanelCard title={CONCLUSION_TITLE}><p className="pending-records__message">Bạn chưa có kết luận pháp lý.</p></PanelCard>
  );
}

function unassignedColumns(selfAssign: SelfAssign): Column<WorkTask>[] {
  return [
    { key: 'code', header: 'Mã', width: 125, render: (row) => <CodeLink code={row.code} to={ROUTES.approvalAssignments} /> },
    { key: 'customer', header: 'Khách hàng', render: (row) => row.subject },
    { key: 'type', header: 'Loại', width: 120, render: (row) => row.recordLabel },
    { key: 'approved', header: 'KD chấp thuận lúc', width: 160, render: (row) => `${formatDate(row.since)} · ${row.waitDays} ngày` },
    {
      key: 'action',
      header: 'Thao tác',
      width: 210,
      render: (row) => (
        <div className="queue-actions">
          <ButtonLink to={ROUTES.approvalAssignments} variant="secondary">Phân công</ButtonLink>
          <Button variant="ghost" disabled={selfAssign.busyRef !== null} onClick={() => selfAssign.run(row)}>
            {selfAssign.busyRef === row.ref ? 'Đang nhận…' : 'Tự nhận'}
          </Button>
        </div>
      ),
    },
  ];
}

export function LegalWorkspace({ user, forbidden, manager = false }: { user: CurrentUser; forbidden?: string; manager?: boolean }) {
  const { state, reload } = useWorkspaceData(user, legalDashboardApi.get);
  const { selfAssign, notice } = useSelfAssign(user, 'legal', reload);
  const data = state.kind === 'ready' ? state.data : null;
  const month = new Date(data?.generatedAt ?? Date.now());

  const unassigned = data?.tasks.filter((task) => task.kind === 'Unassigned') ?? [];

  const monthLabel = `${manager ? 'Của tôi · ' : ''}Tháng ${month.getMonth() + 1}/${month.getFullYear()}`;
  const breakdown = (kind: string) => documentBreakdown(data?.tasks.filter((task) => task.kind === kind) ?? []);
  const reviewedThisMonth = `${ROUTES.approvalLegalDone}?period=month`;
  const stats: StatItem[] = data
    ? [
        ...(manager
          ? [{ label: 'Hồ sơ chờ phân công', value: String(data.counts.pendingAssign), hint: documentBreakdown(unassigned), icon: 'users' as const, to: ROUTES.approvalAssignments, alert: data.counts.pendingAssign > 0 }]
          : []),
        { label: 'Hồ sơ chờ tiếp nhận', value: String(data.counts.pendingAccept), hint: breakdown('Accept'), icon: 'inbox', to: `${ROUTES.approvalLegal}?state=pending-accept`, alert: !manager && data.counts.pendingAccept > 0 },
        { label: 'Hồ sơ đang rà soát', value: String(data.counts.reviewing), hint: breakdown('Review'), icon: 'eye', to: `${ROUTES.approvalLegal}?state=reviewing` },
        { label: 'Đã kết luận trong tháng', value: String(data.counts.reviewedThisMonth), hint: monthLabel, icon: 'file', to: reviewedThisMonth },
        { label: 'Đạt, chuyển Ban Giám đốc', value: String(data.counts.approvedThisMonth), hint: monthLabel, icon: 'check', to: `${reviewedThisMonth}&result=approve` },
        { label: 'Đang yêu cầu sửa hoặc bị từ chối', value: String(data.counts.negativeThisMonth), hint: monthLabel, icon: 'alert', to: `${reviewedThisMonth}&result=open` },
      ]
    : [];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={!data
          ? 'Theo dõi hồ sơ rà soát pháp lý.'
          : manager
            ? `Bạn có ${data.tasks.length} hồ sơ chờ xử lý: ${data.counts.pendingAssign} hồ sơ đang chờ bạn phân công người rà soát pháp lý.`
            : `Bạn có ${data.tasks.length} hồ sơ được giao rà soát pháp lý; hồ sơ chờ phân công nằm ở mục chờ người khác.`}
        meta={workspaceMeta(user)}
        customActions={
          <>
            {manager
              ? <ButtonLink to={ROUTES.approvalAssignments} variant="secondary">Phân công người duyệt</ButtonLink>
              : <ButtonLink to={ROUTES.approvalLegalDone} variant="secondary">Đã rà soát</ButtonLink>}
            <ButtonLink to={ROUTES.approvalLegal}>Chờ rà soát pháp lý</ButtonLink>
          </>
        }
      />
      <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
      {notice && <Alert tone={notice.tone} title={notice.message} />}
      {data && (
        <>
          <StatGrid stats={stats} compact />
          <FirstTaskCard task={data.tasks[0]} />
          <TaskQueueCard tasks={data.tasks} types={['Contract', 'Appendix', 'TerminationDocument']} showAssignment selfAssign={selfAssign} viewAllTo={ROUTES.approvalLegal} />
          <WaitingCard rows={data.waiting} />
          {manager ? (
            <div className="dash-main">
              <div className="dash-main__primary">
                <TableCard title="Hồ sơ chờ phân công" subtitle="Hồ sơ vừa được Trưởng phòng Kinh doanh chấp thuận" viewAllTo={ROUTES.approvalAssignments}>
                  <DataTable columns={unassignedColumns(selfAssign)} rows={unassigned} rowKey={(row) => row.ref ?? row.code} emptyText="Không có hồ sơ chờ phân công." />
                </TableCard>
                <WorkloadCard user={user} stepKey="legal" title="Khối lượng rà soát theo người" subtitle="Nhân sự Pháp chế đang hoạt động · chọn người ít việc" doingLabel="Đang rà soát" />
              </div>
              <div className="dash-main__side">
                <ConclusionsCard conclusions={data.conclusions} />
              </div>
            </div>
          ) : (
            <>
              <TableCard title="Hợp đồng chờ rà soát pháp lý" subtitle="Hồ sơ được giao cho tôi" viewAllTo={ROUTES.approvalLegal}>
                <DataTable columns={PENDING_COLUMNS} rows={data.pendingDocuments} rowKey={(row) => row.id} emptyText="Bạn không có hồ sơ nào cần rà soát pháp lý." />
              </TableCard>
              <ConclusionsCard conclusions={data.conclusions} />
            </>
          )}
        </>
      )}
    </>
  );
}
