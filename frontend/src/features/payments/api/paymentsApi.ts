import { api, ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import { downloadFile } from '@/features/contracts/api/documentApi';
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
  PaymentEditView,
  PaymentReconcileView,
  PaymentResponseInput,
  PaymentSendInput,
  PaymentRevisionForm,
  PaymentRevisionView,
  PaymentVolumePage,
  PaymentVolumeReview,
  PendingPaymentRevision,
} from '../types/payment';

const base = '/payments';
const volume = `${base}/volume-reconciliations`;
const reconcile = (code: string) => `${base}/${encodeURIComponent(code)}/reconciliation`;
const revisions = (code: string) => `${base}/${encodeURIComponent(code)}/revision-requests`;
const decisions = '/payment-revision-requests';

async function downloadWithResponse(path: string, name: string): Promise<Response> {
  const response = await fetch(`/api/v1${path}`, { headers: { Authorization: `Bearer ${(await getContractAccessToken()) ?? ''}` } });
  if (!response.ok) {
    const body = (await response.json().catch(() => ({}))) as Record<string, unknown>;
    throw new ApiError(String(body.code ?? 'FILE_UNAVAILABLE'), response.status, body);
  }
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  return response;
}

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
  const blob = await response.blob();
  const disposition = response.headers.get('Content-Disposition') ?? '';
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(disposition)?.[1];
  const plain = /filename="([^"]+)"|filename=([^;]+)/i.exec(disposition);
  let name = plain?.[1] ?? plain?.[2]?.trim() ?? '';
  if (encoded) {
    try { name = decodeURIComponent(encoded); } catch { /* Use the ordinary filename. */ }
  }
  name = name.split(/[\\/]/).pop() || `${code}-da-ky`;
  const type = blob.type.split(';')[0].toLowerCase();
  const extension = type === 'text/html' ? '.html' : type === 'application/pdf' ? '.pdf' : '';
  if (extension && !name.toLowerCase().endsWith(extension)) name = name.replace(/\.[^.]+$/, '') + extension;
  return { blob, name };
}

