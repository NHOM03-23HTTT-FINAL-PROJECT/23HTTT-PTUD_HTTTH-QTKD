import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ACCOUNT_NAV } from '@/constants/navigation';
import { DEPARTMENTS, ROLES, type DepartmentCode, type RoleCode } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { actionLabel, entityTypeLabel } from '@/features/audit-logs/utils/auditLabels';
import type { AuditLogItem } from '@/features/audit-logs/types/auditLog';
import { IS_MOCK_AUTH } from '@/features/auth/api/authApi';
import {
  approvalApi,
  approvalReviewPath,
  type AssignmentItem,
  type AssignmentWorkload,
} from '@/features/contracts/api/approvalApi';
import { contractsApi } from '@/features/contracts/api/contractsApi';
import { ContractActionError } from '@/features/contracts/types/contract';
import type {
  ApprovalInboxItem,
  ApprovalDecision,
  ApprovalStep,
  ApprovalStepKey,
  Contract,
  ContractListItem,
  ContractListQuery,
  ContractListResult,
  ContractStatus,
  ContractStatusFilter,
} from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE, DECISION_LABELS } from '@/features/contracts/utils/contractStatus';
import { customersApi } from '@/features/customers/api/customersApi';
import { CustomerSearchError, type CustomerStatusDecisionItem } from '@/features/customers/types/customerList';
import { ApiError } from '@/lib/http/client';
import { OPERATIONS_DASHBOARD } from '@/mocks/seed/dashboards';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import type {
  ActivityItem,
  AreaRow,
  AreaTreeNode,
  ContractProgress,
  OperationsManagerDashboardData,
  OperationsStaffDashboardData,
  PendingRecord,
  StatItem,
  SuspendedAreaRow,
} from '../types/dashboard';
import { adminDashboardApi, type AdminDepartment, type AdminUser } from '../api/adminDashboardApi';
import {
  ActionQueueCard,
  ActivityCard,
  AreaTreeCard,
  DashboardHeader,
  PanelCard,
  PendingRecordsCard,
  ProgressCard,
  QuickLinksCard,
  type QueueTab,
  StatGrid,
  TableCard,
  WorkflowCard,
} from './DashboardCards';

function CodeLink({ code, to }: { code: string; to: string }) {
  return (
    <Link to={to} className="cell-code">
      {code}
    </Link>
  );
}

function Stack({ primary, secondary }: { primary: string; secondary: string }) {
  return (
    <div className="cell-stack">
      <span className="cell-stack__primary">{primary}</span>
      <span className="cell-stack__secondary">{secondary}</span>
    </div>
  );
}

/* ---------- 05.1 · Kinh doanh ---------- */

type LoadState<T> =
  | { kind: 'loading' }
  | { kind: 'ready'; data: T }
  | { kind: 'error' };

const LOADING = { kind: 'loading' } as const;

function contractQuery(status: ContractStatusFilter | '', size: number): ContractListQuery {
  return { keyword: '', status, areaCode: '', contractType: '', page: 1, size };
}

function waitingDays(value: string): number {
  return Math.max(0, Math.floor((Date.now() - Date.parse(value)) / 86_400_000));
}

/** Số ngày hồ sơ đã chờ; từ 3 ngày trở lên được làm nổi để biết việc nào cần làm trước. */
function WaitBadge({ since }: { since: string }) {
  const days = waitingDays(since);
  return (
    <span className={days >= 3 ? 'wait-badge wait-badge--late' : 'wait-badge'} title={formatDateTime(since)}>
      {days === 0 ? 'Hôm nay' : `${days} ngày`}
    </span>
  );
}

function progressStep(step: ApprovalStep): ContractProgress['steps'][number] {
  const eventAt = step.decidedAt ?? step.acceptedAt ?? step.assignedAt;
  const assignee = step.assigneeName ?? step.decidedByName ?? 'Chưa phân công';
  const meta = eventAt ? `${assignee} · ${formatDate(eventAt)}` : assignee;

  if (step.state === 'done') {
    return {
      title: step.label,
      meta,
      state: 'done',
      badge: { label: step.decision === 'approve' ? 'Đã duyệt' : 'Đã xử lý', tone: 'success' },
    };
  }
  if (step.state === 'pending-accept') {
    return { title: step.label, meta, state: 'current', badge: { label: 'Chờ tiếp nhận', tone: 'info' } };
  }
  if (step.state === 'reviewing') {
    return {
      title: step.label,
      meta,
      state: 'current',
      badge: { label: step.key === 'board' ? 'Đang phê duyệt' : 'Đang rà soát', tone: 'accent' },
    };
  }
  if (step.state === 'unassigned') {
    return { title: step.label, meta, state: 'current', badge: { label: 'Chờ phân công', tone: 'warning' } };
  }
  return { title: step.label, meta, state: 'waiting', badge: { label: 'Chờ', tone: 'neutral' } };
}

function contractProgress(contract: Contract): ContractProgress | null {
  const round = contract.rounds[contract.rounds.length - 1];
  if (!round) return null;
  return {
    code: contract.code,
    customer: contract.customerName,
    steps: round.steps.map(progressStep),
  };
}

function staffContractAction(row: ContractListItem) {
  if (row.status === 'revision-requested') {
    return { label: 'Chỉnh sửa', to: ROUTES.contractEdit(row.code), variant: 'secondary' as const };
  }
  if (row.status === 'draft') {
    return { label: 'Trình duyệt', to: ROUTES.contractDetail(row.code), variant: 'secondary' as const };
  }
  return { label: 'Xem', to: ROUTES.contractDetail(row.code), variant: 'ghost' as const };
}

const SALES_STAFF_CONTRACT_COLUMNS: Column<ContractListItem>[] = [
  { key: 'code', header: 'Mã hợp đồng', width: 115, render: (row) => <CodeLink code={row.code} to={ROUTES.contractDetail(row.code)} /> },
  { key: 'title', header: 'Tên hợp đồng · Khách hàng', render: (row) => <Stack primary={row.title} secondary={row.customerName} /> },
  { key: 'value', header: 'Giá trị', width: 125, align: 'end', render: (row) => Number.isFinite(row.value) ? formatMoney(row.value) : '—' },
  {
    key: 'status',
    header: 'Trạng thái',
    width: 135,
    render: (row) => <StatusBadge {...CONTRACT_STATUS_BADGE[row.status]} />,
  },
  {
    key: 'action',
    header: '',
    width: 112,
    align: 'end',
    render: (row) => {
      const action = staffContractAction(row);
      return <ButtonLink to={action.to} variant={action.variant}>{action.label}</ButtonLink>;
    },
  },
];

