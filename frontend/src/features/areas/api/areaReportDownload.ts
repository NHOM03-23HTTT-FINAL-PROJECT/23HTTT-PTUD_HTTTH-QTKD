import { getContractAccessToken } from '@/features/contracts/api/contractHttp';
import { ApiError } from '@/lib/http/client';

/** Gửi điều kiện lọc, tải tập tin báo cáo về máy; máy chủ ghi nhận lượt xuất. */
export async function downloadAreaReport(path: string, body: object, fallbackName: string): Promise<void> {
  const response = await fetch(`/api/v1${path}`, {
    method: 'POST',
    credentials: 'include',
    headers: {
      Authorization: `Bearer ${(await getContractAccessToken()) ?? ''}`,
      'Content-Type': 'application/json',
      'X-QTKD-CSRF': '1',
    },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    const error = (await response.json().catch(() => ({}))) as { code?: string };
    throw new ApiError(response.status, error.code ?? 'EXPORT_FAILED', error);
  }
  const name = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? fallbackName;
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
