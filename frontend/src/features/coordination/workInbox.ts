import type { IconName } from '@/components/icon/Icon';
import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { DEPARTMENTS, type Permission } from '@/constants/roles';
import { isContractExitCode, ROUTES } from '@/constants/routes';
import { allSigningSessions, canOpenApprovalCenter, signingPath, waitsForMe } from '@/features/approval-center/approvalCenter';
import { approvalApi, approvalReviewPath, type ReviewCoordination, type ReviewDocument } from '@/features/contracts/api/approvalApi';
import { contractExitApi, type ExitAttachment, type ExitKind, type ExitStage, type ExitTask } from '@/features/contracts/api/contractExitApi';
import { contractExitWork } from '@/features/contracts/utils/contractExitWork';
import { ApiError } from '@/features/contracts/api/contractHttp';
import type { ApprovalStepKey } from '@/features/contracts/types/contract';
import type { SigningInboxItem } from '@/features/contracts/types/signing';
import { customerCoordinationApi, type CustomerCoordination } from '@/features/customers/api/customerCoordinationApi';
import { accountingDashboardApi } from '@/features/dashboard/api/accountingDashboardApi';
import { boardDashboardApi } from '@/features/dashboard/api/boardDashboardApi';
import { legalDashboardApi } from '@/features/dashboard/api/legalDashboardApi';
import { operationsDashboardApi } from '@/features/dashboard/api/operationsDashboardApi';
import { salesDashboardApi } from '@/features/dashboard/api/salesDashboardApi';
import { ACTION_LABEL, actionPath, RECORD_TAB_LABEL, recordPath } from '@/features/dashboard/components/WorkQueue';
import type { WorkTask, WorkWaiting } from '@/features/dashboard/types/workQueue';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import type { OutputPeriod } from '@/features/outputs/types/output';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { paymentCancellationApi } from '@/features/payments/api/paymentCancellationApi';
import { paymentsApi } from '@/features/payments/api/paymentsApi';
import { paymentWorkflowApi } from '@/features/payments/api/paymentWorkflowApi';
import type { PaymentApprovalInboxItem, PaymentVolumeRow } from '@/features/payments/types/payment';
import { formatMoney, VOLUME_STATUS } from '@/features/payments/utils/paymentFormat';
import { formatDate, todayIso } from '@/utils/format';

export type WorkGroup = 'action' | 'tracking' | 'done';
export type WorkDomain = 'hop-dong' | 'bang-gia' | 'thanh-toan' | 'san-luong' | 'khu-vuc' | 'khach-hang';
export const DOMAINS: { key: WorkDomain; label: string }[] = [
  { key: 'hop-dong', label: 'Hợp đồng' }, { key: 'bang-gia', label: 'Bảng giá' }, { key: 'thanh-toan', label: 'Bảng thanh toán' },
  { key: 'san-luong', label: 'Sản lượng' }, { key: 'khu-vuc', label: 'Khu vực' }, { key: 'khach-hang', label: 'Khách hàng' },
];
export type WorkAttention = 'overdue' | 'due-soon' | 'waiting' | null;
export type WorkLink = { label: string; to: string | null };
export type WorkEvent = { at: string; title: string; actor?: string | null; text?: string | null };
export type OperationsScope = 'ra-soat-ky' | 'xac-nhan-san-luong' | 'ra-soat-cham-dut';

export type WorkItem = {
  id: string;
  group: WorkGroup;
  domain?: WorkDomain;
  recordType: string;
  icon: IconName;
  code: string;
  title: string;
  kindLabel: string;
  customer: string | null;
  from: string | null;
  holder: string | null;
  statusLabel: string;
  statusTone: BadgeTone;
  since: string | null;
  dueAt: string | null;
  attention: WorkAttention;
  content: string | null;
  record: string | null;
  actions: WorkLink[];
  history: WorkEvent[];
  operationsScope?: OperationsScope;
  exitKind?: ExitKind;
  periodId?: string;
  exit?: { contractCode: string; effectiveOn: string; attachments: ExitAttachment[]; kind: ExitKind; version: number; task: ExitTask };
  coordination?: { kind: 'contract'; item: ReviewCoordination } | { kind: 'customer'; item: CustomerCoordination };
};

export type WorkInboxResult = { items: WorkItem[]; failed: string[]; failedScopes: OperationsScope[]; deniedScopes: OperationsScope[] };

const DUE_SOON_DAYS = 3;
const WAITING_DAYS = 3;
const DONE_DAYS = 30;
const DAY = 86_400_000;

const RECORD_ICON: Record<string, IconName> = {
  Contract: 'file', Appendix: 'file-plus', PriceList: 'layers', CancelRequest: 'x-circle', WithdrawalRequest: 'arrow-right',
  Area: 'map-pin', VolumePeriod: 'activity', PaymentStatement: 'inbox', PaymentChangeRequest: 'edit', TerminationDocument: 'file',
  Customer: 'building',
};

