import { api, ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import type { AreaHandover, AreaSource, Evidence, OutputDraft, OutputLine, OutputOptions, OutputPeriod, PeriodDetail, OutputFilterOptions, OutputInputOptions } from '../types/output';

type NewDraft = OutputDraft & { sourceKey: string; file: File | null };
const base = '/outputs';
const areaSources = `${base}/area-sources`;
const areaHandovers = (id: string) => `/areas/${id}/output-sources`;

function form(payload: unknown, files: (File | null)[]) {
  const data = new FormData();
  data.set('payload', json(payload));
  files.forEach((file, index) => { if (file) data.set(`file-${index}`, file); });
  return data;
}

function entry(contractId: string, billingPeriod: string, lines: NewDraft[]) {
  return form({ contractId, billingPeriod, lines: lines.map(({ file, ...line }) => line) }, lines.map(line => line.file));
}

async function fileBlob(path: string) {
  const token = await getContractAccessToken();
  const response = await fetch(`/api/v1${path}`, { headers: { Authorization: `Bearer ${token}` } });
  if (!response.ok) throw new ApiError((await response.json().catch(() => ({}))).code ?? 'FILE_UNAVAILABLE', response.status);
  return response.blob();
}

async function download(path: string, name: string) {
  const href = URL.createObjectURL(await fileBlob(path));
  const link = document.createElement('a');
  link.href = href;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(href), 30_000);
}

export const outputsApi = {
  options: () => api<OutputOptions>(`${base}/options`),
  filterOptions: (query: URLSearchParams, signal?: AbortSignal) => api<OutputFilterOptions>(`${base}/filter-options?${query}`, { signal }),
  inputOptions: (contractId = '', performedAt = '', lineId = '', signal?: AbortSignal) => {
    const query = new URLSearchParams();
    if (contractId) query.set('contractId', contractId);
    if (performedAt) query.set('performedAt', performedAt);
    return api<OutputInputOptions>(`${base}${lineId ? `/${lineId}` : ''}/entry-options?${query}`, { signal });
  },
  list: (query: URLSearchParams, signal?: AbortSignal) => api<{ items: OutputLine[]; total: number }>(`${base}?${query}`, { signal }),
  get: (id: string) => api<OutputLine>(`${base}/${id}`),
  check: (contractId: string, period: string, lines: NewDraft[]) =>
    api<{ lines: { index: number; error: string | null; missingPrice: boolean }[] }>(`${base}/check`, {
      method: 'POST', body: entry(contractId, period, lines),
    }),
  create: (contractId: string, period: string, lines: NewDraft[]) =>
    api<{ items: OutputLine[] }>(base, { method: 'POST', body: entry(contractId, period, lines) }),
  adjust: (id: string, line: OutputDraft, version: number, reason: string, file: File) =>
    api<OutputLine>(`${base}/${id}/adjust`, { method: 'POST', body: form({ ...line, version, reason }, [file]) }),
  sources: () => api<AreaSource[]>(areaSources),
  receiveSource: (source: AreaSource) => api<OutputLine>(
    `${areaSources}/${source.id}/${source.outputId ? 'revise' : 'receive'}`,
    { method: 'POST', body: json({ revision: source.revision, outputVersion: source.outputVersion }) }),
  handovers: (id: string) => api<AreaSource[]>(areaHandovers(id)),
  handoverOptions: (id: string) => api<OutputOptions>(`${areaHandovers(id)}/options`),
  handOver: (areaId: string, handover: AreaHandover, file: File | null, sourceId?: string) =>
    api<AreaSource>(sourceId ? `${areaHandovers(areaId)}/${sourceId}` : areaHandovers(areaId),
      { method: 'POST', body: form(handover, [file]) }),
  downloadSource: (source: AreaSource, areaId?: string) =>
    download(`${areaId ? areaHandovers(areaId) : areaSources}/${source.id}/files/${source.revision}`, source.evidenceName),
  periods: () => api<OutputPeriod[]>(`${base}/periods`),
  period: (id: string) => api<PeriodDetail>(`${base}/periods/${id}`),
  transition: (period: OutputPeriod, action: 'submit' | 'return' | 'lock', reason?: string) =>
    api<PeriodDetail>(`${base}/periods/${period.id}/${action}`, { method: 'POST', body: json({ revision: period.revision, reason }) }),
  download: (line: string, evidence: Evidence) => download(`${base}/${line}/files/${evidence.id}`, evidence.name),
  preview: (line: string, evidence: Evidence) => fileBlob(`${base}/${line}/files/${evidence.id}`),
};
