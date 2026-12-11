import { apiRequest } from '@/lib/http/client';
import type { CustomerChange, CustomerHistoryField } from '../types/customer';

export type CustomerHistoryAction = 'created' | 'updated' | 'tax-code' | 'suspended' | 'reactivated' | 'contacts';

export type CustomerHistoryItem = {
  id: string;
  action: string;
  label: string;
  actorId: string | null;
  by: string;
  at: string;
  statusBefore: string | null;
  statusAfter: string | null;
  reason: string | null;
  changes: CustomerChange<CustomerHistoryField>[] | null;
};

export type CustomerHistoryPage = {
  customerCode: string;
  customerName: string;
  customerStatus: string;
  items: CustomerHistoryItem[];
  total: number;
  page: number;
  size: number;
  actors: { id: string; name: string }[];
};

export type CustomerHistoryFilter = { from: string; to: string; actorId: string; action: '' | CustomerHistoryAction; page: number; size: number };

export const customerHistoryApi = {
  list(code: string, filter: CustomerHistoryFilter, signal?: AbortSignal) {
    const params = new URLSearchParams({ page: String(filter.page), size: String(filter.size) });
    if (filter.from) params.set('from', filter.from);
    if (filter.to) params.set('to', filter.to);
    if (filter.actorId) params.set('actorId', filter.actorId);
    if (filter.action) params.set('action', filter.action);
    return apiRequest<CustomerHistoryPage>(`/customers/${encodeURIComponent(code)}/history?${params}`, { signal });
  },
};
