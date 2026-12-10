import type { OutputFilters, OutputFilterOptions } from '../types/output';

export const EMPTY_FILTERS: OutputFilters = { customerId: '', contractId: '', serviceId: '', areaId: '', from: '', to: '', status: '', code: '' };
export function filterParams(filters: OutputFilters, page?: number) {
  const params = new URLSearchParams(Object.entries(filters).filter(([, value]) => value));
  if (page && page > 1) params.set('page', String(page));
  return params;
}
export function readFilters(params: URLSearchParams): OutputFilters {
  return Object.fromEntries(Object.keys(EMPTY_FILTERS).map(key => [key, params.get(key) ?? ''])) as OutputFilters;
}
export function reconcileFilters(filters: OutputFilters, options: OutputFilterOptions) {
  const next = { ...filters };
  if (next.customerId && !options.customers.some(x => x.id === next.customerId)) next.customerId = '';
  if (next.contractId && !options.contracts.some(x => x.id === next.contractId && (!next.customerId || x.customerId === next.customerId))) next.contractId = '';
  if (next.serviceId && !options.services.some(x => x.id === next.serviceId)) next.serviceId = '';
  if (next.areaId && !options.areas.some(x => x.id === next.areaId)) next.areaId = '';
  if (next.status && !options.statuses.includes(next.status)) next.status = '';
  return next;
}