export const departmentName = (code: string) => DEPARTMENTS[code as keyof typeof DEPARTMENTS]?.name ?? code;
const documentPath = (code: string) => isContractExitCode(code) ? ROUTES.contractExit(code)
  : code.startsWith('PL-') ? ROUTES.appendixDetail(code) : ROUTES.contractDetail(code);
const documentType = (code: string) => isContractExitCode(code) ? 'Hủy ngang / chấm dứt' : code.startsWith('PL-') ? 'Phụ lục' : 'Hợp đồng';
const daysSince = (value: string) => Math.max(0, Math.floor((Date.now() - Date.parse(value)) / DAY));

function dueAttention(due: string | null): WorkAttention {
  if (!due) return null;
  const day = formatDate(due).split('/').reverse().join('-');
  const days = (Date.parse(day) - Date.parse(todayIso())) / DAY;
  return days < 0 ? 'overdue' : days <= DUE_SOON_DAYS ? 'due-soon' : null;
}

function dueFromDays(days: number | null) {
  if (days === null) return null;
  return new Date(Date.parse(todayIso()) + days * DAY).toISOString().slice(0, 10);
}

function fromTask(task: WorkTask): WorkItem {
  const link = { recordType: task.recordType, code: task.code, ref: task.ref };
  const record = recordPath(link);
  const actions = [task.primaryAction, task.secondaryAction]
    .filter((action): action is NonNullable<typeof action> => Boolean(action))
    .map((action) => ({ label: ACTION_LABEL[action], to: actionPath(action, link) ?? record }));
  const dueAt = dueFromDays(task.dueInDays);
  return {
    id: `task:${task.recordType}:${task.code}:${task.kind}:${task.ref ?? ''}`,
    group: 'action', recordType: RECORD_TAB_LABEL[task.recordType] ?? task.recordLabel, icon: RECORD_ICON[task.recordType] ?? 'file',
    code: task.code, title: task.task, kindLabel: task.recordLabel, customer: task.subject || null,
    from: null, holder: task.assignment, statusLabel: task.statusLabel, statusTone: task.statusTone,
    since: task.since, dueAt,
    attention: dueAttention(dueAt) ?? (task.priority === 1 || task.waitDays >= WAITING_DAYS ? 'waiting' : null),
    content: task.statusNote, record, actions, history: [],
  };
}

function fromWaiting(row: WorkWaiting): WorkItem {
  const record = recordPath({ recordType: row.recordType, code: row.code, ref: row.ref });
  const holder = row.unassigned ? 'Chưa phân công' : row.person ?? row.step;
  return {
    id: `wait:${row.recordType}:${row.code}:${row.kind}:${row.ref ?? ''}`,
    group: 'tracking', recordType: RECORD_TAB_LABEL[row.recordType] ?? row.recordLabel, icon: RECORD_ICON[row.recordType] ?? 'file',
    code: row.code, title: row.step ? `Theo dõi bước ${row.step}` : `Theo dõi ${row.recordLabel.toLowerCase()}`,
    kindLabel: row.recordLabel, customer: row.subject || null, from: null, holder,
    statusLabel: row.statusLabel, statusTone: row.statusTone, since: row.since, dueAt: null,
    attention: row.waitDays >= WAITING_DAYS ? 'waiting' : null, content: row.title, record,
    actions: record ? [{ label: 'Mở hồ sơ', to: record }] : [], history: [],
  };
}

function fromContractCoordination(item: ReviewCoordination): WorkItem {
  const done = Boolean(item.reply) || Boolean(item.isClosed);
  const group: WorkGroup = done ? 'done' : item.isOutgoing ? 'tracking' : item.canReply ? 'action' : 'tracking';
  const due = item.responseDueDate ?? null;
  const history: WorkEvent[] = [{ at: item.requestedAt, title: 'Gửi yêu cầu phối hợp', actor: item.requestedBy, text: item.content }];
  if (item.reply && item.repliedAt) history.push({ at: item.repliedAt, title: 'Phản hồi', actor: item.repliedBy, text: item.reply });
  return {
    id: `coord:${item.id}`, group, recordType: documentType(item.documentCode), icon: 'users', code: item.documentCode,
    title: item.isOutgoing ? `Chờ ${departmentName(item.department)} phản hồi` : 'Phản hồi yêu cầu phối hợp xác minh',
    kindLabel: 'Yêu cầu phối hợp', customer: null,
    from: item.isOutgoing ? 'Bạn' : `${item.requestedBy} · Phòng Pháp chế`, holder: departmentName(item.department),
    statusLabel: item.reply ? 'Đã phản hồi' : item.isClosed ? 'Đã đóng' : 'Chờ phản hồi',
    statusTone: item.reply ? 'success' : item.isClosed ? 'neutral' : 'warning',
    since: item.requestedAt, dueAt: done ? null : due, attention: done ? null : dueAttention(due),
    content: item.content, record: documentPath(item.documentCode),
    actions: [{ label: 'Mở hồ sơ', to: documentPath(item.documentCode) }], history, coordination: { kind: 'contract', item },
  };
}

