import type { IconName } from '@/components/icon/Icon';
import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import type { Permission } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { approvalApi, approvalReviewPath, type ReviewDocument } from '@/features/contracts/api/approvalApi';
import { signingApi } from '@/features/contracts/api/signingApi';
import type { SigningInboxItem } from '@/features/contracts/types/signing';
import { boardDashboardApi } from '@/features/dashboard/api/boardDashboardApi';
import { recordPath } from '@/features/dashboard/components/WorkQueue';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import { unlockStatus } from '@/features/outputs/components/OutputUnlockParts';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { PAYMENT_STATUS_LABEL, PAYMENT_STATUS_TONE, paymentCancellationApi } from '@/features/payments/api/paymentCancellationApi';
import { paymentsApi } from '@/features/payments/api/paymentsApi';
import type { PaymentApprovalInboxItem } from '@/features/payments/types/payment';
import { SOURCES } from '@/features/payments/pages/PaymentRevisionPage';
import { formatMoney, PAYMENT_STATUS } from '@/features/payments/utils/paymentFormat';

export type CenterGroup = 'ho-so' | 'thanh-toan' | 'ky' | 'huy' | 'chinh-sua' | 'mo-khoa' | 'huy-hd';
export type CenterView = 'cho-xu-ly' | 'theo-doi' | 'da-xu-ly';

export const GROUPS: { key: CenterGroup; label: string; icon: IconName; views: CenterView[] }[] = [
  { key: 'ho-so', label: 'Duyệt hồ sơ', icon: 'file', views: ['cho-xu-ly', 'theo-doi', 'da-xu-ly'] },
  { key: 'thanh-toan', label: 'Duyệt thanh toán', icon: 'inbox', views: ['cho-xu-ly', 'da-xu-ly'] },
  { key: 'ky', label: 'Chờ ký', icon: 'edit', views: ['cho-xu-ly', 'theo-doi'] },
  { key: 'huy', label: 'Đề nghị hủy', icon: 'x-circle', views: ['cho-xu-ly'] },
  { key: 'chinh-sua', label: 'Yêu cầu chỉnh sửa', icon: 'edit', views: ['cho-xu-ly'] },
  { key: 'mo-khoa', label: 'Mở khóa kỳ', icon: 'lock', views: ['cho-xu-ly', 'da-xu-ly'] },
  { key: 'huy-hd', label: 'Hủy hợp đồng', icon: 'x-circle', views: ['cho-xu-ly'] },
];

export type CenterRow = {
  id: string;
  group: CenterGroup;
  view: CenterView;
  code: string;
  title: string;
  customer: string | null;
  meta: string | null;
  reason: string | null;
  by: string | null;
  at: string;
  status: { label: string; tone: BadgeTone };
  to: string | null;
  amount?: number;
  statementId?: string;
  document?: ReviewDocument;
  payment?: PaymentApprovalInboxItem;
  signingDocument?: string;
};

export type CenterData = { rows: CenterRow[]; failed: string[]; failedGroups: CenterGroup[] };
export type Viewer = { role: string; can: (permission: Permission) => boolean };
export const canOpenApprovalCenter = ({ role, can }: Viewer) =>
  (role === 'GD' || role === 'TGD') && can('approvals.approve');
type Source = { name: string; groups: CenterGroup[]; load: (signal: AbortSignal) => Promise<CenterRow[]> };

const DOCUMENT_LABEL = { contract: 'Hợp đồng', appendix: 'Phụ lục', exit: 'Văn bản hủy ngang/chấm dứt', price: 'Bảng giá', payment: 'Bảng thanh toán' } as const;

/** Hợp đồng, phụ lục: khách hàng ký trước, đại diện công ty ký sau; bảng thanh toán do công ty ký. */
export const waitsForMe = (row: SigningInboxItem) => row.documentType === 'payment' || Boolean(row.customerSignedAt);

export const signingPath = (row: SigningInboxItem) => row.documentType === 'payment'
  ? row.paymentId ? ROUTES.paymentWorkflow(row.paymentId) : null
  : ROUTES.signingProgress(row.code, row.documentType);

export async function allSigningSessions(signal: AbortSignal) {
  const items: SigningInboxItem[] = [];
  for (let page = 1; ; page += 1) {
    const result = await signingApi.inbox({ page, size: 100 }, signal);
    items.push(...result.items);
    if (items.length >= result.total || result.items.length === 0) return items;
  }
}

const GROUP_ACCESS: Record<CenterGroup, (viewer: Viewer) => boolean> = {
  'ho-so': ({ can }) => can('approvals.approve'),
  'thanh-toan': ({ can }) => can('approvals.approve') && can('payments.view'),
  ky: ({ can }) => can('contracts.view'),
  huy: ({ can }) => can('payments.cancel-approve'),
  'chinh-sua': ({ can }) => can('payments.approve-revision'),
  'mo-khoa': ({ can }) => can('outputs.view') && can('outputs.unlock.decide'),
  'huy-hd': ({ role, can }) => (role === 'GD' || role === 'TGD') && can('contracts.view'),
};

