import { api, json } from '@/features/contracts/api/contractHttp';
import type {
  PaymentCheckResult, PaymentContractOption, PaymentDetail, PaymentPage, PaymentVolumePage, PaymentVolumeReview,
} from '../types/payment';

const base = '/payments';
const volume = `${base}/volume-reconciliations`;

export const paymentsApi = {
  list: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentPage>(`${base}?${query}`, { signal }),
  options: () => api<{ contracts: PaymentContractOption[] }>(`${base}/options`),
  check: (contractId: string, billingPeriod: string) =>
    api<PaymentCheckResult>(`${base}/check`, { method: 'POST', body: json({ contractId, billingPeriod }) }),
  create: (contractId: string, billingPeriod: string, sourceToken: string) =>
    api<PaymentDetail>(base, { method: 'POST', body: json({ contractId, billingPeriod, sourceToken }) }),
  get: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}`),
  confirm: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/calculate`, { method: 'POST' }),
  sendVolume: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/volume-reconciliation`, { method: 'POST' }),
  volumeQueue: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentVolumePage>(`${volume}?${query}`, { signal }),
  volumeReview: (code: string) => api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}`),
  confirmVolume: (code: string, revision: number) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/confirm`, { method: 'POST', body: json({ revision }) }),
  reportVolume: (code: string, revision: number, note: string, lineIds: string[]) =>
    api<PaymentVolumeReview>(`${volume}/${encodeURIComponent(code)}/discrepancy`, { method: 'POST', body: json({ revision, note, lineIds }) }),
};