function fromCustomerCoordination(item: CustomerCoordination, canViewCustomer: boolean): WorkItem {
  const record = canViewCustomer ? ROUTES.customerDetail(item.customerCode) : null;
  const history: WorkEvent[] = [{ at: item.requestedAt, title: 'Yêu cầu phối hợp khi tạm ngưng khách hàng', actor: item.requestedBy, text: item.content }];
  if (item.reply && item.repliedAt) history.push({ at: item.repliedAt, title: 'Phản hồi', actor: item.repliedBy, text: item.reply });
  return {
    id: `customer-coord:${item.id}`, group: item.reply ? 'done' : 'action', recordType: 'Khách hàng', icon: 'building',
    code: item.customerCode, title: 'Phối hợp xử lý khách hàng tạm ngưng', kindLabel: 'Yêu cầu phối hợp',
    customer: item.customerName, from: `${item.requestedBy} · Phòng Kinh doanh`, holder: departmentName(item.department),
    statusLabel: item.reply ? 'Đã phản hồi' : 'Chờ phản hồi', statusTone: item.reply ? 'success' : 'warning',
    since: item.requestedAt, dueAt: null, attention: !item.reply && daysSince(item.requestedAt) >= WAITING_DAYS ? 'waiting' : null,
    content: item.content, record, actions: record ? [{ label: 'Mở khách hàng', to: record }] : [], history,
    coordination: { kind: 'customer', item },
  };
}

const DECISION: Record<string, string> = { approve: 'Đồng ý', revision: 'Yêu cầu chỉnh sửa', reject: 'Từ chối' };

function fromReviewedDocument(doc: ReviewDocument, step: ApprovalStepKey, userId: string): WorkItem | null {
  const mine = doc.steps.find((s) => s.key === step && s.assigneeId === userId && s.decidedAt);
  if (!mine?.decidedAt || daysSince(mine.decidedAt) > DONE_DAYS) return null;
  const code = doc.code ?? doc.title;
  const price = doc.documentType === 'price';
  const record = price ? ROUTES.priceListDetail(code) : documentPath(code);
  return {
    id: `done:${doc.roundId}:${mine.id}`, group: 'done', recordType: price ? 'Bảng giá' : documentType(code), icon: price ? 'layers' : 'file',
    code, title: step === 'legal' ? 'Rà soát pháp lý' : step === 'board' ? 'Phê duyệt' : 'Rà soát kinh doanh',
    kindLabel: `Lượt duyệt ${doc.roundNo}`, customer: doc.customerName, from: doc.submittedByName ?? doc.ownerName, holder: 'Bạn',
    statusLabel: mine.decision ? DECISION[mine.decision] : 'Đã xử lý', statusTone: mine.decision === 'approve' ? 'success' : mine.decision === 'reject' ? 'danger' : 'warning',
    since: mine.decidedAt, dueAt: null, attention: null, content: mine.comment, record,
    actions: [{ label: 'Xem lượt duyệt', to: approvalReviewPath(doc.id, step) }],
    history: [{ at: doc.submittedAt, title: 'Trình duyệt', actor: doc.submittedByName ?? doc.ownerName },
      { at: mine.decidedAt, title: mine.decision ? DECISION[mine.decision] : 'Đã xử lý', actor: 'Bạn', text: mine.comment }],
  };
}

type Source = { name: string; load: (signal: AbortSignal) => Promise<WorkItem[]>; pendingScope?: OperationsScope };

const PAY_DECISION: Record<string, { label: string; tone: BadgeTone }> = {
  Approve: { label: 'Đồng ý', tone: 'success' }, RequestRevision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' }, Reject: { label: 'Từ chối', tone: 'danger' },
};

function fromPaymentStep(row: PaymentApprovalInboxItem): WorkItem {
  const done = Boolean(row.decidedAt);
  const decision = row.decision ? PAY_DECISION[row.decision] : null;
  const since = row.decidedAt ?? row.assignedAt ?? row.submittedAt;
  return {
    id: `pay-step:${row.stepId}`, group: done ? 'done' : 'action', recordType: 'Bảng thanh toán', icon: 'inbox', code: row.code,
    title: `${row.stepName} bảng thanh toán`, kindLabel: `Lượt duyệt ${row.roundNo}`, customer: row.customerName,
    from: `${row.submittedByName} · Phòng Kế toán`, holder: 'Bạn',
    statusLabel: decision?.label ?? (done ? 'Đã xử lý' : row.stepState === 'Reviewing' ? 'Đang duyệt' : 'Chờ duyệt'),
    statusTone: decision?.tone ?? (done ? 'neutral' : 'info'), since, dueAt: null,
    attention: !done && daysSince(since) >= WAITING_DAYS ? 'waiting' : null,
    content: `${row.contractCode} · Kỳ ${formatPeriod(row.billingPeriod)} · ${formatMoney(row.totalAmount)} ₫`, record: ROUTES.paymentDetail(row.code),
    actions: [{ label: done ? 'Xem bảng thanh toán' : row.requiresSignature ? 'Mở để ký duyệt' : 'Mở để duyệt', to: ROUTES.paymentDetail(row.code) }],
    history: done && row.decidedAt ? [{ at: row.submittedAt, title: 'Trình duyệt', actor: row.submittedByName },
      { at: row.decidedAt, title: decision?.label ?? 'Đã xử lý', actor: 'Bạn' }] : [],
  };
}

