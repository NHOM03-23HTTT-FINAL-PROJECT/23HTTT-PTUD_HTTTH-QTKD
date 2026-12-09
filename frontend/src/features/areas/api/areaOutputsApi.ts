import { apiRequest } from '@/lib/http/client';
import type { AreaOutputQuery, AreaOutputs } from '../types/area';
import { downloadAreaReport } from './areaReportDownload';

const path = (code: string) => `/areas/${encodeURIComponent(code)}/outputs`;

function present(query: AreaOutputQuery) {
  return Object.fromEntries(Object.entries(query).filter(([, value]) => value !== '' && value !== false));
}

export function fetchAreaOutputs(code: string, query: AreaOutputQuery): Promise<AreaOutputs> {
  const params = new URLSearchParams(Object.entries(present(query)).map(([key, value]) => [key, String(value)]));
  return apiRequest<AreaOutputs>(`${path(code)}?${params}`);
}

export function exportAreaOutputs(code: string, format: 'xlsx' | 'pdf', query: AreaOutputQuery): Promise<void> {
  return downloadAreaReport(`${path(code)}/exports`, { format, ...present(query) }, `san-luong-${code}.${format}`);
}
