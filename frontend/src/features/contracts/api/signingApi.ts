import { json } from './contractHttp';
import { documentRequest } from './documentApi';
import type { SigningFormOptions, SigningSummary, StartSigningRequest } from '../types/signing';

const root = (code: string) => `/contracts/${encodeURIComponent(code)}/signing-sessions`;
export const signingApi = {
  formOptions: (code: string, signal?: AbortSignal) => documentRequest<SigningFormOptions>(`${root(code)}/form-options`, { signal }),
  list: (code: string, signal?: AbortSignal) => documentRequest<SigningSummary[]>(root(code), { signal }),
  start: (code: string, request: StartSigningRequest, idempotencyKey: string) => documentRequest<SigningSummary>(root(code), { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json(request) }),
  retry: (code: string, id: string) => documentRequest<SigningSummary>(`${root(code)}/${encodeURIComponent(id)}/retry`, { method: 'POST' }),
  cancel: (code: string, id: string, reason: string) => documentRequest<SigningSummary>(`${root(code)}/${encodeURIComponent(id)}/cancel`, { method: 'POST', body: json({ reason }) }),
};
