import { useEffect, useState } from 'react';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import { approvalApi, approvalReviewPath, type AssignmentItem, type AssignmentWorkload } from '@/features/contracts/api/approvalApi';
import { ContractActionError } from '@/features/contracts/types/contract';
import type { ApprovalDecision, ApprovalStepKey } from '@/features/contracts/types/contract';
import { DECISION_LABELS } from '@/features/contracts/utils/contractStatus';
import { formatDateTime, formatMoney } from '@/utils/format';
import type { ActivityItem, StatItem } from '../types/dashboard';
import { PriceTasksCard } from './PriceTasksCard';
import { ActionQueueCard, ActivityCard, DashboardHeader, PanelCard, QuickLinksCard, type QueueTab, StatGrid } from './DashboardCards';
import { CodeLink, LOADING, LoadState, Stack, waitingDays } from './workspaceShared';

/** Kết luận pháp lý tóm tắt của hồ sơ, hiển thị cho Ban Giám đốc khi phê duyệt. */
function legalSummary(steps: { key: string; decision: ApprovalDecision | null }[]): string {
  const step = steps.find((item) => item.key === 'legal');
  if (!step?.decision) return 'Chưa có kết luận';
  return DECISION_LABELS[step.decision];
}

type LegalDashboardRow = {
  code: string;
  title: string;
  customerName: string;
  value: number;
  assignedAt: string;
  state: 'pending-accept' | 'reviewing';
  to: string;
  verb: string;
  /** Kết luận pháp lý tóm tắt, chỉ dùng cho bước Phê duyệt của Ban Giám đốc. */
  legalSummary?: string;
  decision?: ApprovalDecision;
  decidedAt?: string;
};

export const LEGAL_STAFF_QUICK_LINKS = [
  { label: 'Chờ rà soát pháp lý', icon: 'shield' as const, to: ROUTES.approvalLegal },
  { label: 'Đã rà soát', icon: 'check' as const, to: ROUTES.approvalLegalDone },
  { label: 'Danh sách hợp đồng', icon: 'file' as const, to: ROUTES.contracts },
  { label: 'Theo dõi tiến độ', icon: 'clock' as const, to: ROUTES.approvalTracking },
];

export const LEGAL_MANAGER_QUICK_LINKS = [
  { label: 'Phân công người duyệt', icon: 'users' as const, to: ROUTES.approvalAssignments },
  ...LEGAL_STAFF_QUICK_LINKS,
];

type LegalAssignmentRow = {
  item: AssignmentItem;
  code: string;
  title: string;
  customerName: string;
  approvedAt: string;
};

const workloadColumns = (doing: string): Column<AssignmentWorkload>[] => [
  { key: 'name', header: 'Nhân sự', render: (row) => <Stack primary={row.name} secondary={row.title} /> },
  { key: 'pending', header: 'Chờ tiếp nhận', width: 130, align: 'end', render: (row) => row.pendingAccept },
  { key: 'reviewing', header: doing, width: 130, align: 'end', render: (row) => row.reviewing },
];

const LEGAL_COLUMNS: Column<LegalDashboardRow>[] = [
  { key: 'code', header: 'Mã hợp đồng', width: 120, render: (row) => <CodeLink code={row.code} to={row.to} /> },
  { key: 'title', header: 'Tên hợp đồng · Khách hàng', render: (row) => <Stack primary={row.title} secondary={row.customerName} /> },
  { key: 'value', header: 'Giá trị', width: 130, align: 'end', render: (row) => formatMoney(row.value) },
  { key: 'assigned', header: 'Thời điểm giao', width: 145, render: (row) => formatDateTime(row.assignedAt) },
  { key: 'waiting', header: 'Đã chờ', width: 85, render: (row) => `${waitingDays(row.assignedAt)} ngày` },
  {
    key: 'action',
    header: '',
    width: 100,
    align: 'end',
    render: (row) => <ButtonLink to={row.to}>{row.state === 'pending-accept' ? 'Tiếp nhận' : row.verb}</ButtonLink>,
  },
];

