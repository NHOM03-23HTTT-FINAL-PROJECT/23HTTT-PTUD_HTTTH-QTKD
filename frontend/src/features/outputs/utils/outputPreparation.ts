import type { PreparedPeriod } from '../types/output';

export const statuses = [
  { value: 'all', label: 'Tất cả trạng thái' },
  { value: 'Draft', label: 'Chưa khóa' },
  { value: 'returned', label: 'Cần hoàn thiện' },
  { value: 'Confirmed', label: 'Chờ xem xét' },
  { value: 'Locked', label: 'Đã khóa' },
  { value: 'Adjusting', label: 'Đang mở khóa đặc biệt' },
];
export const conditions = [
  { value: '', label: 'Mọi điều kiện trình' },
  { value: 'ready', label: 'Đủ điều kiện trình' },
  { value: 'blocked', label: 'Bị chặn' },
];
export const reasons = [
  { value: 'EVIDENCE_MISSING', label: 'Thiếu chứng từ' },
  { value: 'NOT_CONFIRMED', label: 'Chưa xác nhận sản lượng' },
  { value: 'AREA_RECHECK_PENDING', label: 'Chờ tiếp nhận bản xác nhận lại' },
  { value: 'RECONCILIATION_OPEN', label: 'Còn đối soát chưa hoàn tất' },
  { value: 'AREA_SOURCE_UNRECEIVED', label: 'Chưa tiếp nhận dữ liệu khu vực' },
];

export type PreparationFilters = {
  contracts: string[]; customers: string[]; from: string; to: string;
  status: string; condition: string; reasons: string[];
};

export const includesDrafts = (status: string) => ['all', 'Draft', 'returned'].includes(status);
export const returned = (p: PreparedPeriod) => p.status === 'Draft' && !!p.returnReason;

export function normalize(filters: PreparationFilters): PreparationFilters {
  if (!includesDrafts(filters.status)) return { ...filters, condition: '', reasons: [] };
  return filters.reasons.length ? { ...filters, condition: 'blocked' } : filters;
}

export function readPreparation(params: URLSearchParams): PreparationFilters {
  const month = (key: string) => {
    const value = params.get(key) ?? '';
    return /^\d{4}-(0[1-9]|1[0-2])$/.test(value) ? value : '';
  };
  const multi = (key: string) => [...new Set(params.getAll(key).filter(Boolean))];
  return normalize({
    contracts: multi('contractIds'), customers: multi('customerIds'), from: month('from'), to: month('to'),
    status: statuses.find(x => x.value === params.get('trang-thai'))?.value ?? 'Draft',
    condition: conditions.find(x => x.value === params.get('condition'))?.value ?? '',
    reasons: multi('reasons').filter(reason => reasons.some(x => x.value === reason)),
  });
}

export function preparationParams(filters: PreparationFilters, page = 1) {
  const params = new URLSearchParams();
  if (filters.status !== 'Draft') params.set('trang-thai', filters.status);
  for (const key of ['from', 'to', 'condition'] as const) if (filters[key]) params.set(key, filters[key]);
  filters.contracts.forEach(id => params.append('contractIds', id));
  filters.customers.forEach(id => params.append('customerIds', id));
  filters.reasons.forEach(reason => params.append('reasons', reason));
  if (page > 1) params.set('page', String(page));
  return params;
}

function priority(p: PreparedPeriod) {
  if (returned(p)) return 0;
  if (p.status !== 'Draft') return 3;
  return p.canSubmit ? 2 : 1;
}

function compare(a: PreparedPeriod, b: PreparedPeriod) {
  return priority(a) - priority(b) || a.billingPeriod.localeCompare(b.billingPeriod)
    || a.contractCode.localeCompare(b.contractCode, 'vi', { numeric: true });
}

export function groupPeriods(periods: PreparedPeriod[], filters: PreparationFilters) {
  const groups = new Map<string, PreparedPeriod[]>();
  for (const period of periods) {
    if (filters.contracts.length && !filters.contracts.includes(period.contractId)) continue;
    if (filters.customers.length && !filters.customers.includes(period.customerId)) continue;
    if (filters.from && period.billingPeriod < filters.from || filters.to && period.billingPeriod > filters.to) continue;
    if (filters.status === 'returned' ? !returned(period) : filters.status !== 'all' && filters.status !== period.status) continue;
    if (filters.condition && (period.status !== 'Draft' || period.canSubmit !== (filters.condition === 'ready'))) continue;
    if (filters.reasons.length && !filters.reasons.some(reason => period.blockerSummary[reason] > 0)) continue;
    const group = groups.get(period.contractId);
    if (group) group.push(period);
    else groups.set(period.contractId, [period]);
  }
  return [...groups.values()].map(group => group.sort(compare)).sort((a, b) => compare(a[0], b[0]));
}