async function allPages<T>(fetch: (page: number) => Promise<{ items: T[]; total: number; pageSize: number }>) {
  const first = await fetch(1);
  const rows = [...first.items];
  const pages = Math.ceil(first.total / first.pageSize);
  for (let page = 2; page <= pages; page++) rows.push(...(await fetch(page)).items);
  return rows;
}

function volumeRows(tab: 'pending' | 'done', signal: AbortSignal) {
  return allPages((page) => paymentsApi.volumeQueue(new URLSearchParams({ tab, page: String(page), pageSize: '100' }), signal));
}

function fromVolume(row: PaymentVolumeRow): WorkItem {
  const pending = row.status === 'Pending';
  const since = pending ? row.requestedAt : row.actedAt ?? row.requestedAt;
  return {
    id: `volume:${row.code}:${row.revision}`, group: pending ? 'action' : 'done', recordType: 'Bảng thanh toán', icon: 'activity', code: row.code,
    title: `Xác nhận sản lượng kỳ ${formatPeriod(row.billingPeriod)}`, kindLabel: 'Xác nhận sản lượng', customer: row.customerName,
    operationsScope: 'xac-nhan-san-luong',
    from: row.requestedBy ? `${row.requestedBy} · Phòng Kế toán` : 'Phòng Kế toán', holder: pending ? 'Phòng Khai thác' : row.actorName ?? 'Phòng Khai thác',
    statusLabel: VOLUME_STATUS[row.status].label, statusTone: VOLUME_STATUS[row.status].tone, since, dueAt: null,
    attention: pending && row.requestedAt && daysSince(row.requestedAt) >= WAITING_DAYS ? 'waiting' : null,
    content: row.contractCode, record: ROUTES.volumeReview(row.code),
    actions: [{ label: pending ? 'Đối chiếu và xác nhận' : 'Xem kết quả', to: ROUTES.volumeReview(row.code) }],
    history: !pending && row.actedAt ? [{ at: row.actedAt, title: VOLUME_STATUS[row.status].label, actor: row.actorName }] : [],
  };
}

function volumeSources(withDone: boolean): Source[] {
  const pending: Source = { name: 'Yêu cầu chờ xác nhận sản lượng', pendingScope: 'xac-nhan-san-luong',
    load: async (signal) => (await volumeRows('pending', signal)).filter((row) => row.status === 'Pending').map(fromVolume) };
  return withDone ? [pending, { name: 'Kết quả xác nhận sản lượng',
    load: async (signal) => (await volumeRows('done', signal)).map(fromVolume) }] : [pending];
}

function fromPeriod(period: OutputPeriod): WorkItem {
  const pending = period.status === 'Confirmed';
  const returned = Boolean(period.returnReason);
  const since = pending ? period.submittedAt : period.lockedAt;
  const record = ROUTES.outputPeriod(period.id);
  const statusLabel = pending ? 'Chờ rà soát' : returned ? 'Đã yêu cầu hoàn thiện' : 'Đã khóa kỳ';
  return {
    id: `period-review:${period.id}`, group: pending ? 'action' : 'done', operationsScope: 'ra-soat-ky',
    periodId: period.id, recordType: 'Kỳ sản lượng', icon: 'lock', code: period.contractCode,
    title: `Rà soát kỳ ${formatPeriod(period.billingPeriod)}`, kindLabel: 'Rà soát kỳ sản lượng', customer: period.customer,
    from: period.submittedBy, holder: period.lockedBy ?? 'Trưởng phòng Khai thác',
    statusLabel, statusTone: pending ? 'info' : returned ? 'warning' : 'success',
    since, dueAt: null, attention: pending && since && daysSince(since) >= WAITING_DAYS ? 'waiting' : null,
    content: period.returnReason, record,
    actions: [{ label: pending ? 'Mở chi tiết rà soát' : 'Xem kỳ sản lượng', to: record }],
    history: !pending && since ? [{ at: since, title: statusLabel, actor: period.lockedBy }] : [],
  };
}

function periodSources(withDone: boolean): Source[] {
  const load = (status: string) => async (signal: AbortSignal) =>
    (await allPages((page) => outputsApi.periodsPage(new URLSearchParams({ paged: 'true', status, page: String(page) }), signal))).map(fromPeriod);
  const pending: Source = { name: 'Kỳ sản lượng chờ rà soát', pendingScope: 'ra-soat-ky', load: load('Confirmed') };
  return withDone ? [pending, { name: 'Kỳ đã khóa', load: load('Locked') },
    { name: 'Kỳ đã yêu cầu hoàn thiện', load: load('returned') }] : [pending];
}

