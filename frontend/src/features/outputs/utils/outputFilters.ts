import type { OutputFilters, OutputFilterOptions } from '../types/output';

export const EMPTY_FILTERS: OutputFilters = { customerId: '', contractId: '', serviceId: '', areaId: '', from: '', to: '', status: '', code: '' };
const MULTI_FILTERS = { customerId: "customerIds", contractId: "contractIds", serviceId: "serviceIds", areaId: "areaIds", status: "statuses" } as const;

export function filterParams(filters: OutputFilters, page?: number) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(filters)) {
    if (!value) continue;
    const multiple = MULTI_FILTERS[key as keyof typeof MULTI_FILTERS];
    if (multiple) value.split(",").forEach(item => params.append(multiple, item));
    else params.set(key, value);
  }
  if (page && page > 1) params.set('page', String(page));
  return params;
}
export function readFilters(params: URLSearchParams): OutputFilters {
  return Object.fromEntries(Object.keys(EMPTY_FILTERS).map(key => {
    const multiple = MULTI_FILTERS[key as keyof typeof MULTI_FILTERS];
    return [key, (multiple ? params.getAll(multiple).join(',') : '') || params.get(key) || ''];
  })) as OutputFilters;
}
export function reconcileFilters(filters: OutputFilters, options: OutputFilterOptions) {
  const keep = (value: string, allowed: string[]) => value.split(",").filter(item => allowed.includes(item)).join(",");
  return { ...filters,
    customerId: keep(filters.customerId, options.customers.map(item => item.id)),
    contractId: keep(filters.contractId, options.contracts.map(item => item.id)),
    serviceId: keep(filters.serviceId, options.services.map(item => item.id)),
    areaId: keep(filters.areaId, options.areas.map(item => item.id)),
    status: keep(filters.status, options.statuses),
  };
}
