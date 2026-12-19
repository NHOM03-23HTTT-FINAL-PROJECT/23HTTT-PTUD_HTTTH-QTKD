import { api } from '@/features/contracts/api/contractHttp';
import type { PaymentStatus } from '@/features/payments/types/payment';

export type PriceLookupLine = {
  serviceId: string; service: string; areaId: string | null; area: string | null; unit: string;
  unitPrice: number; taxRate: number; appliedFrom: string | null; appliedTo: string | null;
};

export type PriceLookupRow = {
  id: string; code: string; customer: string; contract: string; version: number; status: string;
  effectiveFrom: string; effectiveTo: string; appliedFrom: string | null; appliedTo: string | null;
  parentId: string | null; lines: PriceLookupLine[];
};

export type PriceLookupHistory = {
  selected: PriceLookupRow; versions: PriceLookupRow[];
  activity: { at: string; action: string; actor: string | null; before: string | null; after: string | null; note: string | null }[];
  payments: { id: string; code: string; billingPeriod: string; status: PaymentStatus }[];
};

type LookupOptions = { services: { id: string; name: string }[]; areas: { id: string; name: string }[] };
const base = '/price-lists/lookup';

export const priceLookupApi = {
  options: (signal?: AbortSignal) => api<LookupOptions>(`${base}/options`, { signal }),
  list: (query: string, signal?: AbortSignal) =>
    api<{ items: PriceLookupRow[]; page: number; pageSize: number; total: number }>(`${base}?${query}`, { signal }),
  history: (code: string, signal?: AbortSignal) => api<PriceLookupHistory>(`/price-lists/${encodeURIComponent(code)}/history`, { signal }),
};
