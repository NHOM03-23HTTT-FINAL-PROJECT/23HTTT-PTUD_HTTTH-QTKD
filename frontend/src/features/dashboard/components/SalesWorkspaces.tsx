import { useEffect, useState } from 'react';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalApi, approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { contractsApi } from '@/features/contracts/api/contractsApi';
import { ContractActionError } from '@/features/contracts/types/contract';
import type { ApprovalStep, Contract, ContractListItem, ContractListQuery, ContractListResult, ContractStatus, ContractStatusFilter } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { customersApi } from '@/features/customers/api/customersApi';
import { CustomerSearchError, type CustomerStatusDecisionItem } from '@/features/customers/types/customerList';
import { ApiError } from '@/lib/http/client';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import type { ActivityItem, ContractProgress, PendingRecord, StatItem } from '../types/dashboard';
import { PriceTasksCard } from './PriceTasksCard';
import { ActionQueueCard, ActivityCard, DashboardHeader, PanelCard, PendingRecordsCard, ProgressCard, QuickLinksCard, StatGrid, TableCard } from './DashboardCards';
import { CodeLink, LOADING, LoadState, Stack, WaitBadge, waitingDays } from './workspaceShared';

function contractQuery(status: ContractStatusFilter | '', size: number): ContractListQuery {
  return { keyword: '', status, areaCode: '', contractType: '', page: 1, size };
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
        query: contractQuery(status, size),
        variant: 'all',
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
          code: candidate.code,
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
      <PriceTasksCard />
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
    const request: Promise<SalesManagerReviewRow[]> = approvalApi.inbox('sales', false).then((documents) =>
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
            query: contractQuery(status, 1),
            variant: 'all',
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
        query: contractQuery('later-step', 1),
        variant: 'all',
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
      <PriceTasksCard />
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
