import { api, json } from '@/features/contracts/api/contractHttp';
import { downloadFile } from '@/features/contracts/api/documentApi';
import type { PaymentStatus } from '../types/payment';

export type PaymentProgress = {
  roundId: string; stepId: string; step: string; assigneeId?: string | null;
  assignee?: string | null; assigningDepartment?: string | null; waitingSince: string;
};

export type PaymentRow = {
  id: string; code: string; customerCode: string; customerName: string; contractCode: string;
  billingPeriod: string; total: number; status: PaymentStatus; hasPendingRequest: boolean;
  updatedAt: string; progress: PaymentProgress | null; createdById?: string | null;
};

export type PaymentStep = {
  id: string; name: string; order: number; status: string; assignee?: string | null;
  assignedBy?: string | null; assignedAt?: string | null; acceptedAt?: string | null;
  decision?: string | null; decidedBy?: string | null; decidedAt?: string | null; comment?: string | null;
};

export type PaymentRound = {
  id: string; number: number; documentVersion: number; result: string; submittedBy: string;
  submittedAt: string; endedAt: string | null; endReason: string | null; steps: PaymentStep[];
};

export type PaymentSession = {
  id: string; status: string; companySigner: string; companySignerId: string; sentAt: string;
  companySignedAt: string | null; customerSignedAt: string | null; resultAt: string | null;
  reason: string | null; signedFileId: string | null; expiresAt: string | null; invitationStatus: string | null;
};

export type PaymentFile = { id: string; name: string };
export type WorkflowPayment = {
  header: PaymentRow; taxCode: string | null; address: string | null; representative: string | null;
  subtotal: number; taxAmount: number; priceList: string; priceVersion: number; volumeRevision: number;
  volumePeriodId: string; lines: {
    id: string; service: string; area: string | null; unit: string; quantity: number;
    unitPrice: number | null; amount: number; taxRate: number | null;
  }[];
  reconciliation: {
    volumeConfirmedAt: string | null; priceConfirmedAt: string | null; sentToCustomerAt: string | null;
    customerResult: string | null; completedAt: string | null; discrepancyNote: string | null;
    priceMismatchNote: string | null; customerFeedback: string | null;
  }[];
  rounds: PaymentRound[];
  signing: PaymentSession[];
  requests: {
    id: string; type: string; status: string; reason: string | null; requestedBy: string;
    requestedAt: string; decidedBy: string | null; decidedAt: string | null; approverComment: string | null;
  }[];
  history: { at: string; action: string; actor: string | null; before: string | null; after: string | null; note: string | null }[];
  related: { id: string; code: string; status: PaymentStatus }[];
  files: PaymentFile[]; canAssign: boolean;
};

export type PaymentPage = { items: PaymentRow[]; page: number; pageSize: number; total: number };
export type AssignmentOptions = {
  payment: PaymentRow; previousSteps: PaymentStep[]; candidates: { id: string; name: string; role: string }[];
};
export type SigningOptions = {
  companySignerId: string; companySigner: string; customerName: string | null; customerEmail: string | null;
  companySignedAt?: string | null;
};

const base = '/payments';
const statement = (id: string) => `${base}/${encodeURIComponent(id)}`;

export const paymentWorkflowApi = {
  list: (query: string, signal?: AbortSignal) => api<PaymentPage>(`${base}/lookup?${query}`, { signal }),
  detail: (id: string, signal?: AbortSignal) => api<WorkflowPayment>(`${base}/lookup/${encodeURIComponent(id)}`, { signal }),
  round: (id: string, round: string, signal?: AbortSignal) =>
    api<{ round: PaymentRound; submittedSnapshot: string | null }>(`${statement(id)}/approval-rounds/${encodeURIComponent(round)}`, { signal }),
  assignments: (signal?: AbortSignal) => api<PaymentRow[]>(`${base}/assignments`, { signal }),
  assignment: (id: string, signal?: AbortSignal) => api<AssignmentOptions>(`${statement(id)}/assignments`, { signal }),
  assign: (id: string, progress: PaymentProgress, assigneeId: string | null, takeOwnership: boolean) =>
    api(`${statement(id)}/assignments`, { method: 'POST', body: json({ roundId: progress.roundId, stepId: progress.stepId, assigneeId, takeOwnership }) }),
  signingOptions: (id: string, signal?: AbortSignal) => api<SigningOptions>(`${statement(id)}/signing/options`, { signal }),
  startSigning: (id: string, key: string, customerName: string, customerEmail: string, customerTitle?: string | null) =>
    api(`${statement(id)}/signing`, { method: 'POST', headers: { 'Idempotency-Key': key }, body: json({ customerName, customerEmail, customerTitle }) }),
  companyLink: (id: string, session: string) =>
    api<{ url: string }>(`${statement(id)}/signing/${encodeURIComponent(session)}/company-link`, { method: 'POST' }),
  retryInvitation: (id: string, session: string) =>
    api(`${statement(id)}/signing/${encodeURIComponent(session)}/retry-invitation`, { method: 'POST' }),
  download: (id: string, file: PaymentFile) => downloadFile(`${statement(id)}/files/${encodeURIComponent(file.id)}`, file.name),
};