const BOARD_COLUMNS: Column<LegalDashboardRow>[] = [
  ...LEGAL_COLUMNS.slice(0, 3),
  { key: 'legal', header: 'Kết luận pháp lý', width: 150, render: (row) => row.legalSummary ?? '—' },
  ...LEGAL_COLUMNS.slice(3),
];

type ReviewConfig = {
  prev: ApprovalStepKey;
  queueTo: string;
  doneTo: string;
  verb: string;
  verbLower: string;
  doingLabel: string;
  doneLabel: string;
  approvedLabel: string;
  headerAssign: string;
  headerMine: string;
  subtitleAssign: string;
  subtitleMine: string;
  emptyAssign: string;
  emptyMine: string;
  workloadTitle: string;
  noStaff: string;
  recentTitle: string;
  noRecent: string;
  monthError: string;
};

const REVIEW_CONFIG: Record<'legal' | 'board', ReviewConfig> = {
  legal: {
    prev: 'sales',
    queueTo: ROUTES.approvalLegal,
    doneTo: ROUTES.approvalLegalDone,
    verb: 'Rà soát',
    verbLower: 'rà soát',
    doingLabel: 'Đang rà soát',
    doneLabel: 'Đã rà soát trong tháng',
    approvedLabel: 'TP Kinh doanh chấp thuận',
    headerAssign: 'Phân công hồ sơ và theo dõi khối lượng rà soát của Phòng Pháp chế.',
    headerMine: 'Rà soát các hợp đồng được giao và theo dõi kết luận pháp lý của bạn.',
    subtitleAssign: 'Phân công hồ sơ mới, rồi xử lý hồ sơ được giao cho bạn · chờ lâu nhất ở trên cùng',
    subtitleMine: 'Các bước Rà soát pháp lý được giao cho bạn · chờ lâu nhất ở trên cùng',
    emptyAssign: 'Không có hồ sơ đang chờ phân công rà soát pháp lý.',
    emptyMine: 'Bạn không có hợp đồng nào cần rà soát pháp lý.',
    workloadTitle: 'Khối lượng rà soát theo người',
    noStaff: 'Chưa có nhân sự Pháp chế đang hoạt động.',
    recentTitle: '5 kết luận pháp lý gần nhất',
    noRecent: 'Bạn chưa có kết luận pháp lý.',
    monthError: 'Không tải được số liệu rà soát trong tháng',
  },
  board: {
    prev: 'legal',
    queueTo: ROUTES.approvalBoard,
    doneTo: '/phe-duyet/lich-su',
    verb: 'Phê duyệt',
    verbLower: 'phê duyệt',
    doingLabel: 'Đang phê duyệt',
    doneLabel: 'Đã phê duyệt trong tháng',
    approvedLabel: 'Pháp chế chấp thuận',
    headerAssign: 'Phân công bước Phê duyệt và theo dõi khối lượng của Ban Giám đốc.',
    headerMine: 'Phê duyệt các hợp đồng được giao và theo dõi kết quả của bạn.',
    subtitleAssign: 'Phân công hồ sơ mới, rồi xử lý hồ sơ được giao cho bạn · chờ lâu nhất ở trên cùng',
    subtitleMine: 'Các bước Phê duyệt được giao cho bạn · chờ lâu nhất ở trên cùng',
    emptyAssign: 'Không có hồ sơ đang chờ phân công phê duyệt.',
    emptyMine: 'Bạn không có hợp đồng nào cần phê duyệt.',
    workloadTitle: 'Khối lượng phê duyệt theo người',
    noStaff: 'Chưa có thành viên Ban Giám đốc đang hoạt động.',
    recentTitle: '5 kết quả phê duyệt gần nhất',
    noRecent: 'Bạn chưa có kết quả phê duyệt.',
    monthError: 'Không tải được số liệu phê duyệt trong tháng',
  },
};

export const BOARD_MEMBER_QUICK_LINKS = [
  { label: 'Hồ sơ chờ phê duyệt', icon: 'shield' as const, to: ROUTES.approvalBoard },
  { label: 'Lịch sử phê duyệt', icon: 'history' as const, to: '/phe-duyet/lich-su' },
  { label: 'Danh sách hợp đồng', icon: 'file' as const, to: ROUTES.contracts },
  { label: 'Theo dõi tiến độ', icon: 'clock' as const, to: ROUTES.approvalTracking },
];

