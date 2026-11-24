import { documentRequest } from '@/features/contracts/api/documentApi';
import { ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import type { IncompletePriceListDraft, PriceListDetail, PriceListDraft, PriceListFull, PriceListCancelResult, PriceListOptions, PriceListSummary, PriceListUpdateResult, RecordResponseInput, SendPriceListInput } from '../types/priceList';

async function download(path: string, name: string): Promise<Response> {
  const response = await fetch(`/api/v1${path}`, { headers: { Authorization: `Bearer ${(await getContractAccessToken()) ?? ''}` } });
  if (!response.ok) {
    const body = (await response.json().catch(() => ({}))) as Record<string, unknown>;
    throw new ApiError(String(body.code ?? 'FILE_UNAVAILABLE'), response.status, body);
  }
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  return response;
}

const EMPTY_ID = '00000000-0000-0000-0000-000000000000';

const lineInputs = (draft: PriceListDraft) => draft.lines.map((line) => ({
  serviceId: line.serviceId || EMPTY_ID,
  areaId: line.areaId || null,
  unit: line.unit,
  unitPrice: Number(line.unitPrice) || 0,
  taxRate: Number(line.taxRate) || 0,
}));

export const priceListsApi = {
  options: (contractCode: string, signal?: AbortSignal) =>
    documentRequest<PriceListOptions>(`/contracts/${encodeURIComponent(contractCode)}/price-list-options`, { signal }),

  async create(contractCode: string, draft: PriceListDraft): Promise<PriceListDetail> {
    const lines = lineInputs(draft);
    const result = await documentRequest<{ priceList: PriceListDetail }>(`/contracts/${encodeURIComponent(contractCode)}/price-lists`, {
      method: 'POST',
      body: json({ effectiveFrom: draft.effectiveFrom, effectiveTo: draft.effectiveTo, lines }),
    });
    return result.priceList;
  },

  autosave: (contractCode: string, input: { code: string | null; baseVersion: number | null; draft: PriceListDraft }, keepalive = false) =>
    documentRequest<{ code: string; version: number }>(`/contracts/${encodeURIComponent(contractCode)}/price-list-draft`, {
      method: 'PUT',
      keepalive,
      body: json({
        code: input.code, baseVersion: input.baseVersion, effectiveFrom: input.draft.effectiveFrom, effectiveTo: input.draft.effectiveTo,
        lines: lineInputs(input.draft).filter((line) => line.serviceId !== EMPTY_ID),
      }),
    }),

  incompleteDraft: async () => (await documentRequest<{ draft: IncompletePriceListDraft | null }>('/price-list-draft')).draft,

  discardDraft: (code: string) => documentRequest<void>(`/price-list-draft/${encodeURIComponent(code)}`, { method: 'DELETE' }),

  complete: (code: string, baseVersion: number, draft: PriceListDraft) =>
    documentRequest<PriceListFull>(`/price-lists/${encodeURIComponent(code)}/complete`, {
      method: 'POST',
      body: json({ baseVersion, effectiveFrom: draft.effectiveFrom, effectiveTo: draft.effectiveTo, lines: lineInputs(draft) }),
    }),

  update: (code: string, baseVersion: number, draft: PriceListDraft, reason: string) =>
    documentRequest<PriceListUpdateResult>(`/price-lists/${encodeURIComponent(code)}`, {
      method: 'PUT',
      body: json({ baseVersion, effectiveFrom: draft.effectiveFrom, effectiveTo: draft.effectiveTo, lines: lineInputs(draft), reason }),
    }),

  cancel: (code: string, baseVersion: number, reason: string) =>
    documentRequest<PriceListCancelResult>(`/price-lists/${encodeURIComponent(code)}/cancel`, { method: 'POST', body: json({ baseVersion, reason }) }),

  get: (code: string, signal?: AbortSignal) => documentRequest<PriceListFull>(`/price-lists/${encodeURIComponent(code)}`, { signal }),

  async list(signal?: AbortSignal): Promise<PriceListSummary[]> {
    return (await documentRequest<{ items: PriceListSummary[] }>('/price-lists', { signal })).items;
  },

  send: (code: string, input: SendPriceListInput) =>
    documentRequest<PriceListFull>(`/price-lists/${encodeURIComponent(code)}/sends`, { method: 'POST', body: json(input) }),

  respond(code: string, input: RecordResponseInput) {
    const form = new FormData();
    form.set('result', input.result);
    form.set('responseDate', input.responseDate);
    form.set('note', input.note);
    if (input.file) form.set('file', input.file);
    return documentRequest<PriceListFull>(`/price-lists/${encodeURIComponent(code)}/responses`, { method: 'POST', body: form });
  },

  async exportFile(code: string, version: number, format: string, handover = false) {
    const params = new URLSearchParams({ format, version: String(version), handover: String(handover) });
    const response = await download(`/price-lists/${encodeURIComponent(code)}/export?${params}`, `${code}_v${version}.${format}`);
    const token = response.headers.get('X-QTKD-Handover');
    if (handover && !token) throw new ApiError('HANDOVER_DOWNLOAD_REQUIRED', 409);
    return token;
  },

  downloadResponseDocument: (code: string, responseId: string, name: string) =>
    download(`/price-lists/${encodeURIComponent(code)}/responses/${encodeURIComponent(responseId)}/document`, name),
  downloadBasis: (code: string, roundId: string, attachmentId: string, name: string) =>
    download(`/price-lists/${encodeURIComponent(code)}/approval/rounds/${encodeURIComponent(roundId)}/attachments/${encodeURIComponent(attachmentId)}`, name),
};