const STEP_TITLE: Record<string, string> = { sales: 'Rà soát kinh doanh', legal: 'Rà soát pháp lý', board: 'Phê duyệt' };

function fromPendingDocument(doc: ReviewDocument, step: ApprovalStepKey): WorkItem {
  const code = doc.code ?? doc.title;
  const price = doc.documentType === 'price';
  return {
    id: `review:${doc.roundId}:${step}`, group: 'action', recordType: price ? 'Bảng giá' : documentType(code), icon: price ? 'layers' : 'file',
    code, title: `${STEP_TITLE[step]} · ${doc.title}`, kindLabel: `Lượt duyệt ${doc.roundNo}`, customer: doc.customerName,
    from: doc.submittedByName ?? doc.ownerName, holder: 'Bạn', statusLabel: 'Chờ xử lý', statusTone: 'warning',
    since: doc.submittedAt, dueAt: null, attention: daysSince(doc.submittedAt) >= WAITING_DAYS ? 'waiting' : null,
    content: doc.pendingTask ?? null, record: price ? ROUTES.priceListDetail(code) : documentPath(code),
    actions: [{ label: 'Mở lượt duyệt', to: approvalReviewPath(doc.id, step) }],
    history: [{ at: doc.submittedAt, title: 'Trình duyệt', actor: doc.submittedByName ?? doc.ownerName }],
  };
}

const SIGN_DOC: Record<SigningInboxItem['documentType'], string> = { contract: 'Hợp đồng', appendix: 'Phụ lục', exit: 'Hủy ngang / chấm dứt', payment: 'Bảng thanh toán' };

function fromSigning(row: SigningInboxItem): WorkItem {
  const mine = waitsForMe(row);
  const expired = Date.parse(row.expiresAt) <= Date.now();
  const to = signingPath(row);
  return {
    id: `sign:${row.sessionId}`, group: mine ? 'action' : 'tracking', recordType: SIGN_DOC[row.documentType],
    icon: row.documentType === 'payment' ? 'inbox' : 'file', code: row.code, title: mine ? `Ký ${row.title}` : `Chờ khách hàng ký ${row.title}`,
    kindLabel: SIGN_DOC[row.documentType], customer: row.customerName, from: row.requestedByName, holder: mine ? 'Bạn' : 'Khách hàng',
    statusLabel: expired ? 'Hết hạn ký' : mine ? 'Chờ tôi ký' : 'Chờ khách hàng ký', statusTone: expired ? 'danger' : mine ? 'info' : 'neutral',
    since: row.customerSignedAt ?? row.sentAt, dueAt: row.expiresAt.slice(0, 10), attention: dueAttention(row.expiresAt),
    content: row.title, record: to, actions: to ? [{ label: mine ? 'Mở để ký' : 'Xem tiến độ ký', to }] : [],
    history: [{ at: row.sentAt, title: 'Gửi ký', actor: row.requestedByName },
      ...(row.customerSignedAt ? [{ at: row.customerSignedAt, title: 'Khách hàng đã ký' }] : [])],
  };
}
export type Viewer = { id: string; role: string; can: (permission: Permission) => boolean };

const tasksAndWaiting = (data: { tasks: WorkTask[]; waiting: WorkWaiting[] }, skip?: (task: WorkTask) => boolean) =>
  [...data.tasks.filter((task) => !skip?.(task)).map(fromTask), ...data.waiting.map(fromWaiting)];

function dashboardSource(role: string, hasPeriodReview: boolean): Source | null {
  const name = 'Công việc theo vai trò';
  switch (role) {
    case 'NV_KD': return { name, load: async (s) => tasksAndWaiting(await salesDashboardApi.get(s)) };
    case 'TP_KD': return { name, load: async (s) => tasksAndWaiting(await salesDashboardApi.getManager(s)) };
    case 'NV_KTOAN': return { name, load: async (s) => tasksAndWaiting(await accountingDashboardApi.get(s)) };
    case 'NV_PC': case 'TP_PC': return { name, load: async (s) => tasksAndWaiting(await legalDashboardApi.get(s)) };
    case 'GD': case 'TGD':
      return { name, load: async (s) => tasksAndWaiting(await boardDashboardApi.get(s),
        (task) => task.recordType === 'PaymentStatement' && task.primaryAction === 'pay-approve') };
    case 'NV_KT': return { name, load: async (s) => tasksAndWaiting(await operationsDashboardApi.getStaff(s)) };
    case 'TP_KT': return { name, load: async (s) => {
      const data = await operationsDashboardApi.getManager(s);
      return tasksAndWaiting({ tasks: data.tasks.filter((task) => task.kind !== 'VolumeLock'),
        waiting: hasPeriodReview ? data.waiting.filter((row) => row.kind !== 'Returned') : data.waiting });
    } };
    default: return null;
  }
}

const REVIEW_STEP: Record<string, ApprovalStepKey> = { TP_KD: 'sales', NV_PC: 'legal', TP_PC: 'legal', GD: 'board', TGD: 'board' };