export const BOARD_CHAIR_QUICK_LINKS = [
  { label: 'Phân công người duyệt', icon: 'users' as const, to: ROUTES.approvalAssignments },
  ...BOARD_MEMBER_QUICK_LINKS,
];

function inCurrentMonth(value?: string): boolean {
  if (!value) return false;
  const date = new Date(value);
  const current = new Date();
  return date.getFullYear() === current.getFullYear() && date.getMonth() === current.getMonth();
}

/**
 * UC-CHUNG-07 A6, A7 (Pháp chế) và A8, A9 (Ban Giám đốc): cùng một bố cục "Việc cần làm", chỉ lấy bước được giao
 * cho chính người dùng; trưởng bộ phận (manager) có thêm phân công và khối lượng theo người.
 */
export function ReviewWorkspace({
  stepKey = 'legal',
  user,
  forbidden,
  manager = false,
}: {
  user: CurrentUser;
  forbidden?: string;
  manager?: boolean;
  stepKey?: 'legal' | 'board';
}) {
  const cfg = REVIEW_CONFIG[stepKey];
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [current, setCurrent] = useState<LoadState<LegalDashboardRow[]>>(LOADING);
  const [done, setDone] = useState<LoadState<LegalDashboardRow[]>>(LOADING);
  const [assignments, setAssignments] = useState<LoadState<AssignmentItem[]>>(manager ? LOADING : { kind: 'ready', data: [] });
  const [workload, setWorkload] = useState<LoadState<AssignmentWorkload[]>>(manager ? LOADING : { kind: 'ready', data: [] });
  const [assigningId, setAssigningId] = useState<string | null>(null);
  const [assignmentNotice, setAssignmentNotice] = useState<{ tone: 'success' | 'danger'; message: string } | null>(null);

  useEffect(() => {
    let active = true;
    setCurrent(LOADING);
    setDone(LOADING);
    if (manager) {
      setAssignments(LOADING);
      setWorkload(LOADING);
    }

    const load = async (completed: boolean): Promise<LegalDashboardRow[]> => {
      const documents = await approvalApi.inbox(stepKey, completed);
      return documents.map((document) => {
        const step = document.steps.find((item) => item.key === stepKey && item.assigneeId === user.id);
        return {
          code: document.code || document.id,
          title: document.title,
          customerName: document.customerName,
          value: document.value,
          assignedAt: step?.assignedAt ?? document.submittedAt,
          state: step?.state === 'reviewing' ? 'reviewing' : 'pending-accept',
          verb: cfg.verb,
          legalSummary: stepKey === 'board' ? legalSummary(document.steps) : undefined,
          to: approvalReviewPath(document.id, stepKey),
          decision: step?.decision ?? undefined,
          decidedAt: step?.decidedAt ?? undefined,
        };
      });
    };

    const sessionEnded = (error: unknown) => {
      if (!(error instanceof ContractActionError) || error.code !== 'SESSION_ENDED') return false;
      endSession(error.sessionStatus ?? 'expired');
      return true;
    };
    load(false).then((data) => active && setCurrent({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setCurrent({ kind: 'error' }));
    load(true).then((data) => active && setDone({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setDone({ kind: 'error' }));
    if (manager) {
      approvalApi.assignments().then((data) => active && setAssignments({ kind: 'ready', data })).catch(() => active && setAssignments({ kind: 'error' }));
      approvalApi.assignmentWorkload(stepKey).then((data) => active && setWorkload({ kind: 'ready', data })).catch(() => active && setWorkload({ kind: 'error' }));
    }
    return () => { active = false; };
  }, [endSession, manager, retry, stepKey, user.id, user.signedInAt]);

  const retryAll = () => setRetry((value) => value + 1);
  const currentRows = current.kind === 'ready' ? current.data : [];
  const doneRows = done.kind === 'ready' ? done.data : [];
  const pendingAccept = currentRows.filter((row) => row.state === 'pending-accept');
  const reviewing = currentRows.filter((row) => row.state === 'reviewing');
  const completedThisMonth = doneRows.filter((row) => inCurrentMonth(row.decidedAt));
  const negativeThisMonth = completedThisMonth.filter((row) => row.decision === 'revision' || row.decision === 'reject');
  const assignmentRows: LegalAssignmentRow[] = (assignments.kind === 'ready' ? assignments.data : []).flatMap((item) => {
    const legalStep = item.document.steps.find((step) => step.key === stepKey && item.managedSteps.includes(stepKey));
    if (!legalStep) return [];
    const salesStep = item.document.steps.find((step) => step.key === cfg.prev);
    return [{
      item,
      code: item.document.code || item.document.id,
      title: item.document.title,
      customerName: item.document.customerName,
      approvedAt: salesStep?.decidedAt ?? item.document.submittedAt,
    }];
  });
  const [tabChoice, setTabChoice] = useState<string | null>(null);
  const tab = tabChoice ?? (manager && assignmentRows.length > 0 ? 'assign' : 'all');
  const queueRows = tab === 'all' ? currentRows : currentRows.filter((row) => row.state === tab);
  const assignReady = assignments.kind === 'ready';
  const currentReady = current.kind === 'ready';
  const oldestRow = [...currentRows].sort((x, y) => Date.parse(x.assignedAt) - Date.parse(y.assignedAt))[0];
  const tabs: QueueTab[] = [
    ...(manager ? [{ key: 'assign', label: 'Chờ phân công', count: assignReady ? assignmentRows.length : null, urgent: true }] : []),
    { key: 'all', label: manager ? 'Của tôi' : 'Tất cả', count: currentReady ? currentRows.length : null, urgent: !manager },
    { key: 'pending-accept', label: 'Chờ tiếp nhận', count: currentReady ? pendingAccept.length : null },
    { key: 'reviewing', label: cfg.doingLabel, count: currentReady ? reviewing.length : null },
  ];
  const stats: StatItem[] = [
    { label: cfg.doneLabel, value: String(completedThisMonth.length), hint: 'Kết luận của bạn', icon: 'check', to: cfg.doneTo },
    { label: 'Yêu cầu chỉnh sửa hoặc từ chối', value: String(negativeThisMonth.length), hint: 'Trong tháng hiện tại', icon: 'edit', to: cfg.doneTo },
  ];
  const recentActivities: ActivityItem[] = doneRows
    .filter((row) => row.decision && row.decidedAt)
    .sort((a, b) => Date.parse(b.decidedAt!) - Date.parse(a.decidedAt!))
    .slice(0, 5)
    .map((row) => ({
      title: `${row.code} · ${DECISION_LABELS[row.decision!]}`,
      meta: `${row.customerName} · ${formatDateTime(row.decidedAt!)}`,
      tone: row.decision === 'approve' ? 'success' : row.decision === 'reject' ? 'danger' : 'warning',
    }));
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());

  async function selfAssign(row: LegalAssignmentRow) {
    const step = row.item.document.steps.find((item) => item.key === stepKey);
    if (!step || assigningId) return;
    setAssigningId(row.item.document.id);
    setAssignmentNotice(null);
    try {
      await approvalApi.assign(row.item.document.id, {
        roundId: row.item.document.roundId,
        stepId: step.id,
        viewedVersion: row.item.document.version,
        assigneeId: user.id,
      });
      setAssignmentNotice({ tone: 'success', message: `Bạn đã nhận ${cfg.verbLower} hồ sơ ${row.code}.` });
      setRetry((value) => value + 1);
    } catch {
      setAssignmentNotice({ tone: 'danger', message: 'Không thể tự nhận hồ sơ. Hồ sơ có thể vừa được phân công; hãy tải lại dữ liệu.' });
    } finally {
      setAssigningId(null);
    }
  }

  const assignmentColumns: Column<LegalAssignmentRow>[] = [
    { key: 'code', header: 'Mã', width: 120, render: (row) => <CodeLink code={row.code} to={ROUTES.approvalAssignments} /> },
    { key: 'contract', header: 'Tên hợp đồng · Khách hàng', render: (row) => <Stack primary={row.title} secondary={row.customerName} /> },
    { key: 'approved', header: cfg.approvedLabel, width: 170, render: (row) => formatDateTime(row.approvedAt) },
    {
      key: 'actions', header: '', width: 190, align: 'end', render: (row) => (
        <span className="table-actions">
          <ButtonLink to={ROUTES.approvalAssignments} variant="secondary">Phân công</ButtonLink>
          <Button disabled={assigningId === row.item.document.id} onClick={() => void selfAssign(row)}>
            {assigningId === row.item.document.id ? 'Đang nhận…' : 'Tự nhận'}
          </Button>
        </span>
      ),
    },
  ];

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={manager
          ? cfg.headerAssign
          : cfg.headerMine}
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
        customActions={
          <>
            {oldestRow && (
              <ButtonLink to={oldestRow.to} variant={manager && assignmentRows.length > 0 ? 'secondary' : 'primary'}>
                {oldestRow.state === 'pending-accept' ? 'Tiếp nhận' : cfg.verb} hồ sơ chờ lâu nhất · {oldestRow.code}
              </ButtonLink>
            )}
            {manager && (
              <ButtonLink to={ROUTES.approvalAssignments} variant={assignmentRows.length > 0 ? 'primary' : 'secondary'}>
                Phân công người duyệt{assignReady && assignmentRows.length > 0 ? ` (${assignmentRows.length})` : ''}
              </ButtonLink>
            )}
          </>
        }
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      {assignmentNotice && <Alert tone={assignmentNotice.tone} title={assignmentNotice.message} />}
      {stepKey === 'board' && <PriceTasksCard />}
      <ActionQueueCard
        title="Việc cần làm"
        subtitle={manager ? cfg.subtitleAssign : cfg.subtitleMine}
        tabs={tabs}
        activeKey={tab}
        onTabChange={setTabChoice}
        status={tab === 'assign' ? assignments.kind : current.kind}
        onRetry={retryAll}
        empty={tab === 'assign' ? assignmentRows.length === 0 : queueRows.length === 0}
        emptyText={tab === 'assign' ? cfg.emptyAssign : cfg.emptyMine}
        viewAllTo={tab === 'assign' ? ROUTES.approvalAssignments : cfg.queueTo}
      >
        {tab === 'assign'
          ? <DataTable columns={assignmentColumns} rows={assignmentRows} rowKey={(row) => row.item.document.id} />
          : <DataTable columns={stepKey === 'board' ? BOARD_COLUMNS : LEGAL_COLUMNS} rows={queueRows} rowKey={(row) => row.code} />}
      </ActionQueueCard>
      {done.kind === 'error' ? (
        <Alert tone="danger" title={cfg.monthError} action={<button type="button" onClick={retryAll}>Tải lại</button>} />
      ) : done.kind === 'loading' ? (
        <section className="card pending-records__message" aria-busy="true">Đang tải số liệu trong tháng…</section>
      ) : (
        <StatGrid stats={stats} compact />
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          {manager && (
            <PanelCard title={cfg.workloadTitle}>
              {workload.kind === 'error' ? (
                <div className="pending-records__message"><strong>Không tải được khối lượng</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div>
              ) : workload.kind === 'loading' ? (
                <p className="pending-records__message">Đang tải khối lượng…</p>
              ) : workload.data.length > 0 ? (
                <DataTable columns={workloadColumns(cfg.doingLabel)} rows={workload.data} rowKey={(row) => row.id} />
              ) : (
                <p className="pending-records__message">{cfg.noStaff}</p>
              )}
            </PanelCard>
          )}
          {done.kind === 'error' ? (
            <PanelCard title={cfg.recentTitle}><div className="pending-records__message"><strong>Không tải được dữ liệu</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div></PanelCard>
          ) : done.kind === 'loading' ? (
            <PanelCard title={cfg.recentTitle}><p className="pending-records__message">Đang tải kết luận…</p></PanelCard>
          ) : recentActivities.length > 0 ? (
            <ActivityCard title={cfg.recentTitle} items={recentActivities} />
          ) : (
            <PanelCard title={cfg.recentTitle}><p className="pending-records__message">{cfg.noRecent}</p></PanelCard>
          )}
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={stepKey === 'board' ? BOARD_MEMBER_QUICK_LINKS : LEGAL_STAFF_QUICK_LINKS} />
        </div>
      </div>
    </>
  );
}

/* ---------- 05.6 · Quản trị hệ thống ---------- */
