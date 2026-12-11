import { api, json } from './contractHttp';
import { downloadFile } from './documentApi';

export type ProposalStatus = 'Draft' | 'PendingDecision' | 'AwaitingPayment' | 'Approved' | 'Rejected' | 'Cancelled' | 'Closed' | 'Renewed';
export type RenewalDecision = 'approve' | 'require-payment' | 'return' | 'reject';
export type NonRenewalReason = 'CustomerDeclined' | 'Other' | 'ManagerRejected';

export type EndNotice = { sentAt: string; delivered: boolean; sentBy: string | null; recipients: string[] };
export type RenewalAppendix = { id: string; code: string; status: string; extension: boolean; newEnd: string | null };
export type ContractRenewal = {
  contractCode: string; contractStatus: string; renewalStatus: import('../types/contract').RenewalStatus | null;
  currentEnd: string; daysLeft: number | null;
  openProposal: { code: string; status: ProposalStatus } | null;
  nonRenewal: { reason: NonRenewalReason; noticeDate: string | null; note: string | null; recordedBy: string | null; recordedAt: string } | null;
  notices: EndNotice[]; noticeGroups: string[]; appendix: RenewalAppendix | null;
  canPropose: boolean; canRecordNonRenewal: boolean; canResendNotice: boolean;
};
export type RenewalHistory = { action: string; actorName: string | null; at: string; note: string | null };
export type RenewalProposal = {
  code: string; status: ProposalStatus; version: number;
  contractCode: string; contractTitle: string; customerName: string; ownerName: string; contractStatus: string;
  startDate: string; currentEnd: string; daysLeft: number;
  newEndDate: string; adjustPrice: boolean; adjustTerms: boolean; adjustmentNote: string | null;
  discussedOn: string; contactName: string; discussionNote: string; overdueDebt: boolean; debtNote: string | null;
  paymentDueDate: string | null; decidedBy: string | null; decidedAt: string | null; decisionComment: string | null; closeReason: string | null;
  appendixCode: string | null; submittedAt: string | null;
  files: { id: string; name: string; size: number }[];
  history: RenewalHistory[];
  actions: { edit: boolean; submit: boolean; cancel: boolean; decide: boolean; createAppendix: boolean };
};
export type PendingRenewal = {
  code: string; contractCode: string; customerName: string; ownerName: string; status: ProposalStatus;
  newEndDate: string; overdueDebt: boolean; submittedAt: string | null;
};
export type ProposalInput = {
  newEndDate: string; adjustPrice: boolean; adjustTerms: boolean; adjustmentNote: string; discussedOn: string;
  contactName: string; discussionNote: string; overdueDebt: boolean | null; debtNote: string;
};

const contract = (code: string) => `/contracts/${encodeURIComponent(code)}`;
const proposal = (code: string) => `/renewal-proposals/${encodeURIComponent(code)}`;

function form(input: ProposalInput, submit: boolean, files: File[], version?: number, removeFiles: string[] = []) {
  const data = new FormData();
  data.set('payload', json({
    ...input, newEndDate: input.newEndDate || null, discussedOn: input.discussedOn || null, submit, version: version ?? null, removeFiles,
  }));
  files.forEach((file) => data.append('files', file));
  return data;
}

export const renewalsApi = {
  view: (code: string) => api<ContractRenewal>(`${contract(code)}/renewal`),
  get: (code: string) => api<RenewalProposal>(proposal(code)),
  pending: () => api<PendingRenewal[]>('/renewal-proposals/pending'),
  create: (contractCode: string, input: ProposalInput, submit: boolean, files: File[]) =>
    api<RenewalProposal>(`${contract(contractCode)}/renewal-proposals`, { method: 'POST', body: form(input, submit, files) }),
  update: (code: string, version: number, input: ProposalInput, submit: boolean, files: File[], removeFiles: string[]) =>
    api<RenewalProposal>(proposal(code), { method: 'PUT', body: form(input, submit, files, version, removeFiles) }),
  cancel: (code: string, version: number, reason: string) =>
    api<RenewalProposal>(`${proposal(code)}/cancel`, { method: 'POST', body: json({ version, reason }) }),
  decide: (code: string, version: number, decision: RenewalDecision, comment: string, paymentDueDate: string | null) =>
    api<RenewalProposal>(`${proposal(code)}/decide`, { method: 'POST', body: json({ version, decision, comment, paymentDueDate }) }),
  linkAppendix: (code: string, version: number, appendixCode: string) =>
    api<RenewalProposal>(`${proposal(code)}/appendix`, { method: 'POST', body: json({ version, appendixCode }) }),
  recordNonRenewal: (contractCode: string, reason: NonRenewalReason, noticeDate: string, note: string) =>
    api<ContractRenewal>(`${contract(contractCode)}/non-renewal`, { method: 'POST', body: json({ reason, noticeDate: noticeDate || null, note }) }),
  resendNotice: (contractCode: string) => api<ContractRenewal>(`${contract(contractCode)}/end-notices`, { method: 'POST' }),
  download: (code: string, fileId: string, name: string) => downloadFile(`${proposal(code)}/files/${encodeURIComponent(fileId)}`, name),
};