const RECORD_DOMAIN: Record<string, WorkDomain> = {
  Contract: 'hop-dong', Appendix: 'hop-dong', CancelRequest: 'hop-dong', WithdrawalRequest: 'hop-dong', TerminationDocument: 'hop-dong',
  PriceList: 'bang-gia', PaymentStatement: 'thanh-toan', PaymentChangeRequest: 'thanh-toan', VolumePeriod: 'san-luong', Area: 'khu-vuc', Customer: 'khach-hang',
};
const PREFIX_DOMAIN: Record<string, WorkDomain> = {
  coord: 'hop-dong', exit: 'hop-dong', 'customer-coord': 'khach-hang', 'pay-step': 'thanh-toan', 'pay-assign': 'thanh-toan',
  'pay-revision': 'thanh-toan', review: 'hop-dong', sign: 'hop-dong', 'pay-cancel': 'thanh-toan', unlock: 'san-luong', volume: 'san-luong',
  'period-review': 'san-luong',
};

function domainOf(item: WorkItem): WorkDomain {
  const [prefix, raw] = item.id.split(':');
  if (prefix === 'task' || prefix === 'wait') return RECORD_DOMAIN[raw] ?? 'hop-dong';
  if (prefix === 'done') return item.recordType === 'Bảng giá' ? 'bang-gia' : 'hop-dong';
  return PREFIX_DOMAIN[prefix] ?? 'hop-dong';
}

const EXIT_STAGE: Record<string, ExitStage> = { NV_PC: 'legal', TP_PC: 'legal', NV_KT: 'operations', TP_KT: 'operations', NV_KTOAN: 'accounting', TP_KTOAN: 'accounting' };
const EXIT_TASK: Record<ExitStage, string> = { legal: 'Rà soát pháp lý', operations: 'Đối soát sản lượng và chi phí khi chấm dứt', accounting: 'Xác nhận nghĩa vụ tài chính' };
const EXIT_KIND: Record<string, string> = { cancellation: 'Hủy ngang', termination: 'Chấm dứt trước hạn' };
const EXIT_DEPARTMENT: Record<ExitStage, string> = { legal: 'PC', operations: 'KT', accounting: 'KTOAN' };

function exitSource({ id, role, can }: Viewer): Source | null {
  const stage = EXIT_STAGE[role];
  if (!stage || (stage !== 'legal' && !can('outputs.view'))) return null;
  return { name: 'Yêu cầu rà soát hủy ngang / chấm dứt', pendingScope: 'ra-soat-cham-dut', load: async (s) => (await contractExitApi.list(s)).flatMap((row) => {
    const task = row.tasks.find((t) => t.stage === stage);
    if (!task) return [];
    const { group, label: statusLabel, waitingSales, assignable } = contractExitWork(row, task, id);
    const done = group === 'done';
    const record = ROUTES.contractExit(row.code);
    const since = done && task.confirmedAt ? task.confirmedAt : row.requestedOn;
    return [{
      id: `exit:${row.code}:${stage}`, group, recordType: 'Hủy ngang / chấm dứt', icon: 'file', code: row.code,
      operationsScope: 'ra-soat-cham-dut',
      exitKind: row.kind,
      exit: stage === 'operations' ? { contractCode: row.contractCode, effectiveOn: row.effectiveOn,
        attachments: row.attachments ?? [], kind: row.kind, version: row.version, task } : undefined,
      title: `Yêu cầu ${EXIT_TASK[stage].toLowerCase()}`, kindLabel: EXIT_KIND[row.kind] ?? row.kind, customer: row.customerName,
      from: 'Phòng Kinh doanh', holder: waitingSales ? 'Phòng Kinh doanh' : departmentName(EXIT_DEPARTMENT[stage]),
      statusLabel, statusTone: done ? 'success' : waitingSales ? 'neutral' : 'warning', since, dueAt: null,
      attention: group === 'action' && daysSince(row.requestedOn) >= WAITING_DAYS ? 'waiting' : null,
      content: `${row.contractCode} · ${row.reason}`, record,
      actions: [{ label: assignable ? 'Mở hồ sơ để phân công' : group === 'action'
        ? (stage === 'operations' ? 'Mở hồ sơ để đối soát' : 'Mở hồ sơ để xác nhận') : 'Xem hồ sơ', to: record }],
      history: task.note && task.confirmedAt ? [{ at: task.confirmedAt, title: 'Xác nhận', text: task.note }] : [],
    } satisfies WorkItem];
  }) };
}

const coordinationSources = ({ can }: Viewer): Source[] => [
  { name: 'Yêu cầu phối hợp hồ sơ', load: async (s) => (await approvalApi.coordinationInbox(s)).map(fromContractCoordination) },
  { name: 'Phối hợp khách hàng tạm ngưng', load: async () => (await customerCoordinationApi.inbox()).map((item) => fromCustomerCoordination(item, can('customers.view'))) },
];

