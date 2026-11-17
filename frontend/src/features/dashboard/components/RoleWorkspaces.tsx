import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ACCOUNT_NAV } from '@/constants/navigation';
import { ROUTES } from '@/constants/routes';
import { contractsApi } from '@/features/contracts/api/contractsApi';
import { ContractActionError } from '@/features/contracts/types/contract';
import type {
  ApprovalStep,
  Contract,
  ContractListItem,
  ContractListQuery,
  ContractListResult,
  ContractStatus,
} from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import {
  ADMIN_DASHBOARD,
  DIRECTOR_DASHBOARD,
  LEGAL_DASHBOARD,
  OPERATIONS_DASHBOARD,
  SALES_DASHBOARD,
} from '@/mocks/seed/dashboards';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import type {
  ApprovalRow,
  AreaRow,
  AreaTreeNode,
  ContractProgress,
  ContractRow,
  LegalReviewRow,
  PendingRecord,
  StatItem,
  UserRow,
} from '../types/dashboard';
import {
  ActivityCard,
  AreaTreeCard,
  DashboardHeader,
  PanelCard,
  PendingRecordsCard,
  ProgressCard,
  QuickLinksCard,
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

function contractQuery(status: ContractStatus | '', size: number): ContractListQuery {
  return { keyword: '', status, areaCode: '', contractType: '', page: 1, size };
}

function waitingDays(value: string): number {
  return Math.max(0, Math.floor((Date.now() - Date.parse(value)) / 86_400_000));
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

const CONTRACT_COLUMNS: Column<ContractRow>[] = [
  { key: 'code', header: 'Mã hợp đồng', width: 120, render: (r) => <CodeLink code={r.code} to={ROUTES.contractDetail(r.code)} /> },
  { key: 'customer', header: 'Khách hàng', render: (r) => <Stack primary={r.customer} secondary={r.service} /> },
  { key: 'status', header: 'Trạng thái', width: 180, render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
  { key: 'updated', header: 'Cập nhật', width: 90, render: (r) => r.updatedAt },
  {
    key: 'action',
    header: '',
    width: 116,
    align: 'end',
    render: (r) => (
      <ButtonLink to={ROUTES.contractDetail(r.code)} variant={r.action.variant}>
        {r.action.label}
      </ButtonLink>
    ),
  },
];

export function SalesWorkspace() {
  const data = SALES_DASHBOARD;
  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard title="Hợp đồng của tôi" subtitle="Hồ sơ do bạn phụ trách, mới cập nhật gần nhất" viewAllTo="/hop-dong">
          <DataTable columns={CONTRACT_COLUMNS} rows={data.contracts} rowKey={(r) => r.code} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <QuickLinksCard links={data.quickLinks} />
        <ProgressCard progress={data.progress} />
      </div>
    </div>
  );
}

/* ---------- 05.2 · Khai thác ---------- */

const AREA_COLUMNS: Column<AreaRow>[] = [
  { key: 'code', header: 'Mã khu vực', width: 120, render: (r) => <CodeLink code={r.code} to={`/khu-vuc/${encodeURIComponent(r.code)}`} /> },
  { key: 'name', header: 'Tên khu vực', render: (r) => <Stack primary={r.name} secondary={r.change} /> },
  { key: 'level', header: 'Cấp', width: 70, render: (r) => r.level },
  { key: 'parent', header: 'Khu vực cha', width: 170, render: (r) => r.parent },
  { key: 'status', header: 'Trạng thái', width: 110, align: 'end', render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
];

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

/* ---------- 05.4 · Pháp chế ---------- */

const LEGAL_COLUMNS: Column<LegalReviewRow>[] = [
  { key: 'code', header: 'Mã hợp đồng', width: 120, render: (r) => <CodeLink code={r.code} to={ROUTES.contractDetail(r.code)} /> },
  { key: 'customer', header: 'Khách hàng', render: (r) => <Stack primary={r.customer} secondary={r.service} /> },
  { key: 'approved', header: 'TP KD chấp thuận', width: 140, render: (r) => <Stack primary={r.approvedBy} secondary={r.approvedAt} /> },
  { key: 'deadline', header: 'Hạn xử lý', width: 130, render: (r) => <StatusBadge label={r.deadline.label} tone={r.deadline.tone} /> },
  {
    key: 'action',
    header: '',
    width: 90,
    align: 'end',
    render: (r) => <ButtonLink to={ROUTES.contractDetail(r.code)}>Rà soát</ButtonLink>,
  },
];

export function LegalWorkspace() {
  const data = LEGAL_DASHBOARD;
  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard
          title="Hợp đồng chờ rà soát pháp lý"
          subtitle="Đã được Trưởng phòng Kinh doanh chấp thuận"
          viewAllTo="/phe-duyet/cho-ra-soat"
        >
          <DataTable columns={LEGAL_COLUMNS} rows={data.reviews} rowKey={(r) => r.code} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <QuickLinksCard links={data.quickLinks} />
        <ActivityCard title="Hoạt động gần đây" items={data.activities} />
      </div>
    </div>
  );
}

/* ---------- 05.5 · Ban Giám đốc ---------- */

const APPROVAL_COLUMNS: Column<ApprovalRow>[] = [
  { key: 'code', header: 'Mã hợp đồng', width: 120, render: (r) => <CodeLink code={r.code} to={ROUTES.contractDetail(r.code)} /> },
  { key: 'customer', header: 'Khách hàng', render: (r) => <Stack primary={r.customer} secondary={r.service} /> },
  { key: 'value', header: 'Giá trị ước tính', width: 130, render: (r) => r.value },
  { key: 'term', header: 'Thời hạn', width: 90, render: (r) => r.term },
  {
    key: 'action',
    header: '',
    width: 150,
    align: 'end',
    render: (r) => <ButtonLink to={ROUTES.contractDetail(r.code)}>Xem &amp; phê duyệt</ButtonLink>,
  },
];

export function DirectorWorkspace() {
  const data = DIRECTOR_DASHBOARD;
  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard
          title="Hợp đồng chờ phê duyệt"
          subtitle="Đã qua Trưởng phòng Kinh doanh và Pháp chế"
          viewAllTo="/phe-duyet/cho-phe-duyet"
        >
          <DataTable columns={APPROVAL_COLUMNS} rows={data.approvals} rowKey={(r) => r.code} />
        </TableCard>
        <ActivityCard title="Kết quả phê duyệt gần đây" items={data.results} />
      </div>
      <div className="dash-main__side">
        <ProgressCard progress={data.progress} />
        <QuickLinksCard links={data.quickLinks} />
      </div>
    </div>
  );
}

/* ---------- 05.6 · Quản trị hệ thống ---------- */

const USER_COLUMNS: Column<UserRow>[] = [
  { key: 'username', header: 'Tài khoản', width: 90, render: (r) => <CodeLink code={r.username} to="/quan-tri/tai-khoan" /> },
  { key: 'name', header: 'Họ tên', render: (r) => <Stack primary={r.fullName} secondary={r.email} /> },
  {
    key: 'department',
    header: 'Phòng ban',
    width: 130,
    render: (r) => (
      <span className="dept-badge">
        <span className="dept-badge__dot" style={{ background: r.department.color }} />
        {r.department.name}
      </span>
    ),
  },
  { key: 'role', header: 'Vai trò', width: 170, render: (r) => r.role },
  { key: 'status', header: 'Trạng thái', width: 100, align: 'end', render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
];

export function AdminWorkspace() {
  const data = ADMIN_DASHBOARD;
  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard
          title="Tài khoản người dùng"
          subtitle="Mỗi tài khoản gắn với một phòng ban và vai trò"
          viewAllTo="/quan-tri/tai-khoan"
        >
          <DataTable columns={USER_COLUMNS} rows={data.users} rowKey={(r) => r.username} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <WorkflowCard {...data.workflow} editTo="/quan-tri/quy-trinh" />
        <ActivityCard title="Nhật ký gần đây" items={data.auditLog} />
      </div>
    </div>
  );
}
