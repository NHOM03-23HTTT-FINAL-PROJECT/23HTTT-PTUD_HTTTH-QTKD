import { api, ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import type {
  PaymentApprovalInboxPage,
  PaymentCheckResult,
  PaymentContractOption,
  PaymentDecisionOutcome,
  PaymentDecisionPayload,
  PaymentDeliveryView,
  PaymentDetail,
  PaymentIssueOutcome,
  PaymentIssuePreview,
  PaymentPage,
  PaymentSubmitOutcome,
  PaymentSubmitPreview,
} from '../types/payment';

const base = '/payments';

export function newPaymentIdempotencyKey() {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

async function openPaymentSignedBlob(code: string, download: boolean, fileId?: string | null) {
  const token = await getContractAccessToken();
  const headers = new Headers();
  if (token) headers.set('Authorization', `Bearer ${token}`);
  const params = new URLSearchParams({ download: download ? 'true' : 'false' });
  if (fileId) params.set('fileId', fileId);
  let response: Response;
  try {
    response = await fetch(`/api/v1${base}/${encodeURIComponent(code)}/signed-file?${params}`, { headers });
  } catch {
    throw new ApiError('NETWORK', 0);
  }
  if (!response.ok) {
    const body = (await response.json().catch(() => ({}))) as Record<string, unknown>;
    throw new ApiError(String(body.code ?? 'SIGNED_FILE_UNAVAILABLE'), response.status, body);
  }
  return await response.blob();
}

export const paymentsApi = {
  list: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentPage>(`${base}?${query}`, { signal }),
  options: () => api<{ contracts: PaymentContractOption[] }>(`${base}/options`),
  check: (contractId: string, billingPeriod: string) =>
    api<PaymentCheckResult>(`${base}/check`, { method: 'POST', body: json({ contractId, billingPeriod }) }),
  create: (contractId: string, billingPeriod: string, sourceToken: string) =>
    api<PaymentDetail>(base, { method: 'POST', body: json({ contractId, billingPeriod, sourceToken }) }),
  get: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}`),
  confirm: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/calculate`, { method: 'POST' }),

  submitPreview: (code: string) =>
    api<PaymentSubmitPreview>(`${base}/${encodeURIComponent(code)}/submit-preview`),
  submit: (code: string, baseVersion: number, note: string | null, idempotencyKey: string) =>
    api<PaymentSubmitOutcome>(`${base}/${encodeURIComponent(code)}/submit`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: json({ baseVersion, note }),
    }),

  approvalInbox: (done = false, signal?: AbortSignal) =>
    api<PaymentApprovalInboxPage>(`${base}/approvals/inbox?done=${done ? 'true' : 'false'}`, { signal }),
  decide: (code: string, payload: PaymentDecisionPayload, idempotencyKey: string) =>
    api<PaymentDecisionOutcome>(`${base}/${encodeURIComponent(code)}/decisions`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: json(payload),
    }),

  issuePreview: (code: string) =>
    api<PaymentIssuePreview>(`${base}/${encodeURIComponent(code)}/issue-preview`),
  issue: (
    code: string,
    baseVersion: number,
    sessionId: string,
    signedFileId: string,
    signedFileSha256: string,
    idempotencyKey: string,
  ) =>
    api<PaymentIssueOutcome>(`${base}/${encodeURIComponent(code)}/issue`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: json({ baseVersion, sessionId, signedFileId, signedFileSha256 }),
    }),
  retryIssueDelivery: (code: string, idempotencyKey: string) =>
    api<PaymentDeliveryView>(`${base}/${encodeURIComponent(code)}/issue-delivery/retry`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
    }),
  openSignedFile: openPaymentSignedBlob,
};
