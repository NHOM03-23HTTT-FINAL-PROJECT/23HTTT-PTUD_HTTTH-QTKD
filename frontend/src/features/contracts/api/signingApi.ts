import { json } from './contractHttp';
import { documentRequest, downloadFile, queryString } from './documentApi';
import type { SigningFormOptions, SigningProgress, SigningSummary, StartSigningRequest, SigningInboxPage, SigningInboxQuery } from '../types/signing';

const root = (code: string) => `/contracts/${encodeURIComponent(code)}/signing-sessions`;
export const signingSignedFilePath = (code: string, id: string) => `${root(code)}/${encodeURIComponent(id)}/signed-file`;
export const signingApi = {
  inbox: (query: SigningInboxQuery = {}, signal?: AbortSignal) => documentRequest<SigningInboxPage>(`/signing-inbox?${queryString(query)}`, { signal }),
  signingLink: (id: string, signal?: AbortSignal) => documentRequest<{ url: string }>(`/signing-inbox/${encodeURIComponent(id)}/link`, { signal }),
  formOptions: (code: string, signal?: AbortSignal) => documentRequest<SigningFormOptions>(`${root(code)}/form-options`, { signal }),
  list: (code: string, signal?: AbortSignal) => documentRequest<SigningSummary[]>(root(code), { signal }),
  progress: (code: string, signal?: AbortSignal) => documentRequest<SigningProgress>(`${root(code)}/progress`, { signal }),
  downloadSigned: (code: string, id: string) => downloadFile(signingSignedFilePath(code, id), `${code}-da-ky.html`),
  start: (code: string, request: StartSigningRequest, idempotencyKey: string) => documentRequest<SigningSummary>(root(code), { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json(request) }),
  retry: (code: string, id: string) => documentRequest<SigningSummary>(`${root(code)}/${encodeURIComponent(id)}/retry`, { method: 'POST' }),
  cancel: (code: string, id: string, reason: string) => documentRequest<SigningSummary>(`${root(code)}/${encodeURIComponent(id)}/cancel`, { method: 'POST', body: json({ reason }) }),
};
