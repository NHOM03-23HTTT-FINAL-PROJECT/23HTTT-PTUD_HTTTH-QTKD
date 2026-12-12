import { apiRequest } from '@/lib/http/client';

export type ContractCustomerItem = { code: string; name: string; taxCode: string; status: 'active' | 'suspended'; contracts: number };
export type ContractCustomerPage = { items: ContractCustomerItem[]; total: number; page: number; size: number };
export type ContractCustomerView = {
  code: string; name: string; taxCode: string; address: string; representative: string;
  status: 'active' | 'suspended'; suspensionReason: string | null; suspendedAt: string | null;
};
export type CustomerContractItem = { code: string; title: string; start: string; end: string; status: string; appendices: number };
export type CustomerAppendixItem = { code: string; title: string; adjustmentTypes: string[]; effectiveFrom: string; applicableUntil: string | null; status: string };
export type ContractQuery = { status: string; from: string; to: string };

const base = (code: string) => `/contract-customers/${encodeURIComponent(code)}`;

export const contractCustomersApi = {
  search(keyword: string, page: number, size: number, signal?: AbortSignal, list?: { statuses: string[]; sort: string; descending: boolean }) {
    const params = new URLSearchParams({ page: String(page), size: String(size) });
    if (keyword) params.set('keyword', keyword);
    list?.statuses.forEach(status => params.append('statuses', status));
    if (list?.sort) { params.set('sort', list.sort); params.set('descending', String(list.descending)); }
    return apiRequest<ContractCustomerPage>(`/contract-customers?${params}`, { signal });
  },
  get: (code: string, signal?: AbortSignal) => apiRequest<ContractCustomerView>(base(code), { signal }),
  async contracts(code: string, query: ContractQuery, signal?: AbortSignal) {
    const params = new URLSearchParams(Object.entries(query).filter(([, v]) => v));
    return (await apiRequest<{ items: CustomerContractItem[] }>(`${base(code)}/contracts?${params}`, { signal })).items;
  },
  async appendices(code: string, contractCode: string, signal?: AbortSignal) {
    return (await apiRequest<{ items: CustomerAppendixItem[] }>(`${base(code)}/contracts/${encodeURIComponent(contractCode)}/appendices`, { signal })).items;
  },
  requestSupplement: (code: string, body: { contractCode: string; appendixCode: string | null; content: string }) =>
    apiRequest<{ documentCode: string; requestedAt: string }>(`${base(code)}/supplement-requests`, { method: 'POST', body: JSON.stringify(body) }),
};