export const availableGroups = (viewer: Viewer) => GROUPS.filter((group) => GROUP_ACCESS[group.key](viewer));

function sources({ role, can }: Viewer): Source[] {
  const list: Source[] = [];
  const board = role === 'GD' || role === 'TGD';
  if (can('approvals.approve')) list.push({ name: 'Duyệt hồ sơ', groups: ['ho-so'], load: async (s) => (await approvalApi.inbox('board', false, s)).map((doc) => ({
    id: `doc:${doc.roundId}`, group: 'ho-so', view: 'cho-xu-ly', code: doc.code || doc.id, title: doc.title,
    customer: doc.customerName, meta: `${DOCUMENT_LABEL[doc.documentType ?? 'contract']} · ${formatMoney(doc.value)} ₫ · Lượt ${doc.roundNo}`,
    reason: null, by: doc.submittedByName ?? doc.ownerName, at: doc.submittedAt,
    status: { label: 'Chờ phê duyệt', tone: 'warning' }, to: approvalReviewPath(doc.id, 'board'), document: doc,
  })) });
  if (GROUP_ACCESS['thanh-toan']({ role, can })) list.push({ name: 'Duyệt thanh toán', groups: ['thanh-toan'], load: async (s) => (await paymentsApi.approvalInbox(false, s)).items.map((row) => ({
    id: `pay:${row.stepId}`, group: 'thanh-toan', view: 'cho-xu-ly', code: row.code, title: `Bảng thanh toán kỳ ${formatPeriod(row.billingPeriod)}`,
    customer: row.customerName, meta: `${row.contractCode} · ${row.stepName}${row.requiresSignature ? ' · cần ký duyệt' : ''}`,
    reason: null, by: row.submittedByName, at: row.assignedAt ?? row.submittedAt,
    status: { label: row.stepState === 'Reviewing' ? 'Đang duyệt' : 'Chờ duyệt', tone: 'warning' },
    to: ROUTES.paymentDetail(row.code), amount: row.totalAmount, statementId: row.statementId, payment: row,
  })) });
  if (can('contracts.view')) list.push({ name: 'Chờ ký', groups: ['ky'], load: async (s) => (await allSigningSessions(s)).filter(row => row.documentType !== 'payment' || can('payments.view')).map((row) => {
    const mine = waitsForMe(row);
    return {
      id: `sign:${row.sessionId}`, group: 'ky', view: mine ? 'cho-xu-ly' : 'theo-doi', code: row.code, title: row.title,
      signingDocument: `${row.documentType}:${row.code}`,
      customer: row.customerName, meta: `${DOCUMENT_LABEL[row.documentType]} · Hết hạn ký ${new Date(row.expiresAt).toLocaleDateString('vi-VN')}`,
      reason: null, by: row.requestedByName, at: row.customerSignedAt ?? row.sentAt,
      status: mine ? { label: 'Chờ tôi ký', tone: 'info' } : { label: 'Chờ khách hàng ký', tone: 'neutral' }, to: signingPath(row),
    } satisfies CenterRow;
  }) });
  if (can('payments.cancel-approve')) list.push({ name: 'Đề nghị hủy', groups: ['huy'], load: async (s) => (await paymentCancellationApi.pending(s)).map((row) => ({
    id: `pay-cancel:${row.requestId}`, group: 'huy', view: 'cho-xu-ly', code: row.statement.code,
    title: `Hủy bảng thanh toán kỳ ${formatPeriod(row.statement.billingPeriod)}`, customer: row.statement.customerName,
    meta: `${row.statement.contractCode} · ${formatMoney(row.statement.totalAmount)} ₫ · Bảng đang ở trạng thái ${(PAYMENT_STATUS_LABEL[row.statement.status] ?? row.statement.status).toLowerCase()}`,
    reason: row.reason, by: row.requestedBy, at: row.requestedAt,
    status: { label: 'Chờ quyết định', tone: PAYMENT_STATUS_TONE[row.statement.status] === 'danger' ? 'danger' : 'warning' },
    to: ROUTES.paymentCancellationDetail(row.statement.id),
  })) });
  if (can('payments.approve-revision')) list.push({ name: 'Yêu cầu chỉnh sửa', groups: ['chinh-sua'], load: async (s) => (await paymentsApi.pendingRevisions(s)).map((row) => ({
    id: `pay-revision:${row.requestId}`, group: 'chinh-sua', view: 'cho-xu-ly', code: row.code,
    title: SOURCES.find((source) => source.value === row.source)?.label ?? 'Yêu cầu chỉnh sửa', customer: row.customerName,
    meta: `${row.contractCode} · Kỳ ${formatPeriod(row.billingPeriod)} · Bảng đang ở trạng thái ${(PAYMENT_STATUS[row.status]?.label ?? row.status).toLowerCase()}`,
    reason: row.reason, by: row.requestedBy, at: row.requestedAt,
    status: { label: 'Chờ quyết định', tone: 'warning' }, to: ROUTES.paymentRevisionReview(row.code),
  })) });
  if (GROUP_ACCESS['mo-khoa']({ role, can })) list.push({ name: 'Mở khóa kỳ', groups: ['mo-khoa'], load: async (s) => (await outputsApi.unlockRequests('', '', undefined, s)).map((row) => {
    const payments = row.queue?.payments.length ?? 0;
    return {
      id: `unlock:${row.id}`, group: 'mo-khoa', view: row.status === 'Pending' ? 'cho-xu-ly' : 'da-xu-ly', code: row.code,
      title: `Mở khóa kỳ ${formatPeriod(row.period)}`, customer: row.queue?.customer ?? null,
      meta: [row.contract, row.queue?.scope, row.queue ? `${row.queue.lineCount} dòng sản lượng` : null,
        payments ? `${payments} bảng thanh toán bị ảnh hưởng` : null].filter(Boolean).join(' · '),
      reason: row.status === 'Pending' ? null : row.decisionNote, by: row.status === 'Pending' ? row.submittedBy : row.decidedBy ?? row.submittedBy,
      at: row.status === 'Pending' ? row.submittedAt : row.decidedAt ?? row.submittedAt,
      status: unlockStatus(row.status), to: ROUTES.outputUnlock(row.id),
    } satisfies CenterRow;
  }) });
  if (board && can('contracts.view')) list.push({ name: 'Hủy hợp đồng và theo dõi', groups: ['huy-hd', 'ho-so', 'ky'], load: async (s) => {
    const data = await boardDashboardApi.get(s);
    const cancels = data.tasks.filter((task) => task.recordType === 'CancelRequest').map((task): CenterRow => ({
      id: `contract-cancel:${task.code}:${task.ref ?? ''}`, group: 'huy-hd', view: 'cho-xu-ly', code: task.code, title: task.title || task.task,
      customer: task.subject || null, meta: task.statusNote, reason: null, by: task.assignment, at: task.since,
      status: { label: task.statusLabel, tone: task.statusTone }, to: recordPath({ recordType: task.recordType, code: task.code, ref: task.ref }),
    }));
    const tracking = data.waiting.map((row): CenterRow => {
      const signing = row.kind === 'Signing' || row.step === 'Ký kết';
      const kind = row.recordType === 'Appendix' ? 'appendix' : row.recordType === 'TerminationDocument' ? 'exit' : 'contract';
      return {
        id: `wait:${row.recordType}:${row.code}:${row.kind}`, group: signing ? 'ky' : 'ho-so', view: 'theo-doi',
        signingDocument: signing ? `${kind}:${row.code}` : undefined,
        code: row.code, title: row.title, customer: row.subject || null,
        meta: row.unassigned ? 'Chưa phân công người duyệt' : [row.step, row.person].filter(Boolean).join(' · ') || null,
        reason: null, by: null, at: row.since, status: { label: row.statusLabel, tone: row.statusTone },
        to: recordPath({ recordType: row.recordType, code: row.code, ref: row.ref }),
      };
    });
    return [...cancels, ...tracking];
  } });
  return list;
}