export const paymentsApi = {
  list: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentPage>(`${base}?${query}`, { signal }),
  options: (signal?: AbortSignal) => api<{ contracts: PaymentContractOption[] }>(`${base}/options`, { signal }),
  check: (contractId: string, billingPeriod: string, signal?: AbortSignal) =>
    api<PaymentCheckResult>(`${base}/check`, { method: 'POST', body: json({ contractId, billingPeriod }), signal }),
  create: (contractId: string, billingPeriod: string, sourceToken: string) =>
    api<PaymentDetail>(base, { method: 'POST', body: json({ contractId, billingPeriod, sourceToken }) }),
  get: (code: string, signal?: AbortSignal) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}`, { signal }),
  confirm: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/calculate`, { method: 'POST' }),

  submitPreview: (code: string) =>
    api<PaymentSubmitPreview>(`${base}/${encodeURIComponent(code)}/submit-preview`),
  submit: (
    code: string,
    baseVersion: number,
    note: string | null,
    idempotencyKey: string,
    options?: { expectedRouteKey?: string | null; expectedTargetBoardRole?: string | null },
  ) =>
    api<PaymentSubmitOutcome>(`${base}/${encodeURIComponent(code)}/submit`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: json({
        baseVersion,
        note,
        ...(options?.expectedRouteKey ? { expectedRouteKey: options.expectedRouteKey } : {}),
        ...(options?.expectedTargetBoardRole ? { expectedTargetBoardRole: options.expectedTargetBoardRole } : {}),
      }),
    }),

  approvalInbox: (done = false, signal?: AbortSignal) =>
    api<PaymentApprovalInboxPage>(`${base}/approvals/inbox?done=${done ? 'true' : 'false'}`, { signal }),
  signApproval: (code: string, payload: Pick<PaymentDecisionPayload, 'roundId' | 'stepId' | 'baseVersion' | 'comment'>, idempotencyKey: string) =>
    api<{ url: string }>(`${base}/${encodeURIComponent(code)}/sign-approval`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: json(payload),
    }),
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
  editView: (code: string) => api<PaymentEditView>(`${base}/${encodeURIComponent(code)}/edit`),
  saveEdit: (code: string, token: string) =>
    api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/edit`, { method: 'POST', body: json({ token }) }),
  keepSource: (code: string, token: string, basis: string) =>
    api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/source-review`, { method: 'POST', body: json({ token, basis }) }),
  sendVolume: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/volume-reconciliation`, { method: 'POST' }),
  volumeQueue: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentVolumePage>(`${volume}?${query}`, { signal }),
  volumeReview: (code: string, signal?: AbortSignal) => api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}`, { signal }),
  confirmVolume: (code: string, revision: number) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/confirm`, { method: 'POST', body: json({ revision }) }),
  reportVolume: (code: string, revision: number, note: string, lineIds: string[]) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/discrepancy`, { method: 'POST', body: json({ revision, note, lineIds }) }),
  reconciliation: (code: string) => api<PaymentReconcileView>(reconcile(code)),
  confirmPrices: (code: string) => api<PaymentReconcileView>(`${reconcile(code)}/price-confirm`, { method: 'POST' }),
  priceMismatch: (code: string, note: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/price-mismatch`, { method: 'POST', body: json({ note }) }),
  sendToCustomer: (code: string, input: PaymentSendInput) =>
    api<PaymentReconcileView>(`${reconcile(code)}/send`, {
      method: 'POST',
      body: json(input.channel === 'Email' ? input : { ...input, format: 'docx' }),
    }),
  /** Downloads the figures file to hand over and returns the token and stamp that the handover record must carry. */
  async exportFigures(code: string) {
    const response = await downloadWithResponse(`${reconcile(code)}/export?handover=true`, `${code}.docx`);
    const token = response.headers.get('X-QTKD-Handover');
    const stamp = Number(response.headers.get('X-QTKD-Content-Stamp'));
    if (!token || !stamp) throw new ApiError('HANDOVER_DOWNLOAD_REQUIRED', 409);
    return { token, stamp };
  },
  customerResponse(code: string, input: PaymentResponseInput) {
    const form = new FormData();
    form.set('result', input.result);
    form.set('responseDate', input.responseDate);
    form.set('feedback', input.feedback);
    if (input.file) form.set('file', input.file);
    return api<PaymentReconcileView>(`${reconcile(code)}/customer-response`, { method: 'POST', body: form });
  },
  downloadCustomerDocument: (code: string, responseId: string, name: string) =>
    downloadWithResponse(`${reconcile(code)}/customer-response/${encodeURIComponent(responseId)}/document`, name),
  completeReconciliation: (code: string, note: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/complete`, { method: 'POST', body: json({ note }) }),
  revision: (code: string, signal?: AbortSignal) => api<PaymentRevisionView>(revisions(code), { signal }),
  requestRevision: (code: string, form: PaymentRevisionForm) => {
    const body = new FormData();
    body.set('source', form.source);
    body.set('description', form.description);
    body.set('reason', form.reason);
    form.lineIds.forEach((id) => body.append('lineIds', id));
    if (form.file) body.set('file', form.file);
    return api<PaymentRevisionView>(revisions(code), { method: 'POST', body });
  },
  withdrawRevision: (code: string, id: string, reason: string) =>
    api<PaymentRevisionView>(`${revisions(code)}/${encodeURIComponent(id)}/withdraw`, { method: 'POST', body: json({ reason }) }),
  adjust: (code: string) => api<PaymentRevisionView>(`${revisions(code)}/adjustment`, { method: 'POST' }),
  revisionFile: (code: string, id: string, name: string) => downloadFile(`${revisions(code)}/${encodeURIComponent(id)}/file`, name),
  pendingRevisions: (signal?: AbortSignal) => api<PendingPaymentRevision[]>(decisions, { signal }),
  revisionReview: (code: string) => api<PaymentRevisionView>(`${decisions}/${encodeURIComponent(code)}`),
  decideRevision: (code: string, id: string, approve: boolean, comment: string, confirmSigned: boolean) =>
    api<PaymentRevisionView>(`${decisions}/${encodeURIComponent(code)}/${encodeURIComponent(id)}/decision`, { method: 'POST', body: json({ approve, comment, confirmSigned }) }),
  reviewFile: (code: string, id: string, name: string) => downloadFile(`${decisions}/${encodeURIComponent(code)}/${encodeURIComponent(id)}/file`, name),
};
