import { getContractAccessToken } from '@/features/contracts/api/contractHttp';
import { ApiError, apiRequest } from '@/lib/http/client';
import type { AreaHistoryPage, AreaHistoryQuery } from '../types/area';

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
export async function exportAreaHistory(code: string, format: 'xlsx' | 'pdf', filter: Filter): Promise<void> {
  const response = await fetch(`/api/v1${path(code)}/exports`, {
    method: 'POST',
    credentials: 'include',
    headers: {
      Authorization: `Bearer ${(await getContractAccessToken()) ?? ''}`,
      'Content-Type': 'application/json',
      'X-QTKD-CSRF': '1',
    },
    body: JSON.stringify({ format, ...present(filter) }),
  });
  if (!response.ok) {
    const body = (await response.json().catch(() => ({}))) as { code?: string };
    throw new ApiError(response.status, body.code ?? 'EXPORT_FAILED', body);
  }
  const name = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? `lich-su-${code}.${format}`;
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
