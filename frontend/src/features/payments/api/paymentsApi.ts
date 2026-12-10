import { api, json } from '@/features/contracts/api/contractHttp';
import type {
  PaymentCheckResult, PaymentContractOption, PaymentCustomerResult, PaymentDetail, PaymentEditView, PaymentPage, PaymentReconcileView, PaymentVolumePage,
  PaymentVolumeReview,
} from '../types/payment';

const base = '/payments';
const volume = `${base}/volume-reconciliations`;
const reconcile = (code: string) => `${base}/${encodeURIComponent(code)}/reconciliation`;

export const paymentsApi = {
  list: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentPage>(`${base}?${query}`, { signal }),
  options: () => api<{ contracts: PaymentContractOption[] }>(`${base}/options`),
  check: (contractId: string, billingPeriod: string) =>
    api<PaymentCheckResult>(`${base}/check`, { method: 'POST', body: json({ contractId, billingPeriod }) }),
  create: (contractId: string, billingPeriod: string, sourceToken: string) =>
    api<PaymentDetail>(base, { method: 'POST', body: json({ contractId, billingPeriod, sourceToken }) }),
  get: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}`),
  confirm: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/calculate`, { method: 'POST' }),
  editView: (code: string) => api<PaymentEditView>(`${base}/${encodeURIComponent(code)}/edit`),
  saveEdit: (code: string, token: string) =>
    api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/edit`, { method: 'POST', body: json({ token }) }),
  keepSource: (code: string, token: string, basis: string) =>
    api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/source-review`, { method: 'POST', body: json({ token, basis }) }),
  sendVolume: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/volume-reconciliation`, { method: 'POST' }),
  volumeQueue: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentVolumePage>(`${volume}?${query}`, { signal }),
  volumeReview: (code: string) => api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}`),
  confirmVolume: (code: string, revision: number) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/confirm`, { method: 'POST', body: json({ revision }) }),
  reportVolume: (code: string, revision: number, note: string, lineIds: string[]) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/discrepancy`, { method: 'POST', body: json({ revision, note, lineIds }) }),
  reconciliation: (code: string) => api<PaymentReconcileView>(reconcile(code)),
  confirmPrices: (code: string) => api<PaymentReconcileView>(`${reconcile(code)}/price-confirm`, { method: 'POST' }),
  priceMismatch: (code: string, note: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/price-mismatch`, { method: 'POST', body: json({ note }) }),
  sendToCustomer: (code: string, name: string, email: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/send`, { method: 'POST', body: json({ name, email }) }),
  customerResponse: (code: string, result: PaymentCustomerResult, feedback: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/customer-response`, { method: 'POST', body: json({ result, feedback }) }),
  completeReconciliation: (code: string, note: string) =>
    api<PaymentReconcileView>(`${reconcile(code)}/complete`, { method: 'POST', body: json({ note }) }),
};
