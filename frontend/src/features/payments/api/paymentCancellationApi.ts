import { apiRequest } from '@/lib/http/client';

export type PaymentStatementItem = {
  id: string; code: string; contractCode: string; customerName: string; billingPeriod: string; totalAmount: number;
  status: string; createdAt: string; issuedAt: string | null; pendingCancellation: boolean;
};
export type PaymentStatementPage = { items: PaymentStatementItem[]; total: number; page: number; size: number };
export type PaymentStatementQuery = { q: string; status: string; period: string; page: number; size: number; statuses?: string[]; sort?: string; descending?: boolean };
export type CancellationRequestItem = {
  id: string; reason: string; status: 'Pending' | 'Approved' | 'Rejected'; requestedBy: string; requestedAt: string;
  decidedBy: string | null; comment: string | null; decidedAt: string | null;
};
export type RunningStep = { stepName: string; assignee: string | null; status: 'Pending' | 'Reviewing' };
export type RunningSigning = { status: 'Signing' | 'PendingSend'; sentAt: string; customerSignerName: string; companySignedAt: string | null };
export type PaymentStatementDetail = {
  statement: PaymentStatementItem; requests: CancellationRequestItem[]; runningStep: RunningStep | null; runningSigning: RunningSigning | null;
  sentToCustomerAt: string | null; canRequestCancellation: boolean; canDecide: boolean;
};
export type PendingCancellation = { requestId: string; statement: PaymentStatementItem; reason: string; requestedBy: string; requestedAt: string };

const base = '/payment-statements';
const post = <T>(path: string, body: unknown) => apiRequest<T>(path, { method: 'POST', body: JSON.stringify(body) });

export const paymentCancellationApi = {
  search: (query: PaymentStatementQuery, signal?: AbortSignal) => {
    const params = new URLSearchParams({ page: String(query.page), size: String(query.size) });
    if (query.q) params.set('q', query.q);
    if (query.status) params.set('status', query.status);
    query.statuses?.forEach(status => params.append("statuses", status));
    if (query.sort) { params.set("sort", query.sort); params.set("descending", String(query.descending ?? false)); }
    if (query.period) params.set('period', query.period);
    return apiRequest<PaymentStatementPage>(`${base}?${params}`, { signal });
  },
  pending: (signal?: AbortSignal) => apiRequest<PendingCancellation[]>(`${base}/cancellation-requests?status=Pending`, { signal }),
  get: (id: string, signal?: AbortSignal) => apiRequest<PaymentStatementDetail>(`${base}/${encodeURIComponent(id)}`, { signal }),
  requestCancellation: (id: string, reason: string) =>
    post<{ requestId: string }>(`${base}/${encodeURIComponent(id)}/cancellation-requests`, { reason }),
  decide: (id: string, requestId: string, approve: boolean, comment: string) =>
    post<void>(`${base}/${encodeURIComponent(id)}/cancellation-requests/${encodeURIComponent(requestId)}/decision`, { approve, comment }),
};

export const PAYMENT_STATUS_LABEL: Record<string, string> = {
  Draft: 'Nháp', Calculated: 'Đã tính tiền', Reconciled: 'Đã đối soát', Submitted: 'Trình duyệt', Approved: 'Đã duyệt', Signing: 'Đang ký',
  Signed: 'Ký hoàn tất', Issued: 'Phát hành', Rejected: 'Bị từ chối', Revision: 'Yêu cầu sửa', Cancelled: 'Đã hủy',
};

export const PAYMENT_STATUS_TONE: Record<string, 'neutral' | 'info' | 'success' | 'warning' | 'danger'> = {
  Draft: 'neutral', Calculated: 'neutral', Reconciled: 'info', Submitted: 'info', Approved: 'success', Signing: 'warning',
  Signed: 'success', Issued: 'success', Rejected: 'danger', Revision: 'warning', Cancelled: 'danger',
};
