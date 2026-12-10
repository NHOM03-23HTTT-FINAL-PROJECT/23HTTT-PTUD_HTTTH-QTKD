import { api, json } from '@/features/contracts/api/contractHttp';
import type { PaymentCheckResult, PaymentContractOption, PaymentDetail, PaymentPage } from '../types/payment';

const base = '/payments';

export const paymentsApi = {
  list: (query: URLSearchParams, signal?: AbortSignal) => api<PaymentPage>(`${base}?${query}`, { signal }),
  options: () => api<{ contracts: PaymentContractOption[] }>(`${base}/options`),
  check: (contractId: string, billingPeriod: string) =>
    api<PaymentCheckResult>(`${base}/check`, { method: 'POST', body: json({ contractId, billingPeriod }) }),
  create: (contractId: string, billingPeriod: string, sourceToken: string) =>
    api<PaymentDetail>(base, { method: 'POST', body: json({ contractId, billingPeriod, sourceToken }) }),
  get: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}`),
  confirm: (code: string) => api<PaymentDetail>(`${base}/${encodeURIComponent(code)}/calculate`, { method: 'POST' }),
};
