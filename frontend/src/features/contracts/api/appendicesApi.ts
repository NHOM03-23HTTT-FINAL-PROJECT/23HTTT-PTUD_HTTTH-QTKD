import { json } from './contractHttp';
import type { SubmitCheck } from '../types/contract';
import { documentRequest, downloadDocumentFile, queryString } from './documentApi';
import type { AppendixDetail, AppendixDraft, AppendixFormOptions, AppendixPage, AppendixParent, AppendixQuery, AppendixWriteResult, DocumentListQuery, DocumentPage, EffectiveContract } from '../types/appendix';

const root = (code: string) => `/appendices/${encodeURIComponent(code)}`;
type ParentWire = Omit<AppendixParent, 'effectiveFrom' | 'effectiveTo'> & { effectiveFrom?: string; effectiveTo?: string; startDate?: string; endDate?: string };
type OptionsWire = Omit<AppendixFormOptions, 'parent'> & { parent: ParentWire };
type DetailWire = Omit<AppendixDetail, 'parent'> & { parent: ParentWire };
type WriteWire = Omit<AppendixWriteResult, 'appendix'> & { appendix: DetailWire };
// Options expose ContractRecord dates, while detail currently exposes AppendixParent dates.
// Keep every read/write boundary on the same frontend model, including replayed writes.
function normalizeParent(parent: ParentWire): AppendixParent {
  const { startDate, endDate, effectiveFrom, effectiveTo, ...identity } = parent;
  return { ...identity, effectiveFrom: effectiveFrom ?? startDate ?? '', effectiveTo: effectiveTo ?? endDate ?? '' };
}
const normalizeDetail = (data: DetailWire): AppendixDetail => ({ ...data, parent: normalizeParent(data.parent) });
async function write(path: string, init: RequestInit): Promise<AppendixWriteResult> {
  const result = await documentRequest<WriteWire>(path, init);
  return { ...result, appendix: normalizeDetail(result.appendix) };
}
export const appendicesApi = {
  list: (query: AppendixQuery = {}, signal?: AbortSignal) => documentRequest<AppendixPage>(`/appendices?${queryString(query)}`, { signal }),
  listDocuments: (query: DocumentListQuery = {}, signal?: AbortSignal) => documentRequest<DocumentPage>(`/contracts?${queryString({ ...query, documentType: query.documentType ?? 'all' })}`, { signal }),
  async get(code: string, signal?: AbortSignal): Promise<AppendixDetail> {
    return normalizeDetail(await documentRequest<DetailWire>(root(code), { signal }));
  },
  async options(parentCode: string, signal?: AbortSignal): Promise<AppendixFormOptions> {
    const data = await documentRequest<OptionsWire>(`/contracts/${encodeURIComponent(parentCode)}/appendix-options`, { signal });
    return { ...data, parent: normalizeParent(data.parent) };
  },
  create: (parentCode: string, baseVersion: number, draft: AppendixDraft, idempotencyKey: string) => write(`/contracts/${encodeURIComponent(parentCode)}/appendices`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json({ baseVersion, draft }) }),
  update: (code: string, version: number, draft: AppendixDraft, idempotencyKey: string) => write(root(code), { method: 'PUT', headers: { 'Idempotency-Key': idempotencyKey }, body: json({ version, draft }) }),
  cancel: (code: string, version: number, reason: string, idempotencyKey: string) => write(`${root(code)}/cancel`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json({ version, reason }) }),
  checkSubmit: (code: string) => documentRequest<SubmitCheck>(`${root(code)}/submit-check`),
  submit: (code: string, baseVersion: number, idempotencyKey: string) => write(`${root(code)}/submit`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json({ baseVersion }) }),
  resubmitWithdrawn: (code: string, baseVersion: number, idempotencyKey: string) => write(`${root(code)}/resubmit-withdrawn`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: json({ baseVersion }) }),
  upload(code: string, baseVersion: number, file: File, idempotencyKey: string) {
    const body = new FormData(); body.set('file', file); body.set('baseVersion', String(baseVersion));
    return write(`${root(code)}/attachments`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body });
  },
  removeFile: (code: string, id: string, baseVersion: number, idempotencyKey: string) => write(`${root(code)}/attachments/${encodeURIComponent(id)}?baseVersion=${baseVersion}`, { method: 'DELETE', headers: { 'Idempotency-Key': idempotencyKey } }),
  download: (code: string, id: string, name: string) => downloadDocumentFile('appendix', code, id, name),
  effective: (code: string, signal?: AbortSignal, at?: string) => documentRequest<EffectiveContract>(`/contracts/${encodeURIComponent(code)}/effective${at ? `?${queryString({ at })}` : ''}`, { signal }),
};
