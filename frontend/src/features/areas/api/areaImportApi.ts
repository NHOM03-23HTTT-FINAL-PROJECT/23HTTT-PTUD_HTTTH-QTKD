import { api, ApiError, getContractAccessToken } from '@/features/contracts/api/contractHttp';

export type AreaImportRow = { row: number; code: string; name: string; parentCode: string | null; level: number | null; valid: boolean; note: string | null };
export type AreaImportCheck = { fileName: string; total: number; validCount: number; errorCount: number; rows: AreaImportRow[] };
export type AreaImportResult = {
  importCode: string; fileName: string; importedAt: string; importedBy: string; createdCount: number; errorCount: number; rows: AreaImportRow[];
};

function upload(file: File) {
  const data = new FormData();
  data.set('file', file);
  return data;
}

async function save(path: string, init: RequestInit, fallbackName: string) {
  const headers = new Headers(init.headers);
  headers.set('Authorization', `Bearer ${(await getContractAccessToken()) ?? ''}`);
  if (init.method === 'POST') headers.set('X-QTKD-CSRF', '1');
  const response = await fetch(`/api/v1${path}`, { ...init, headers, credentials: 'include' });
  if (!response.ok) {
    const error = (await response.json().catch(() => ({}))) as Record<string, unknown>;
    throw new ApiError(String(error.code ?? 'DOWNLOAD_FAILED'), response.status, error);
  }
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1];
  const href = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = href;
  link.download = name ? decodeURIComponent(name) : fallbackName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(href), 30_000);
}

export const areaImportApi = {
  template: () => save('/areas/import-template', {}, 'bieu-mau-nhap-khu-vuc.xlsx'),
  check: (file: File) => api<AreaImportCheck>('/areas/import/check', { method: 'POST', body: upload(file) }),
  checkReport: (file: File) => save('/areas/import/check-report', { method: 'POST', body: upload(file) }, 'bao-cao-kiem-tra.xlsx'),
  commit: (file: File) => api<AreaImportResult>('/areas/import', { method: 'POST', body: upload(file) }),
  report: (importCode: string) => save(`/areas/imports/${encodeURIComponent(importCode)}/report`, {}, `${importCode}.xlsx`),
};
