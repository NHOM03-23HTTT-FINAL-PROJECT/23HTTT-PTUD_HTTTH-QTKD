import type { PeriodDetail, PreparedPeriod } from '../types/output';

export const PERIOD_PAGE_SIZE = 20;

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

export function readPreparation(params: URLSearchParams, defaultStatus = 'Draft'): PreparationFilters {
  const month = (key: string) => {
    const value = params.get(key) ?? '';
    return /^\d{4}-(0[1-9]|1[0-2])$/.test(value) ? value : '';
  };
  const multi = (key: string) => [...new Set(params.getAll(key).filter(Boolean))];
  return normalize({
    contracts: multi('contractIds'), customers: multi('customerIds'), from: month('from'), to: month('to'),
    status: statuses.find(x => x.value === params.get('trang-thai'))?.value ?? defaultStatus,
    condition: conditions.find(x => x.value === params.get('condition'))?.value ?? '',
    reasons: multi('reasons').filter(reason => reasons.some(x => x.value === reason)),
  });
}

export function preparationParams(filters: PreparationFilters, page = 1, defaultStatus = 'Draft') {
  const params = new URLSearchParams();
  if (filters.status !== defaultStatus) params.set('trang-thai', filters.status);
  for (const key of ['from', 'to', 'condition'] as const) if (filters[key]) params.set(key, filters[key]);
  filters.contracts.forEach(id => params.append('contractIds', id));
  filters.customers.forEach(id => params.append('customerIds', id));
  filters.reasons.forEach(reason => params.append('reasons', reason));
  if (page > 1) params.set('page', String(page));
  return params;
}

export function buildPeriodPageQuery(
  filters: PreparationFilters,
  page: number,
  options: { includePreparation: boolean },
) {
  const params = new URLSearchParams({ paged: 'true', page: String(Math.max(1, page)) });
  if (options.includePreparation) params.set('includePreparation', 'true');
  if (filters.status) params.set('status', filters.status);
  if (filters.from) params.set('from', filters.from);
  if (filters.to) params.set('to', filters.to);
  if (filters.condition) params.set('condition', filters.condition);
  filters.contracts.forEach(id => params.append('contractIds', id));
  filters.customers.forEach(id => params.append('customerIds', id));
  filters.reasons.forEach(reason => params.append('reasons', reason));
  return params;
}

export function groupPagePeriods(items: PreparedPeriod[]) {
  const groups = new Map<string, PreparedPeriod[]>();
  for (const period of items) {
    const group = groups.get(period.contractId);
    if (group) group.push(period);
    else groups.set(period.contractId, [period]);
  }
  return [...groups.values()];
}

export function canRequestLock(detail?: PeriodDetail | null): {
  allowed: boolean;
  reason: 'empty' | 'status' | 'blocked' | 'ready';
  hasWarnings: boolean;
} {
  if (!detail || detail.lines.length === 0) return { allowed: false, reason: 'empty', hasWarnings: false };
  if (detail.period.status !== 'Draft') return { allowed: false, reason: 'status', hasWarnings: detail.warnings.length > 0 };
  if (detail.blockers.length > 0) return { allowed: false, reason: 'blocked', hasWarnings: detail.warnings.length > 0 };
  return { allowed: true, reason: 'ready', hasWarnings: detail.warnings.length > 0 };
}

export function canSubmitLockRequest(state: {
  contractId: string;
  billingPeriod: string;
  matchedPeriod?: PreparedPeriod | null;
  detail?: PeriodDetail | null;
  busy: boolean;
  optionsLoading?: boolean;
  periodsLoading: boolean;
  detailLoading: boolean;
  selectedContractValid?: boolean;
  optionsError?: string;
  periodsError?: string;
  detailError?: string;
}): boolean {
  if (!state.contractId || !state.billingPeriod) return false;
  if (state.busy || state.optionsLoading || state.periodsLoading || state.detailLoading) return false;
  if (state.selectedContractValid === false) return false;
  if (state.optionsError || state.periodsError || state.detailError) return false;
  if (!state.matchedPeriod || state.matchedPeriod.contractId !== state.contractId ||
    state.matchedPeriod.billingPeriod !== state.billingPeriod || state.matchedPeriod.status !== 'Draft') {
    return false;
  }
  if (!state.detail || state.detail.period.id !== state.matchedPeriod.id) return false;
  return canRequestLock(state.detail).allowed;
}