function sources(viewer: Viewer, withDone: boolean): Source[] {
  const { role, can } = viewer;
  const list: Source[] = [];
  const operations = role === 'NV_KT' || role === 'TP_KT';
  const hasPeriodReview = operations && can('outputs.lock');
  const dashboard = dashboardSource(role, hasPeriodReview);
  if (dashboard) list.push(dashboard);
  list.push(...coordinationSources(viewer));
  const exits = exitSource(viewer);
  if (exits) list.push(exits);

  const payApprover = role === 'TP_KTOAN' || role === 'GD' || role === 'TGD';
  if (payApprover && can('payments.view')) list.push({ name: 'Duyệt bảng thanh toán', load: async (s) => (await paymentsApi.approvalInbox(false, s)).items.map(fromPaymentStep) });
  if (role === 'TP_KTOAN' && can('approvals.assign')) list.push({ name: 'Phân công duyệt thanh toán', load: async (s) => (await paymentWorkflowApi.assignments(s)).map((row) => ({
    id: `pay-assign:${row.progress?.stepId ?? row.id}`, group: 'action' as const, recordType: 'Bảng thanh toán', icon: 'inbox' as const, code: row.code,
    title: `Phân công ${row.progress?.step ?? 'người duyệt'}`, kindLabel: 'Phân công', customer: row.customerName, from: null,
    holder: 'Phòng Kế toán', statusLabel: 'Chờ phân công', statusTone: 'warning' as const, since: row.progress?.waitingSince ?? row.updatedAt,
    dueAt: null, attention: daysSince(row.progress?.waitingSince ?? row.updatedAt) >= WAITING_DAYS ? 'waiting' as const : null,
    content: `${row.contractCode} · Kỳ ${formatPeriod(row.billingPeriod)}`, record: ROUTES.paymentDetail(row.code),
    actions: [{ label: 'Phân công', to: ROUTES.paymentDetail(row.code, true) }], history: [],
  })) });
  if (can('payments.approve-revision')) list.push({ name: 'Yêu cầu chỉnh sửa bảng thanh toán', load: async (s) => (await paymentsApi.pendingRevisions(s)).map((row) => ({
    id: `pay-revision:${row.requestId}`, group: 'action' as const, recordType: 'Bảng thanh toán', icon: 'edit' as const, code: row.code,
    title: 'Xem xét yêu cầu chỉnh sửa bảng thanh toán', kindLabel: 'Yêu cầu chỉnh sửa', customer: row.customerName,
    from: `${row.requestedBy} · Phòng Kế toán`, holder: 'Ban Giám đốc', statusLabel: 'Chờ quyết định', statusTone: 'warning' as const,
    since: row.requestedAt, dueAt: null, attention: daysSince(row.requestedAt) >= WAITING_DAYS ? 'waiting' as const : null,
    content: row.reason, record: ROUTES.paymentRevisionReview(row.code),
    actions: [{ label: 'Xem xét yêu cầu', to: ROUTES.paymentRevisionReview(row.code) }],
    history: [{ at: row.requestedAt, title: 'Gửi yêu cầu chỉnh sửa', actor: row.requestedBy, text: row.reason }],
  })) });
  if (can('payments.cancel-approve')) list.push({ name: 'Đề nghị hủy bảng thanh toán', load: async (s) => (await paymentCancellationApi.pending(s)).map((row) => ({
    id: `pay-cancel:${row.requestId}`, group: 'action' as const, recordType: 'Bảng thanh toán', icon: 'x-circle' as const, code: row.statement.code,
    title: 'Xem xét đề nghị hủy bảng thanh toán', kindLabel: 'Đề nghị hủy', customer: row.statement.customerName,
    from: `${row.requestedBy} · Phòng Kế toán`, holder: 'Ban Giám đốc', statusLabel: 'Chờ quyết định', statusTone: 'warning' as const,
    since: row.requestedAt, dueAt: null, attention: daysSince(row.requestedAt) >= WAITING_DAYS ? 'waiting' as const : null,
    content: row.reason, record: ROUTES.paymentCancellationDetail(row.statement.id),
    actions: [{ label: 'Xem xét đề nghị', to: ROUTES.paymentCancellationDetail(row.statement.id) }],
    history: [{ at: row.requestedAt, title: 'Gửi đề nghị hủy', actor: row.requestedBy, text: row.reason }],
  })) });
  if (can('outputs.unlock.decide')) list.push({ name: 'Đề nghị mở khóa kỳ', load: async (s) => (await outputsApi.unlockRequests('', '', 'Pending', s)).map((row) => ({
    id: `unlock:${row.id}`, group: 'action' as const, recordType: 'Kỳ sản lượng', icon: 'lock' as const, code: row.code,
    title: 'Xem xét đề nghị mở khóa kỳ sản lượng', kindLabel: 'Đề nghị mở khóa', customer: row.queue?.customer ?? null,
    from: `${row.submittedBy} · Phòng Khai thác`, holder: 'Ban Giám đốc', statusLabel: 'Chờ quyết định', statusTone: 'warning' as const,
    since: row.submittedAt, dueAt: null, attention: daysSince(row.submittedAt) >= WAITING_DAYS ? 'waiting' as const : null,
    content: `${row.contract} · Kỳ ${formatPeriod(row.period)}`, record: ROUTES.outputUnlock(row.id),
    actions: [{ label: 'Xem xét đề nghị', to: ROUTES.outputUnlock(row.id) }], history: [],
  })) });
  if (hasPeriodReview) list.push(...periodSources(withDone));
  if (can('payments.confirm-volume')) list.push(...volumeSources(operations && withDone));

  const step = REVIEW_STEP[role];
  if (step && withDone) list.push({ name: 'Hồ sơ đã xử lý', load: async (s) => (await approvalApi.inbox(step, true, s))
    .map((doc) => fromReviewedDocument(doc, step, viewer.id)).filter((item): item is WorkItem => Boolean(item)) });
  return list;
}

