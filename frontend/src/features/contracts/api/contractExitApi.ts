import type { ApprovalRound, ContractStatus } from '../types/contract';
import { json } from './contractHttp';
import { documentRequest, downloadFile } from './documentApi';

export type ExitKind = 'cancellation' | 'termination';
export type ExitStage = 'legal' | 'operations' | 'accounting';
export type ExitAction = 'assign' | 'save' | 'supplement' | 'negotiate' | 'confirm' | 'reopen';
export type ExitNegotiation = {
  id: string; type?: 'supplement' | 'negotiation'; stage: ExitStage; status: 'open' | 'closed'; topic?: string | null; items?: string[]; requestedAt: string;
  outcome?: 'agreed' | 'not-agreed' | 'supplemented'; agreement?: string; customerPosition?: string | null; attachmentIds?: string[]; recordedAt?: string;
};
export type ExitNegotiationInput = { version: number; outcome: string; agreement: string; customerPosition?: string; attachmentIds: string[] };
export type ExitDraft = {
  contractCode: string; version: number; kind: ExitKind; title: string;
  requestingParty: 'company' | 'customer' | 'both'; requestedOn: string; effectiveOn: string; reason: string;
};
export type ExitTask = {
  stage: ExitStage; status: string; assigneeId: string | null; result: Record<string, unknown> | null;
  note: string | null; confirmedAt: string | null;
};
export type ExitAttachment = { id: string; name: string };
export type ExitCase = ExitDraft & {
  code: string; contractTitle: string; customerName: string; status: string; ownerId: string;
  signedOn?: string | null; startDate: string; endDate: string; noticeDays?: number | null;
  noticeRequiredDays?: number | null; parentStatus?: string;
  document?: { id: string; code: string; status: ContractStatus; version: number; rounds: ApprovalRound[] } | null;
  tasks: ExitTask[]; negotiations?: ExitNegotiation[]; attachments?: ExitAttachment[]; mayAssignStage?: ExitStage | null;
};
export type ExitContext = {
  contract: { code: string; title: string; status: string; startDate: string; endDate: string; contractValue?: number | null; paymentTerms?: string | null };
  appendices: { code: string; title: string; status: string; effectiveFrom?: string | null; applicableUntil?: string | null; adjustmentTypes?: string | null; newContractEndDate?: string | null; reason?: string | null }[];
  attachments: { id: string; name: string; size: number; uploadedAt: string; source: string }[];
  priceLists?: { code: string; versionNo: number; status: string; effectiveFrom: string; effectiveTo: string; lines?: { service: string; area?: string | null; unit: string; unitPrice: number; taxRate: number }[] }[] | null;
  volumePeriods?: { billingPeriod: string; status: string; lineCount: number; lines?: { service: string; area?: string | null; unit?: string | null; quantity: number }[] }[] | null;
  statements?: { billingPeriod: string; status: string; subtotal?: number; taxAmount?: number; totalAmount: number; revision: boolean; lines?: { service: string; quantity: number; unitPrice: number; amount: number }[] }[] | null;
};
export type ExitBasis = { version: string; canConfirm: boolean; issues: string[]; data: unknown };
export type ExitOptions = Pick<ExitCase, 'code' | 'title' | 'customerName' | 'signedOn' | 'startDate' | 'endDate' | 'version' | 'noticeRequiredDays'> & {
  status: string; existing?: Pick<ExitCase, 'code' | 'kind' | 'status'> | null;
};
export type ExitTaskAction = {
  version: number; action: ExitAction; assigneeId?: string; note?: string;
  result?: Record<string, unknown>; sourceVersion?: string; targetStage?: ExitStage; items?: string[];
};

const root = '/contract-exits';
const record = (code: string) => `${root}/${encodeURIComponent(code)}`;
export const contractExitApi = {
  list: (signal?: AbortSignal) => documentRequest<ExitCase[]>(root, { signal }),
  options: (code: string, signal?: AbortSignal) => documentRequest<ExitOptions>(`${root}/options/${encodeURIComponent(code)}`, { signal }),
  get: (code: string, signal?: AbortSignal) => documentRequest<ExitCase>(record(code), { signal }),
  save: (draft: ExitDraft, code?: string) => documentRequest<ExitCase>(code ? record(code) : root, {
    method: code ? 'PUT' : 'POST', body: json(draft),
  }),
  submit: (code: string, version: number) =>
    documentRequest<ExitCase>(`${record(code)}/submit`, { method: 'POST', body: json({ version }) }),
  submitApproval: (code: string, version: number) =>
    documentRequest<ExitCase>(`${record(code)}/approval`, { method: 'POST', body: json({ version }) }),
  action: (code: string, stage: ExitStage, request: ExitTaskAction) =>
    documentRequest<ExitCase>(`${record(code)}/tasks/${stage}/actions`, { method: 'POST', body: json(request) }),
  recordNegotiation: (code: string, id: string, input: ExitNegotiationInput) =>
    documentRequest<ExitCase>(`${record(code)}/negotiations/${encodeURIComponent(id)}`, { method: 'POST', body: json(input) }),
  basis: (code: string, stage: ExitStage, signal?: AbortSignal) =>
    documentRequest<ExitBasis>(`${record(code)}/basis/${stage}`, { signal }),
  candidates: (code: string, stage: ExitStage, signal?: AbortSignal) =>
    documentRequest<{ id: string; name: string }[]>(`${record(code)}/candidates/${stage}`, { signal }),
  upload: (code: string, version: number, file: File) => {
    const body = new FormData();
    body.set('file', file);
    body.set('version', String(version));
    return documentRequest<ExitCase>(`${record(code)}/attachments`, { method: 'POST', body });
  },
  context: (code: string, signal?: AbortSignal) => documentRequest<ExitContext>(`${record(code)}/context`, { signal }),
  contractFile: (code: string, file: { id: string; name: string }) =>
    downloadFile(`${record(code)}/contract-files/${encodeURIComponent(file.id)}`, file.name),
  download: (code: string, file: ExitAttachment) => downloadFile(`${record(code)}/attachments/${encodeURIComponent(file.id)}`, file.name),
};