export async function loadApprovalCenter(viewer: Viewer, signal: AbortSignal): Promise<CenterData> {
  const list = sources(viewer);
  const results = await Promise.allSettled(list.map((source) => source.load(signal)));
  const seen = new Set<string>();
  const rows: CenterRow[] = [];
  results.forEach((result) => {
    if (result.status === 'fulfilled') result.value.forEach((row) => {
      if (!seen.has(row.id)) { seen.add(row.id); rows.push(row); }
    });
  });
  const sessions = new Set(rows.filter(row => row.id.startsWith('sign:')).map(row => row.signingDocument));
  const failed = list.filter((_, index) => results[index].status === 'rejected');
  return {
    rows: rows.filter(row => !row.id.startsWith('wait:') || !row.signingDocument || !sessions.has(row.signingDocument)),
    failed: failed.map(source => source.name),
    failedGroups: [...new Set(failed.flatMap(source => source.groups))],
  };
}

/** Tổng tiền các bảng thanh toán đang chờ duyệt, mỗi bảng tính một lần. */
export function pendingPaymentTotal(rows: CenterRow[]) {
  const amounts = new Map<string, number>();
  rows.forEach((row) => { if (row.group === 'thanh-toan' && row.view === 'cho-xu-ly' && row.statementId) amounts.set(row.statementId, row.amount ?? 0); });
  return [...amounts.values()].reduce((sum, value) => sum + value, 0);
}
