import { apiRequest } from '@/lib/http/client';

/** Việc cần làm về bảng giá của chính người đăng nhập (backend suy ra theo vai trò và người được giao). */
export type PriceTaskKind = 'ReadyToSubmit' | 'NeedsRevision' | 'Rejected' | 'SendOfficial' | 'ReviewStep' | 'Approve' | 'Assign' | 'AccountingNotice';
export type PriceTask = {
  code: string; customer: string; kind: PriceTaskKind; status: string; since: string;
  effectiveFrom: string; effectiveTo: string; detail: string | null;
};

export const priceTasksApi = { list: (signal?: AbortSignal) => apiRequest<PriceTask[]>('/price-lists/tasks', { signal }) };
