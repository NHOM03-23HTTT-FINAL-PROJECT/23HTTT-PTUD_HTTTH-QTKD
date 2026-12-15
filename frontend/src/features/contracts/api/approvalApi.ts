import { apiRequest } from '@/lib/http/client';
import { notifyApprovalsChanged } from './approvalEvents';
import type { ApprovalDecision, ApprovalStepKey, ContractStatus } from '../types/contract';
import type { AdjustmentType, DocumentStatus } from '../types/appendix';

export type ReviewStep = {
  id: string; key: ApprovalStepKey; order: number; assigneeId: string | null; assigneeName: string | null;
  state: string; decision: ApprovalDecision | null; reviewedVersion: number | null;
  comment: string | null; decidedAt: string | null; assignedAt: string | null;
  requiresHandoff: boolean;
};
export type ReviewDocument = {
  code?: string;
  id: string; title: string; customerName: string; ownerName: string; department: string; value: number;
  status: ContractStatus; version: number; roundId: string; roundNo: number; submittedVersion: number;
  roundResult: string; submittedAt: string; submittedByName?: string | null; updatedAt?: string | null;
  steps: ReviewStep[]; content: string; paymentTerm: string;
  attachments: { id?: string | null; name: string; url: string }[]; pendingTask?: string | null;
  contractType: string; startDate: string | null; endDate: string | null;
  services: { name: string; area: string; unit: string }[] | null;
  documentType?: 'contract' | 'appendix' | 'exit' | 'price';
  appendix?: ReviewAppendix | null;
  priceLists?: ReviewPriceList[] | null;
};
export type ReviewPriceList = {
  code: string; version: number; effectiveFrom: string; effectiveTo: string;
  lines: { service: string; area: string | null; unit: string; unitPrice: number; taxRate: number }[];
};
export type ReviewRelatedAppendix = {
  code: string; title: string; status: DocumentStatus; adjustmentTypes: AdjustmentType[];
  effectiveFrom: string; appliesUntil: string | null; overlaps: boolean;
};
export type ReviewAppendix = {
  parent: { id: string; code: string; title: string; status: DocumentStatus; startDate: string; endDate: string; value: number;
    content: string; services: { name: string; area: string; unit: string }[] };
  adjustmentTypes: AdjustmentType[]; effectiveFrom: string; applicableUntil: string | null;
  originalEndDate: string | null; newContractEndDate: string | null;
  serviceChanges: { operation: 'add' | 'remove'; service: string; area: string | null }[];
  termsBefore: string | null; termsAfter: string | null; otherName: string | null; otherBefore: string | null; otherAfter: string | null;
  reason: string; related: ReviewRelatedAppendix[];
};
export type ReviewCoordination = { id: string; documentId: string; documentCode: string; roundId: string; department: string; content: string;
  isOutgoing?: boolean; canReply?: boolean; isClosed?: boolean;
  requestedBy: string; requestedAt: string; reply: string | null; repliedBy: string | null; repliedAt: string | null;
  responseDueDate?: string | null; relatedDocuments?: string[] | null };
export type CoordinationDraft = {
  department: string;
  responseDueDate: string;
  content: string;
  attachmentIds: string[];
  includeDocumentSection: boolean;
};
export type ReviewRequest = { roundId: string; stepId: string; viewedVersion: number; step: ApprovalStepKey };
export type ReviewOutcome = { document: ReviewDocument; pendingTask?: string | null };

/** SYS-CTR-10 · Hồ sơ trong tab phân công, kèm các bước người gọi (trưởng bộ phận) được phân công. */
export type AssignmentItem = { document: ReviewDocument; managedSteps: ApprovalStepKey[] };
export type AssignmentCandidate = { id: string; name: string; title: string; department: string };
export type AssignmentWorkload = { id: string; name: string; title: string; pendingAccept: number; reviewing: number };
export type AssignRequest = { roundId: string; stepId: string; viewedVersion: number; assigneeId: string };

const path = (id: string) => `/approvals/contracts/${encodeURIComponent(id)}`;
const changed = <T>(result: T): T => { notifyApprovalsChanged(); return result; };
const write = <T>(url: string, body: unknown, key: string) => apiRequest<T>(url, {
  method: 'POST', headers: { 'Idempotency-Key': key }, body: JSON.stringify(body),
}).then(changed);
// Actor identity is always supplied by the BE JWT/session, never by request JSON.
export const approvalApi = {
  inbox: (step: ApprovalStepKey, done = false, signal?: AbortSignal) => apiRequest<ReviewDocument[]>(`/approvals/inbox?step=${step}&done=${done}`, {
    signal: signal ? AbortSignal.any([signal, AbortSignal.timeout(10000)]) : undefined,
  }),
  read: (id: string, step: ApprovalStepKey, signal?: AbortSignal) => apiRequest<ReviewDocument>(`${path(id)}?step=${step}`, { signal: signal ? AbortSignal.any([signal, AbortSignal.timeout(10000)]) : undefined }),
  accept: (id: string, request: ReviewRequest, key: string) => write<ReviewOutcome>(`${path(id)}/accept`, request, key),
  handoff: (id: string, request: ReviewRequest, key: string) => write<ReviewOutcome>(`${path(id)}/handoff`, request, key),
  decide: (id: string, request: ReviewRequest & { decision: ApprovalDecision; comment: string }, key: string) =>
    write<ReviewOutcome>(`${path(id)}/decisions`, request, key),
  /** Opens the company signing page; the approval is recorded when the Board signs there. */
  signApproval: (id: string, request: ReviewRequest, key: string) => apiRequest<{ url: string }>(`${path(id)}/sign-approval`, {
    method: 'POST', headers: { 'Idempotency-Key': key }, body: JSON.stringify(request),
  }),
  retry: (id: string, step: ApprovalStepKey, key: string) => write<ReviewOutcome>(`${path(id)}/pending-task/retry?step=${step}`, {}, key),
  coordinations: (id: string, signal?: AbortSignal) => apiRequest<ReviewCoordination[]>(`${path(id)}/coordination`, { signal, cache: 'no-store' }),
  coordinationInbox: (signal?: AbortSignal) => apiRequest<ReviewCoordination[]>('/approvals/coordination-inbox', { signal, cache: 'no-store' }),
  coordinate: (id: string, expected: ReviewRequest, draft: CoordinationDraft, key: string) =>
    write<ReviewCoordination>(`${path(id)}/coordination`, { expected, ...draft }, key),
  reply: (id: string, coordination: string, reply: string, key: string) =>
    write<ReviewCoordination>(`${path(id)}/coordination/${encodeURIComponent(coordination)}/reply`, { reply }, key),
  // SYS-CTR-10 · Phân công người duyệt (quyền approvals.assign; BE kiểm tra trưởng bộ phận của bước).
  assignments: () => apiRequest<AssignmentItem[]>('/approvals/assignments'),
  assignmentWorkload: (step: ApprovalStepKey) => apiRequest<AssignmentWorkload[]>(`/approvals/assignments/workload?step=${step}`),
  candidates: (id: string, step: ApprovalStepKey) => apiRequest<AssignmentCandidate[]>(`${path(id)}/candidates?step=${step}`),
  assign: (id: string, request: AssignRequest) =>
    apiRequest<ReviewDocument>(`${path(id)}/assignment`, { method: 'POST', body: JSON.stringify(request) }).then(changed),
};
export const approvalReviewPath = (id: string, step: ApprovalStepKey) => `/phe-duyet/ho-so/${encodeURIComponent(id)}?step=${step}`;
