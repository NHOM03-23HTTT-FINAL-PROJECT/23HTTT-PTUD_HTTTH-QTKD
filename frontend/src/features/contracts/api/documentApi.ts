import { api, ApiError, getContractAccessToken } from './contractHttp';
import { apiAuthState, clearApiAuth } from '@/lib/http/client';

export function endDocumentSession(error: unknown): void {
  if (error instanceof ApiError && error.status === 401 && apiAuthState()) {
    clearApiAuth();
    window.dispatchEvent(new CustomEvent('qtkd:session-ended', { detail: error.details.sessionStatus ?? 'expired' }));
  }
}
export async function documentRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  try { return await api<T>(path, init); }
  catch (error) { endDocumentSession(error); throw error; }
}
export function queryString(query: object): string {
  return new URLSearchParams(Object.entries(query).filter(([, value]) => value !== '' && value != null).map(([key, value]) => [key, String(value)])).toString();
}
export function downloadDocumentFile(kind: 'contract' | 'appendix', code: string, id: string, name: string): Promise<void> {
  return downloadFile(documentAttachmentPath(kind, code, id), name);
}
export function documentAttachmentPath(kind: 'contract' | 'appendix' | 'exit', code: string, id: string): string {
  const root = { contract: 'contracts', appendix: 'appendices', exit: 'contract-exits' }[kind];
  return `/${root}/${encodeURIComponent(code)}/attachments/${encodeURIComponent(id)}`;
}
export async function getDocumentFile(path: string): Promise<Blob> {
  try {
    const response = await fetch(`/api/v1${path}`, {
      headers: { Authorization: `Bearer ${(await getContractAccessToken()) ?? ''}` },
    });
    if (!response.ok) {
      const body = await response.json().catch(() => ({})) as Record<string, unknown>;
      throw new ApiError(String(body.code ?? 'FILE_UNAVAILABLE'), response.status, body);
    }
    return await response.blob();
  } catch (error) { endDocumentSession(error); throw error; }
}

export async function downloadFile(path: string, name: string): Promise<void> {
  const url = URL.createObjectURL(await getDocumentFile(path));
  const link = document.createElement('a'); link.href = url; link.download = name; link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
