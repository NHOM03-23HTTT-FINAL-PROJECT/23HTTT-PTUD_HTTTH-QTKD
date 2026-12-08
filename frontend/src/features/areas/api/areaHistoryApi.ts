import { apiRequest } from '@/lib/http/client';
import type { AreaHistoryPage, AreaHistoryQuery } from '../types/area';
import { downloadAreaReport } from './areaReportDownload';

const path = (code: string) => `/areas/${encodeURIComponent(code)}/history`;

type Filter = Omit<AreaHistoryQuery, 'page' | 'size'>;

function present(filter: Partial<AreaHistoryQuery>) {
  return Object.fromEntries(Object.entries(filter).filter(([, value]) => value !== '' && value != null));
}

export function fetchAreaHistory(code: string, query: AreaHistoryQuery): Promise<AreaHistoryPage> {
  const params = new URLSearchParams(Object.entries(present(query)).map(([key, value]) => [key, String(value)]));
  return apiRequest<AreaHistoryPage>(`${path(code)}?${params}`);
}

/** Tải báo cáo theo đúng điều kiện lọc đang áp dụng; máy chủ ghi nhận lượt xuất. */
export function exportAreaHistory(code: string, format: 'xlsx' | 'pdf', filter: Filter): Promise<void> {
  return downloadAreaReport(`${path(code)}/exports`, { format, ...present(filter) }, `lich-su-${code}.${format}`);
}