const SALES_STAFF_QUICK_LINKS = [
  { label: 'Tạo khách hàng', icon: 'user-plus' as const, to: ROUTES.customerCreate },
  { label: 'Tạo hợp đồng', icon: 'file-plus' as const, to: ROUTES.contractCreate },
  { label: 'Danh sách khách hàng', icon: 'users' as const, to: ROUTES.customers },
  { label: 'Tra cứu khu vực', icon: 'map-pin' as const, to: ROUTES.areaLookup },
];

/** UC-CHUNG-07 A1 · Trang làm việc riêng cho Nhân viên Kinh doanh, dữ liệu giới hạn theo owner tại API. */
export function SalesStaffWorkspace({
  user,
  forbidden,
  unread,
  onOpenNotifications,
}: {
  user: CurrentUser;
  forbidden?: string;
  unread: number | null;
  onOpenNotifications: () => void;
}) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [latest, setLatest] = useState<LoadState<ContractListResult>>(LOADING);
  const [drafts, setDrafts] = useState<LoadState<ContractListResult>>(LOADING);
  const [submitted, setSubmitted] = useState<LoadState<ContractListResult>>(LOADING);
  const [reviews, setReviews] = useState<LoadState<ContractListResult>>(LOADING);
  const [revisions, setRevisions] = useState<LoadState<ContractListResult>>(LOADING);
  const [approved, setApproved] = useState<LoadState<ContractListResult>>(LOADING);
  const [progress, setProgress] = useState<LoadState<ContractProgress | null>>(LOADING);

  useEffect(() => {
    let active = true;
    setLatest(LOADING);
    setDrafts(LOADING);
    setSubmitted(LOADING);
    setReviews(LOADING);
    setRevisions(LOADING);
    setApproved(LOADING);
    setProgress(LOADING);

    const load = (status: ContractStatus | '', size: number) =>
      contractsApi.list({
        userId: user.id,
        signedInAt: user.signedInAt,
        query: contractQuery(status, size),
        variant: 'all',
        retry: retry > 0,
      });

    const latestRequest = load('', 5);
    const draftRequest = load('draft', 100);
    const submittedRequest = load('submitted', 10);
    const reviewRequest = load('under-review', 10);
    const revisionRequest = load('revision-requested', 100);
    const approvedRequest = load('approved', 1);

    const sessionEnded = (error: unknown) => {
      if (!(error instanceof ContractActionError) || error.code !== 'SESSION_ENDED') return false;
      endSession(error.sessionStatus ?? 'expired');
      return true;
    };

    latestRequest.then((data) => active && setLatest({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setLatest({ kind: 'error' }));
    draftRequest.then((data) => active && setDrafts({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setDrafts({ kind: 'error' }));
    submittedRequest.then((data) => active && setSubmitted({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setSubmitted({ kind: 'error' }));
    reviewRequest.then((data) => active && setReviews({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setReviews({ kind: 'error' }));
    revisionRequest.then((data) => active && setRevisions({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setRevisions({ kind: 'error' }));
    approvedRequest.then((data) => active && setApproved({ kind: 'ready', data })).catch((error) => active && !sessionEnded(error) && setApproved({ kind: 'error' }));

    Promise.all([submittedRequest, reviewRequest])
      .then(async ([submittedData, reviewData]) => {
        const candidate = [...submittedData.items, ...reviewData.items]
          .sort((a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt))[0];
        if (!candidate) return null;
        const detail = await contractsApi.getDetail({
          userId: user.id,
          signedInAt: user.signedInAt,
          code: candidate.code,
          retry: retry > 0,
        });
        return contractProgress(detail);
      })
      .then((data) => active && setProgress({ kind: 'ready', data }))
      .catch((error) => active && !sessionEnded(error) && setProgress({ kind: 'error' }));

    return () => {
      active = false;
    };
  }, [endSession, retry, user.id, user.signedInAt]);

  const retryAll = () => setRetry((value) => value + 1);
  const pendingError = drafts.kind === 'error' || revisions.kind === 'error';
  const pendingLoading = drafts.kind === 'loading' || revisions.kind === 'loading';
  const pendingRecords: PendingRecord[] =
    drafts.kind === 'ready' && revisions.kind === 'ready'
      ? [...drafts.data.items, ...revisions.data.items]
          .sort((a, b) => Date.parse(a.updatedAt) - Date.parse(b.updatedAt))
          .slice(0, 5)
          .map((row) => ({
            kind: 'Hợp đồng',
            code: row.code,
            title: row.title,
            status: CONTRACT_STATUS_BADGE[row.status],
            assignedAt: formatDateTime(row.updatedAt),
            waitingDays: waitingDays(row.updatedAt),
            to: row.status === 'revision-requested' ? ROUTES.contractEdit(row.code) : ROUTES.contractDetail(row.code),
          }))
      : [];

  const statsStates = [drafts, submitted, reviews, revisions, approved];
  const statsError = statsStates.some((state) => state.kind === 'error');
  const statsLoading = statsStates.some((state) => state.kind === 'loading');
  const stats: StatItem[] =
    drafts.kind === 'ready' && submitted.kind === 'ready' && reviews.kind === 'ready' && revisions.kind === 'ready' && approved.kind === 'ready'
      ? [
          { label: 'Nháp', value: String(drafts.data.total), hint: 'Hồ sơ chưa trình duyệt', icon: 'file', to: `${ROUTES.contracts}?status=draft` },
          { label: 'Đang duyệt', value: String(submitted.data.total + reviews.data.total), hint: 'Đang trong quy trình phê duyệt', icon: 'clock', to: `${ROUTES.contracts}?status=in-progress` },
          { label: 'Yêu cầu chỉnh sửa', value: String(revisions.data.total), hint: 'Cần sửa và trình lại', icon: 'edit', to: ROUTES.contractRevision },
          { label: 'Đã duyệt', value: String(approved.data.total), hint: 'Đã hoàn tất phê duyệt', icon: 'check', to: `${ROUTES.contracts}?status=approved` },
        ]
      : [];

  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting="Theo dõi các hợp đồng bạn phụ trách và mở nhanh đúng hồ sơ cần làm."
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
        actions={{
          secondary: { label: 'Tạo khách hàng', to: ROUTES.customerCreate },
          primary: { label: '+ Tạo hợp đồng', to: ROUTES.contractCreate },
        }}
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <PendingRecordsCard
        records={pendingRecords}
        unread={unread}
        loading={pendingLoading}
        error={pendingError}
        onRetry={retryAll}
        onOpenNotifications={onOpenNotifications}
      />
      {statsError ? (
        <Alert tone="danger" title="Không tải được dữ liệu thẻ chỉ số" action={<button type="button" onClick={retryAll}>Tải lại</button>}>
          Các khối khác trên trang vẫn hoạt động độc lập.
        </Alert>
      ) : statsLoading ? (
        <section className="card pending-records__message" aria-busy="true">Đang tải các chỉ số hợp đồng…</section>
      ) : (
        <StatGrid stats={stats} />
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Hợp đồng của tôi" subtitle="5 hợp đồng cập nhật gần nhất trong phạm vi bạn phụ trách" viewAllTo={ROUTES.contracts}>
            {latest.kind === 'error' ? (
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button>
              </div>
            ) : latest.kind === 'loading' ? (
              <p className="pending-records__message">Đang tải hợp đồng…</p>
            ) : latest.data.items.length === 0 ? (
              <p className="pending-records__message">Bạn chưa có hợp đồng phụ trách.</p>
            ) : (
              <DataTable columns={SALES_STAFF_CONTRACT_COLUMNS} rows={latest.data.items} rowKey={(row) => row.code} />
            )}
          </TableCard>
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={SALES_STAFF_QUICK_LINKS} />
          {progress.kind === 'error' ? (
            <PanelCard title="Tiến độ phê duyệt">
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button>
              </div>
            </PanelCard>
          ) : progress.kind === 'loading' ? (
            <PanelCard title="Tiến độ phê duyệt"><p className="pending-records__message">Đang tải tiến độ…</p></PanelCard>
          ) : progress.data ? (
            <ProgressCard progress={progress.data} />
          ) : (
            <PanelCard title="Tiến độ phê duyệt"><p className="pending-records__message">Chưa có hợp đồng đang duyệt.</p></PanelCard>
          )}
        </div>
      </div>
    </>
  );
}

type SalesManagerReviewRow = {
  code: string;
  title: string;
  customerName: string;
  ownerName: string;
  value: number;
  submittedAt: string;
  assignedAt: string;
  state: 'pending-accept' | 'reviewing';
  to: string;
};

type ContractStatusCount = { status: ContractStatus; count: number };

const CONTRACT_STATUSES: ContractStatus[] = [
  'draft',
  'submitted',
  'under-review',
  'revision-requested',
  'rejected',
  'approved',
  'active',
  'cancelled',
];

export const SALES_MANAGER_QUICK_LINKS = [
  { label: 'Danh sách khách hàng', icon: 'users' as const, to: ROUTES.customers },
  { label: 'Danh sách hợp đồng', icon: 'file' as const, to: ROUTES.contracts },
  { label: 'Theo dõi tiến độ', icon: 'clock' as const, to: ROUTES.approvalTracking },
  { label: 'Tra cứu khu vực', icon: 'map-pin' as const, to: ROUTES.areaLookup },
];

const SALES_MANAGER_REVIEW_COLUMNS: Column<SalesManagerReviewRow>[] = [
  {
    key: 'code',
    header: 'Mã hợp đồng',
    width: 112,
    render: (row) => <CodeLink code={row.code} to={row.to} />,
  },
  {
    key: 'title',
    header: 'Hợp đồng · Khách hàng · Người trình',
    render: (row) => (
      <Stack
        primary={row.title}
        secondary={`${row.customerName} · Trình bởi ${row.ownerName} · ${formatDateTime(row.submittedAt)}`}
      />
    ),
  },
  {
    key: 'value',
    header: 'Giá trị',
    width: 120,
    align: 'end',
    render: (row) => formatMoney(row.value),
  },
  {
    key: 'waiting',
    header: 'Đã chờ',
    width: 110,
    render: (row) => <WaitBadge since={row.assignedAt} />,
  },
  {
    key: 'action',
    header: '',
    width: 100,
    align: 'end',
    render: (row) => (
      <ButtonLink to={row.to} variant={row.state === 'pending-accept' ? 'secondary' : 'ghost'}>
        {row.state === 'pending-accept' ? 'Tiếp nhận' : 'Rà soát'}
      </ButtonLink>
    ),
  },
];

const CONTRACT_STATUS_COLUMNS: Column<ContractStatusCount>[] = [
  {
    key: 'status',
    header: 'Trạng thái',
    render: (row) => <StatusBadge {...CONTRACT_STATUS_BADGE[row.status]} />,
  },
  { key: 'count', header: 'Số hợp đồng', width: 130, align: 'end', render: (row) => String(row.count) },
  {
    key: 'open',
    header: '',
    width: 105,
    align: 'end',
    render: (row) => (
      <ButtonLink to={`${ROUTES.contracts}?status=${row.status}`} variant="ghost">
        Xem
      </ButtonLink>
    ),
  },
];

function managerInboxRows(items: ApprovalInboxItem[]): SalesManagerReviewRow[] {
  return items.map((item) => ({
    code: item.code,
    title: item.title,
    customerName: item.customerName,
    ownerName: item.ownerName,
    value: item.value,
    submittedAt: item.submittedAt,
    assignedAt: item.assignedAt ?? item.submittedAt,
    state: item.status === 'submitted' ? 'pending-accept' : 'reviewing',
    to: ROUTES.contractDetail(item.code),
  }));
}

function customerDecisionItem(item: CustomerStatusDecisionItem): ActivityItem {
  const suspended = item.type === 'Suspend';
  return {
    title: `${item.customerCode} · ${suspended ? 'Tạm ngưng' : 'Kích hoạt lại'} ${item.customerName}`,
    meta: `${item.reason || 'Không ghi lý do'} · ${item.by} · ${formatDateTime(item.at)}`,
    tone: suspended ? 'warning' : 'success',
  };
}

/** UC-CHUNG-07 A2 · Trang làm việc của Trưởng phòng Kinh doanh, giới hạn theo phòng và assignee hiện tại. */
export function SalesManagerWorkspace({
  user,
  forbidden,
}: {
  user: CurrentUser;
  forbidden?: string;
}) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [inbox, setInbox] = useState<LoadState<SalesManagerReviewRow[]>>(LOADING);
  const [statusCounts, setStatusCounts] = useState<LoadState<ContractStatusCount[]>>(LOADING);
  const [laterStepCount, setLaterStepCount] = useState<LoadState<number>>(LOADING);
  const [suspendedCount, setSuspendedCount] = useState<LoadState<number>>(LOADING);
  const [customerDecisions, setCustomerDecisions] = useState<LoadState<ActivityItem[]>>(LOADING);

  const sessionEnded = (error: unknown) => {
    if (error instanceof ContractActionError && error.code === 'SESSION_ENDED') {
      endSession(error.sessionStatus ?? 'expired');
      return true;
    }
    if (error instanceof CustomerSearchError && error.code === 'SESSION_ENDED') {
      endSession(error.sessionStatus ?? 'expired');
      return true;
    }
    if (error instanceof ApiError && error.status === 401) {
      endSession('expired');
      return true;
    }
    return false;
  };

  useEffect(() => {
    let active = true;
    setInbox(LOADING);
    const request: Promise<SalesManagerReviewRow[]> = IS_MOCK_AUTH
      ? contractsApi
          .inbox({ userId: user.id, signedInAt: user.signedInAt, step: 'sales', done: false })
          .then(managerInboxRows)
      : approvalApi.inbox('sales', false).then((documents) =>
          documents.map((document) => {
            const step = document.steps.find((item) => item.key === 'sales' && item.assigneeId === user.id);
            const code = document.code ?? document.id;
            const to = document.code
              ? ROUTES.contractDetail(document.code)
              : approvalReviewPath(document.id, 'sales');
            return {
              code,
              title: document.title,
              customerName: document.customerName,
              ownerName: document.ownerName,
              value: document.value,
              submittedAt: document.submittedAt,
              assignedAt: document.submittedAt,
              state: step?.state === 'reviewing' ? 'reviewing' : 'pending-accept',
              to,
            };
          }),
        );

    request
      .then((rows) => {
        if (!active) return;
        setInbox({
          kind: 'ready',
          data: rows.sort((a, b) => Date.parse(a.assignedAt) - Date.parse(b.assignedAt)),
        });
      })
      .catch((error) => active && !sessionEnded(error) && setInbox({ kind: 'error' }));
    return () => {
      active = false;
    };
    // sessionEnded is intentionally local; actor/session changes recreate this effect.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [retry, user.id, user.signedInAt]);

  useEffect(() => {
    let active = true;
    setStatusCounts(LOADING);
    Promise.all(
      CONTRACT_STATUSES.map((status) =>
        contractsApi
          .list({
            userId: user.id,
            signedInAt: user.signedInAt,
            query: contractQuery(status, 1),
            variant: 'all',
            retry: retry > 0,
          })
          .then((result) => ({ status, count: result.total })),
      ),
    )
      .then((data) => active && setStatusCounts({ kind: 'ready', data }))
      .catch((error) => active && !sessionEnded(error) && setStatusCounts({ kind: 'error' }));
    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [retry, user.id, user.signedInAt]);

  useEffect(() => {
    let active = true;
    setLaterStepCount(LOADING);
    // Cùng bộ lọc `later-step` với danh sách hợp đồng mà thẻ mở tới, nên số đếm luôn khớp số dòng.
    contractsApi
      .list({
        userId: user.id,
        signedInAt: user.signedInAt,
        query: contractQuery('later-step', 1),
        variant: 'all',
        retry: retry > 0,
      })
      .then((result) => active && setLaterStepCount({ kind: 'ready', data: result.total }))
      .catch((error) => active && !sessionEnded(error) && setLaterStepCount({ kind: 'error' }));
    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [retry, user.id, user.signedInAt]);

  useEffect(() => {
    let active = true;
    setSuspendedCount(LOADING);
    customersApi
      .search({
        userId: user.id,
        signedInAt: user.signedInAt,
        keyword: '',
        status: 'suspended',
        sort: 'updated-desc',
        page: 1,
        size: 8,
        retry: retry > 0,
      })
      .then((result) => active && setSuspendedCount({ kind: 'ready', data: result.total }))
      .catch((error) => active && !sessionEnded(error) && setSuspendedCount({ kind: 'error' }));
    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [retry, user.id, user.signedInAt]);

  useEffect(() => {
    let active = true;
    setCustomerDecisions(LOADING);
    customersApi
      .recentStatusDecisions({ userId: user.id, signedInAt: user.signedInAt, size: 5 })
      .then((items) => active && setCustomerDecisions({ kind: 'ready', data: items.map(customerDecisionItem) }))
      .catch((error) => active && !sessionEnded(error) && setCustomerDecisions({ kind: 'error' }));
    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [retry, user.id, user.signedInAt]);

  const retryAll = () => setRetry((value) => value + 1);
  const inboxRows = inbox.kind === 'ready' ? inbox.data : [];
  const [queueTab, setQueueTab] = useState<'all' | 'pending-accept' | 'reviewing'>('all');
  const pendingAcceptCount = inboxRows.filter((row) => row.state === 'pending-accept').length;
  const reviewingCount = inboxRows.filter((row) => row.state === 'reviewing').length;
  const queueRows = queueTab === 'all' ? inboxRows : inboxRows.filter((row) => row.state === queueTab);
  const queueCount = (count: number) => (inbox.kind === 'ready' ? count : null);
  const oldestRow = inboxRows[0];

  const statsLoading = laterStepCount.kind === 'loading' || suspendedCount.kind === 'loading';
  const statsError = laterStepCount.kind === 'error' || suspendedCount.kind === 'error';
  const stats: StatItem[] =
    laterStepCount.kind === 'ready' && suspendedCount.kind === 'ready'
      ? [
          {
            label: 'Hồ sơ của phòng đang ở bước sau',
            value: String(laterStepCount.data),
            hint: 'Đang ở Pháp chế hoặc BGĐ',
            icon: 'workflow',
            to: `${ROUTES.contracts}?status=later-step`,
          },
          {
            label: 'Khách hàng tạm ngưng',
            value: String(suspendedCount.data),
            hint: 'Trong phạm vi phòng',
            icon: 'alert',
            to: `${ROUTES.customers}?status=suspended`,
          },
        ]
      : [];

  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting="Theo dõi hồ sơ của phòng và mở nhanh các hợp đồng đang chờ bạn rà soát."
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
        customActions={
          <>
            {oldestRow && (
              <ButtonLink to={oldestRow.to}>
                {oldestRow.state === 'pending-accept' ? 'Tiếp nhận' : 'Rà soát'} hồ sơ chờ lâu nhất · {oldestRow.code}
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
      <ActionQueueCard
        title="Việc cần làm"
        subtitle="Bước Rà soát kinh doanh được giao cho bạn · hồ sơ chờ lâu nhất ở trên cùng"
        tabs={[
          { key: 'all', label: 'Tất cả', count: queueCount(inboxRows.length), urgent: true },
          { key: 'pending-accept', label: 'Chờ tiếp nhận', count: queueCount(pendingAcceptCount) },
          { key: 'reviewing', label: 'Đang rà soát', count: queueCount(reviewingCount) },
        ]}
        activeKey={queueTab}
        onTabChange={(key) => setQueueTab(key as typeof queueTab)}
        status={inbox.kind}
        onRetry={retryAll}
        empty={queueRows.length === 0}
        emptyText="Không có hồ sơ nào cần bạn rà soát."
        viewAllTo={ROUTES.approvalSales}
      >
        <DataTable columns={SALES_MANAGER_REVIEW_COLUMNS} rows={queueRows} rowKey={(row) => row.code} />
      </ActionQueueCard>
      {statsError ? (
        <Alert tone="danger" title="Không tải được một phần thẻ chỉ số" action={<button type="button" onClick={retryAll}>Tải lại</button>}>
          Các khối còn lại trên trang vẫn hoạt động độc lập.
        </Alert>
      ) : statsLoading ? (
        <section className="card pending-records__message" aria-busy="true">Đang tải các chỉ số quản lý…</section>
      ) : (
        <StatGrid stats={stats} compact />
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Hợp đồng của phòng theo trạng thái" subtitle="Số đếm trong phạm vi phòng Kinh doanh">
            {statusCounts.kind === 'error' ? (
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button>
              </div>
            ) : statusCounts.kind === 'loading' ? (
              <p className="pending-records__message">Đang tải số liệu hợp đồng…</p>
            ) : (
              <DataTable columns={CONTRACT_STATUS_COLUMNS} rows={statusCounts.data} rowKey={(row) => row.status} />
            )}
          </TableCard>
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={SALES_MANAGER_QUICK_LINKS} />
          {customerDecisions.kind === 'error' ? (
            <PanelCard title="Quyết định trạng thái khách hàng gần nhất">
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button>
              </div>
            </PanelCard>
          ) : customerDecisions.kind === 'loading' ? (
            <PanelCard title="Quyết định trạng thái khách hàng gần nhất">
              <p className="pending-records__message">Đang tải quyết định…</p>
            </PanelCard>
          ) : customerDecisions.data.length === 0 ? (
            <PanelCard title="Quyết định trạng thái khách hàng gần nhất">
              <p className="pending-records__message">Chưa có quyết định tạm ngưng hoặc kích hoạt lại.</p>
            </PanelCard>
          ) : (
            <ActivityCard title="Quyết định trạng thái khách hàng gần nhất" items={customerDecisions.data} />
          )}
        </div>
      </div>
    </>
  );
}

/* ---------- 05.2 · Khai thác ---------- */

/** Danh sách đã lọc khớp với thẻ "Thiếu thông tin" (gồm cả khu vực tạm ngưng). */
const MISSING_INFO_AREAS_PATH = `${ROUTES.areaLookup}?status=all&missing=info`;

const AREA_COLUMNS: Column<AreaRow>[] = [
  { key: 'code', header: 'Mã khu vực', width: 120, render: (r) => <CodeLink code={r.code} to={`/khu-vuc/${encodeURIComponent(r.code)}`} /> },
  { key: 'name', header: 'Tên khu vực', render: (r) => r.name },
  { key: 'level', header: 'Cấp', width: 70, render: (r) => r.level },
  { key: 'parent', header: 'Khu vực cha', width: 150, render: (r) => r.parent },
  { key: 'status', header: 'Trạng thái', width: 135, render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (r) => <ButtonLink to={ROUTES.areaDetail(r.code)} variant="ghost">Xem</ButtonLink>,
  },
];

export const OPERATIONS_STAFF_QUICK_LINKS = [
  { label: 'Tra cứu khu vực', icon: 'search' as const, to: ROUTES.areaLookup },
  { label: 'Sơ đồ phân cấp', icon: 'layers' as const, to: ROUTES.areaHierarchy },
  { label: 'Tạo khu vực', icon: 'map-pin' as const, to: ROUTES.areaCreate },
];

export const OPERATIONS_MANAGER_QUICK_LINKS = [
  ...OPERATIONS_STAFF_QUICK_LINKS,
  { label: 'Đổi khu vực cha', icon: 'edit' as const, to: ROUTES.areaChangeParent },
  { label: 'Phân công nhân sự khu vực', icon: 'users' as const, to: ROUTES.areaAssignStaff },
];

const SUSPENDED_AREA_COLUMNS: Column<SuspendedAreaRow>[] = [
  {
    key: 'code',
    header: 'Khu vực',
    width: 210,
    render: (row) => (
      <div>
        <CodeLink code={row.area.code} to={ROUTES.areaDetail(row.area.code)} />
        <div>{row.area.name}</div>
      </div>
    ),
  },
  { key: 'reason', header: 'Lý do tạm ngưng', render: (row) => row.reason },
  { key: 'changedBy', header: 'Người chuyển', width: 170, render: (row) => row.changedBy },
  { key: 'changedAt', header: 'Thời điểm', width: 155, render: (row) => row.changedAt },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (row) => <ButtonLink to={ROUTES.areaDetail(row.area.code)} variant="ghost">Xem</ButtonLink>,
  },
];

/** UC-CHUNG-07 A3 · Trang làm việc của Nhân viên Khai thác trên toàn bộ phạm vi khu vực. */
export function OperationsStaffWorkspace({
  user,
  forbidden,
  unread,
  onOpenNotifications,
  data,
  loading,
  error,
  onRetry,
  manager = false,
}: {
  user: CurrentUser;
  forbidden?: string;
  unread: number | null;
  onOpenNotifications: () => void;
  data: OperationsStaffDashboardData | OperationsManagerDashboardData | null;
  loading: boolean;
  error: boolean;
  onRetry: () => void;
  manager?: boolean;
}) {
  const managerData = manager ? data as OperationsManagerDashboardData | null : null;
  const incompleteRecords: PendingRecord[] = (data?.incompleteAreas ?? []).map((area) => ({
    kind: 'Khu vực',
    code: area.code,
    title: area.name,
    status: { label: 'Thiếu thông tin', tone: 'warning' },
    assignedAt: '',
    waitingDays: 0,
    to: ROUTES.areaEdit(area.code),
    actionLabel: 'Cập nhật',
    meta: area.change,
  }));
  const unassignedRecords: PendingRecord[] = (managerData?.unassignedAreas ?? []).map((area) => ({
    kind: 'Khu vực',
    code: area.code,
    title: area.name,
    status: { label: 'Chưa có người phụ trách', tone: 'danger' },
    assignedAt: '',
    waitingDays: 0,
    to: ROUTES.areaDetail(area.code),
    actionLabel: 'Phân công',
    meta: 'Khu vực đang hoạt động chưa có nhân sự phụ trách',
  }));
  const pendingRecords = [...incompleteRecords, ...unassignedRecords];
  const stats: StatItem[] = data
    ? [
        {
          label: 'Tổng khu vực',
          value: String(data.totalAreas),
          hint: 'Toàn bộ phạm vi khai thác',
          icon: 'map-pin',
          to: `${ROUTES.areaLookup}?status=all`,
        },
        {
          label: 'Đang hoạt động',
          value: String(data.activeCount),
          hint: 'Khu vực có thể sử dụng',
          icon: 'check',
          to: `${ROUTES.areaLookup}?status=active`,
        },
        {
          label: 'Tạm ngưng',
          value: String(data.suspendedCount),
          hint: 'Khu vực đang ngừng khai thác',
          icon: 'alert',
          to: `${ROUTES.areaLookup}?status=suspended`,
        },
        {
          label: 'Thiếu thông tin',
          value: String(data.incompleteCount),
          hint: 'Chưa có diện tích hoặc sức chứa',
          icon: 'edit',
          to: MISSING_INFO_AREAS_PATH,
        },
      ]
    : [];
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={manager
          ? 'Quản lý toàn bộ khu vực khai thác, phân công nhân sự và theo dõi các khu vực tạm ngưng.'
          : 'Theo dõi toàn bộ khu vực khai thác và cập nhật các hồ sơ còn thiếu thông tin.'}
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <PendingRecordsCard
        records={pendingRecords}
        unread={unread}
        loading={loading}
        error={error}
        onRetry={onRetry}
        onOpenNotifications={onOpenNotifications}
        subtitle={manager
          ? 'Khu vực thiếu thông tin hoặc đang hoạt động nhưng chưa có nhân sự phụ trách'
          : 'Khu vực chưa có diện tích hoặc sức chứa, sắp xếp theo mã khu vực'}
        viewAllTo={manager ? ROUTES.areaLookup : MISSING_INFO_AREAS_PATH}
      />
      {error ? (
        <Alert tone="danger" title="Không tải được các chỉ số khu vực" action={<button type="button" onClick={onRetry}>Tải lại</button>}>
          Kiểm tra kết nối rồi thử lại; dữ liệu nghiệp vụ không bị thay đổi.
        </Alert>
      ) : loading ? (
        <section className="card pending-records__message" aria-busy="true">Đang tải các chỉ số khu vực…</section>
      ) : (
        <StatGrid stats={stats} />
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard
            title="Khu vực cập nhật gần đây"
            subtitle="5 khu vực được tạo hoặc thay đổi gần nhất"
            viewAllTo={ROUTES.areaLookup}
          >
            {error ? (
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
              </div>
            ) : loading ? (
              <p className="pending-records__message">Đang tải khu vực…</p>
            ) : data && data.recentAreas.length > 0 ? (
              <DataTable columns={AREA_COLUMNS} rows={data.recentAreas} rowKey={(row) => row.code} />
            ) : (
              <p className="pending-records__message">Chưa có khu vực nào.</p>
            )}
          </TableCard>
          {manager && (
            <TableCard
              title="Khu vực tạm ngưng"
              subtitle="Lý do, người và thời điểm chuyển trạng thái gần nhất"
              viewAllTo={`${ROUTES.areaLookup}?status=suspended`}
            >
              {error ? (
                <div className="pending-records__message">
                  <strong>Không tải được dữ liệu</strong>
                  <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
                </div>
              ) : loading ? (
                <p className="pending-records__message">Đang tải khu vực tạm ngưng…</p>
              ) : managerData && managerData.suspendedAreas.length > 0 ? (
                <DataTable columns={SUSPENDED_AREA_COLUMNS} rows={managerData.suspendedAreas} rowKey={(row) => row.area.code} />
              ) : (
                <p className="pending-records__message">Không có khu vực tạm ngưng.</p>
              )}
            </TableCard>
          )}
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={manager ? OPERATIONS_MANAGER_QUICK_LINKS : OPERATIONS_STAFF_QUICK_LINKS} />
          {error ? (
            <PanelCard title="Sơ đồ phân cấp mặt bằng">
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
              </div>
            </PanelCard>
          ) : loading || !data ? (
            <PanelCard title="Sơ đồ phân cấp mặt bằng">
              <p className="pending-records__message">Đang tải sơ đồ…</p>
            </PanelCard>
          ) : (
            <AreaTreeCard
              nodes={data.areaTree}
              counts={{ level1: data.level1Count, level2: data.level2Count, level3: data.level3Count }}
            />
          )}
        </div>
      </div>
    </>
  );
}

/** UC-CHUNG-07 A4 · Trang làm việc của Trưởng phòng Khai thác. */
export function OperationsManagerWorkspace(props: Omit<Parameters<typeof OperationsStaffWorkspace>[0], 'manager'>) {
  return <OperationsStaffWorkspace {...props} manager />;
}

export function OperationsWorkspace({
  areas,
  areaTree,
}: {
  areas?: AreaRow[];
  areaTree?: AreaTreeNode[];
} = {}) {
  const data = OPERATIONS_DASHBOARD;
  const currentAreas = areas ?? data.areas;
  const currentTree = areaTree ?? data.areaTree;

  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard title="Khu vực cập nhật gần đây" subtitle="Tạo mới hoặc chỉnh sửa thông số trong 7 ngày qua" viewAllTo={ROUTES.areaLookup}>
          <DataTable columns={AREA_COLUMNS} rows={currentAreas} rowKey={(r) => r.code} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <AreaTreeCard nodes={currentTree} />
      </div>
    </div>
  );
}

/* ---------- 05.3 · Kế toán ---------- */

export function AccountingWorkspace({ user }: { user: CurrentUser }) {
  const fields = [
    { label: 'Họ tên', value: user.fullName },
    { label: 'Tài khoản', value: user.username },
    { label: 'Phòng ban', value: user.departmentInfo.name },
    { label: 'Vai trò', value: user.primaryRole.name },
    { label: 'Đăng nhập gần nhất', value: formatDateTime(user.signedInAt) },
  ];

  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <section className="card empty-card">
          <span className="icon-box">
            <Icon name="inbox" size={30} />
          </span>
          <p className="empty-card__title">Chưa có chức năng nghiệp vụ được cấp</p>
          <p className="empty-card__body">
            Tài khoản {user.primaryRole.name} hiện chỉ có quyền truy cập chung: xem thông báo, đổi mật khẩu và đăng
            xuất. Liên hệ Quản trị hệ thống nếu bạn cần thêm quyền.
          </p>
          <div className="empty-card__action">
            <ButtonLink to={ACCOUNT_NAV.contactAdmin.path} variant="secondary">
              {ACCOUNT_NAV.contactAdmin.label}
            </ButtonLink>
          </div>
        </section>
      </div>
      <div className="dash-main__side">
        <PanelCard title="Thông tin tài khoản" className="account-card">
          {fields.map((field) => (
            <div key={field.label} className="account-field">
              <span className="account-field__label">{field.label}</span>
              <span className="account-field__value">{field.value}</span>
            </div>
          ))}
          <div>
            <ButtonLink to={ACCOUNT_NAV.changePassword.path} variant="secondary">
              Đổi mật khẩu
            </ButtonLink>
          </div>
        </PanelCard>
      </div>
    </div>
  );
}

/* ---------- 05.4 · Pháp chế · 05.5 · Ban Giám đốc ---------- */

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
      if (IS_MOCK_AUTH) {
        const items = await contractsApi.inbox({
          userId: user.id,
          signedInAt: user.signedInAt,
          step: stepKey,
          done: completed,
        });
        return items.map((item: ApprovalInboxItem) => ({
          code: item.code,
          title: item.title,
          customerName: item.customerName,
          value: item.value,
          assignedAt: item.assignedAt ?? item.submittedAt,
          state: item.reviewState === 'pending-accept' ? 'pending-accept' : 'reviewing',
          verb: cfg.verb,
          to: ROUTES.contractDetail(item.code),
          decision: item.decision,
          decidedAt: item.decidedAt,
        }));
      }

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
      if (IS_MOCK_AUTH) {
        setAssignments({ kind: 'ready', data: [] });
        setWorkload({ kind: 'ready', data: [] });
      } else {
        approvalApi.assignments().then((data) => active && setAssignments({ kind: 'ready', data })).catch(() => active && setAssignments({ kind: 'error' }));
        approvalApi.assignmentWorkload(stepKey).then((data) => active && setWorkload({ kind: 'ready', data })).catch(() => active && setWorkload({ kind: 'error' }));
      }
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

const ADMIN_QUICK_LINKS = [
  { label: 'Tài khoản người dùng', icon: 'users' as const, to: '/quan-tri/tai-khoan' },
  { label: 'Vai trò và phân quyền', icon: 'shield' as const, to: '/quan-tri/vai-tro' },
  { label: 'Nhật ký hệ thống', icon: 'activity' as const, to: ROUTES.auditLogs },
  { label: 'Danh mục dùng chung', icon: 'list' as const, to: '/quan-tri/danh-muc' },
];

const USER_STATUS_BADGE: Record<string, { label: string; tone: 'success' | 'warning' | 'neutral' }> = {
  Active: { label: 'Hoạt động', tone: 'success' },
  TemporarilyLocked: { label: 'Tạm khóa', tone: 'warning' },
  Disabled: { label: 'Vô hiệu hóa', tone: 'neutral' },
};

const DEPARTMENT_COLOR: Record<string, string> = {
  KD: 'var(--dept-kinh-doanh)',
  KT: 'var(--dept-khai-thac)',
  KTOAN: 'var(--dept-ke-toan)',
  PC: 'var(--dept-phap-che)',
  BGD: 'var(--dept-bgd)',
};

const USER_COLUMNS: Column<AdminUser>[] = [
  { key: 'username', header: 'Tài khoản', width: 130, render: (r) => <CodeLink code={r.username} to="/quan-tri/tai-khoan" /> },
  { key: 'name', header: 'Họ tên', render: (r) => <Stack primary={r.fullName} secondary={r.email} /> },
  {
    key: 'department',
    header: 'Phòng ban',
    width: 130,
    render: (r) => (
      <span className="dept-badge">
        <span className="dept-badge__dot" style={{ background: DEPARTMENT_COLOR[r.department] ?? 'var(--text-secondary)' }} />
        {DEPARTMENTS[r.department as DepartmentCode]?.shortName ?? r.department}
      </span>
    ),
  },
  { key: 'role', header: 'Vai trò', width: 170, render: (r) => ROLES[r.roles[0] as RoleCode]?.name ?? r.roles[0] ?? '—' },
  {
    key: 'status',
    header: 'Trạng thái',
    width: 110,
    align: 'end',
    render: (r) => {
      const badge = USER_STATUS_BADGE[r.status] ?? { label: r.status, tone: 'neutral' as const };
      return <StatusBadge label={badge.label} tone={badge.tone} />;
    },
  },
];

const NO_MANAGER_COLUMNS: Column<AdminDepartment>[] = [
  { key: 'code', header: 'Mã', width: 90, render: (r) => r.code },
  { key: 'name', header: 'Phòng ban', render: (r) => <Stack primary={r.departmentName} secondary="Chưa có trưởng phòng: hồ sơ không trình hoặc phân công được" /> },
  { key: 'action', header: '', width: 120, align: 'end', render: () => <ButtonLink to="/quan-tri/tai-khoan" variant="secondary">Chỉ định</ButtonLink> },
];

const LOCKED_COLUMNS: Column<AdminUser>[] = [
  ...USER_COLUMNS.filter((column) => column.key !== 'status'),
  { key: 'action', header: '', width: 120, align: 'end', render: () => <ButtonLink to="/quan-tri/tai-khoan" variant="secondary">Mở tài khoản</ButtonLink> },
];

/** UC-CHUNG-07 A10 · Trang làm việc của Quản trị hệ thống, đọc tài khoản, phòng ban và nhật ký từ BE. */
export function AdminWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [users, setUsers] = useState<LoadState<AdminUser[]>>(LOADING);
  const [departments, setDepartments] = useState<LoadState<AdminDepartment[]>>(LOADING);
  const [audit, setAudit] = useState<LoadState<AuditLogItem[]>>(LOADING);
  const [tabChoice, setTabChoice] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const guard = (setter: (state: { kind: 'error' }) => void) => (error: unknown) => {
      if (controller.signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) {
        endSession('expired');
        return;
      }
      setter({ kind: 'error' });
    };
    setUsers(LOADING);
    setDepartments(LOADING);
    setAudit(LOADING);
    adminDashboardApi.users(controller.signal)
      .then((data) => !controller.signal.aborted && setUsers({ kind: 'ready', data }))
      .catch(guard(setUsers));
    adminDashboardApi.departments(controller.signal)
      .then((data) => !controller.signal.aborted && setDepartments({ kind: 'ready', data }))
      .catch(guard(setDepartments));
    adminDashboardApi.recentAudit(controller.signal)
      .then((page) => !controller.signal.aborted && setAudit({ kind: 'ready', data: page.items }))
      .catch(guard(setAudit));
    return () => controller.abort();
  }, [endSession, retry]);

  const retryAll = () => setRetry((value) => value + 1);
  const userRows = users.kind === 'ready' ? users.data : [];
  const departmentRows = departments.kind === 'ready' ? departments.data : [];
  const lockedUsers = userRows.filter((row) => row.status === 'TemporarilyLocked');
  const noManager = departmentRows.filter((row) => !row.managerId);
  const countStatus = (status: string) => userRows.filter((row) => row.status === status).length;
  const managerName = (code: string) => {
    const department = departmentRows.find((row) => row.code === code);
    return userRows.find((row) => row.id === department?.managerId)?.fullName ?? 'Chưa chỉ định';
  };

  const tab = tabChoice ?? (lockedUsers.length === 0 && noManager.length > 0 ? 'no-manager' : 'locked');
  const queueStatus = tab === 'locked' ? users.kind : departments.kind;
  const tabs: QueueTab[] = [
    { key: 'locked', label: 'Tài khoản tạm khóa', count: users.kind === 'ready' ? lockedUsers.length : null, urgent: true },
    { key: 'no-manager', label: 'Phòng ban chưa có trưởng phòng', count: departments.kind === 'ready' ? noManager.length : null, urgent: true },
  ];
  const stats: StatItem[] = [
    { label: 'Tài khoản đang hoạt động', value: String(countStatus('Active')), hint: `Trên tổng ${userRows.length} tài khoản`, icon: 'users', to: '/quan-tri/tai-khoan' },
    { label: 'Tạm khóa', value: String(lockedUsers.length), hint: 'Đăng nhập sai quá số lần', icon: 'lock', to: '/quan-tri/tai-khoan' },
    { label: 'Vô hiệu hóa', value: String(countStatus('Disabled')), hint: 'Không thể đăng nhập', icon: 'alert', to: '/quan-tri/tai-khoan' },
  ];
  const auditItems: ActivityItem[] = (audit.kind === 'ready' ? audit.data : []).map((item) => ({
    title: `${item.actorName ?? 'Hệ thống'} · ${actionLabel(item.action)} ${entityTypeLabel(item.entityType)}${item.entityCode ? ` ${item.entityCode}` : ''}`,
    meta: formatDateTime(item.actedAt),
    tone: 'info' as const,
  }));
  const workflowSteps = [
    { title: 'Rà soát kinh doanh', description: `Phòng Kinh doanh · Trưởng phòng: ${managerName('KD')}` },
    { title: 'Rà soát pháp lý', description: `Phòng Pháp chế · Trưởng phòng: ${managerName('PC')}` },
    { title: 'Phê duyệt', description: `Ban Giám đốc · Tổng Giám đốc: ${managerName('BGD')}` },
  ];
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());
  const statsReady = users.kind === 'ready';

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting="Theo dõi tài khoản, phòng ban và nhật ký của hệ thống."
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
        customActions={
          <>
            <ButtonLink to={ROUTES.auditLogs} variant="secondary">Xem nhật ký</ButtonLink>
            <ButtonLink to="/quan-tri/tai-khoan">Tài khoản người dùng</ButtonLink>
          </>
        }
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <ActionQueueCard
        title="Việc cần làm"
        subtitle="Tài khoản bị khóa và phòng ban thiếu trưởng phòng làm hồ sơ không trình hoặc phân công được"
        tabs={tabs}
        activeKey={tab}
        onTabChange={setTabChoice}
        status={queueStatus}
        onRetry={retryAll}
        empty={tab === 'locked' ? lockedUsers.length === 0 : noManager.length === 0}
        emptyText={tab === 'locked' ? 'Không có tài khoản nào đang tạm khóa.' : 'Mọi phòng ban đều đã có trưởng phòng.'}
        viewAllTo="/quan-tri/tai-khoan"
      >
        {tab === 'locked'
          ? <DataTable columns={LOCKED_COLUMNS} rows={lockedUsers} rowKey={(r) => r.id} />
          : <DataTable columns={NO_MANAGER_COLUMNS} rows={noManager} rowKey={(r) => r.departmentId} />}
      </ActionQueueCard>
      {users.kind === 'error' ? null : statsReady ? <StatGrid stats={stats} /> : (
        <section className="card pending-records__message" aria-busy="true">Đang tải số liệu tài khoản…</section>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard
            title="Tài khoản người dùng"
            subtitle="5 tài khoản đầu danh sách; mỗi tài khoản gắn với một phòng ban và vai trò"
            viewAllTo="/quan-tri/tai-khoan"
          >
            {users.kind === 'error' ? (
              <div className="pending-records__message"><strong>Không tải được tài khoản</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div>
            ) : users.kind === 'loading' ? (
              <p className="pending-records__message">Đang tải tài khoản…</p>
            ) : (
              <DataTable columns={USER_COLUMNS} rows={userRows.slice(0, 5)} rowKey={(r) => r.id} />
            )}
          </TableCard>
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={ADMIN_QUICK_LINKS} />
          <WorkflowCard
            title="Quy trình phê duyệt Hợp đồng"
            version="Trưởng phòng hiện tại của từng bước"
            steps={workflowSteps}
            editTo="/quan-tri/quy-trinh"
          />
          {audit.kind === 'error' ? (
            <PanelCard title="Nhật ký gần đây"><div className="pending-records__message"><strong>Không tải được nhật ký</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div></PanelCard>
          ) : audit.kind === 'loading' ? (
            <PanelCard title="Nhật ký gần đây"><p className="pending-records__message">Đang tải nhật ký…</p></PanelCard>
          ) : auditItems.length === 0 ? (
            <PanelCard title="Nhật ký gần đây"><p className="pending-records__message">Chưa có bản ghi nhật ký.</p></PanelCard>
          ) : (
            <ActivityCard title="Nhật ký gần đây" items={auditItems} />
          )}
        </div>
      </div>
    </>
  );
}