export async function loadWorkInbox(viewer: Viewer, signal: AbortSignal, withDone = true): Promise<WorkInboxResult> {
  return collect(canOpenApprovalCenter(viewer) ? coordinationSources(viewer) : sources(viewer, withDone), signal);
}

export type WorkScope = 'duyet-kinh-doanh' | 'phe-duyet' | 'duyet-thanh-toan' | 'cho-ky' | OperationsScope;

export const hasExitReview = (role: string) => Boolean(EXIT_STAGE[role]);

function scopeSources(viewer: Viewer, scope: WorkScope): Source[] {
  const review = (step: ApprovalStepKey): Source[] => [
    { name: 'Hồ sơ chờ xử lý', load: async (s) => (await approvalApi.inbox(step, false, s)).map((doc) => fromPendingDocument(doc, step)) },
    { name: 'Hồ sơ đã xử lý', load: async (s) => (await approvalApi.inbox(step, true, s))
      .map((doc) => fromReviewedDocument(doc, step, viewer.id)).filter((item): item is WorkItem => Boolean(item)) },
  ];
  switch (scope) {
    case 'duyet-kinh-doanh': return review('sales');
    case 'phe-duyet': return review('board');
    case 'duyet-thanh-toan': return [
      { name: 'Bảng thanh toán chờ duyệt', load: async (s) => (await paymentsApi.approvalInbox(false, s)).items.map(fromPaymentStep) },
      { name: 'Bảng thanh toán đã duyệt', load: async (s) => (await paymentsApi.approvalInbox(true, s)).items.map(fromPaymentStep) },
    ];
    case 'cho-ky': return [{ name: 'Hồ sơ chờ ký', load: async (s) => (await allSigningSessions(s)).map(fromSigning) }];
    case 'ra-soat-ky': return viewer.can('outputs.lock') ? periodSources(true) : [];
    case 'xac-nhan-san-luong': return viewer.can('payments.confirm-volume') ? volumeSources(true) : [];
    case 'ra-soat-cham-dut': { const exits = exitSource(viewer); return exits ? [exits] : []; }
  }
}

export function loadScopedWork(viewer: Viewer, scope: WorkScope, signal: AbortSignal) {
  return collect(scopeSources(viewer, scope), signal);
}

async function collect(list: Source[], signal: AbortSignal): Promise<WorkInboxResult> {
  const results = await Promise.allSettled(list.map((source) => source.load(signal)));
  const seen = new Set<string>();
  const items: WorkItem[] = [];
  const failed: string[] = [];
  const failedScopes: OperationsScope[] = [];
  const deniedScopes: OperationsScope[] = [];
  results.forEach((result, index) => {
    const { name, pendingScope } = list[index];
    if (result.status === 'rejected') {
      if (pendingScope && result.reason instanceof ApiError && result.reason.status === 403) {
        deniedScopes.push(pendingScope);
      } else {
        failed.push(name);
        if (pendingScope) failedScopes.push(pendingScope);
      }
      return;
    }
    result.value.forEach((item) => {
      const last = item.history.at(-1)?.at ?? item.since;
      if (seen.has(item.id) || (item.group === 'done' && !item.operationsScope && last && daysSince(last) > DONE_DAYS)) return;
      seen.add(item.id);
      items.push({ ...item, domain: domainOf(item) });
    });
  });
  return { items, failed, failedScopes, deniedScopes };
}

const ATTENTION_RANK: Record<string, number> = { overdue: 0, 'due-soon': 1, waiting: 2 };
const GROUP_RANK: Record<WorkGroup, number> = { action: 0, tracking: 1, done: 2 };

export function sortWork(items: WorkItem[]) {
  return [...items].sort((a, b) =>
    (ATTENTION_RANK[a.attention ?? ''] ?? 3) - (ATTENTION_RANK[b.attention ?? ''] ?? 3)
    || GROUP_RANK[a.group] - GROUP_RANK[b.group]
    || (a.group === 'done' ? compareWorkDate(b, a) : compareWorkDate(a, b)));
}

export function compareWorkDate(a: WorkItem, b: WorkItem) {
  return (Date.parse(a.since ?? '') || 0) - (Date.parse(b.since ?? '') || 0);
}
