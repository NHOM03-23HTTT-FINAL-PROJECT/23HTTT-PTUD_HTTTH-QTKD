import { api, ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import type { Choice, Evidence, OutputDraft, OutputLine, OutputOptions, OutputPeriod, PeriodDetail } from '../types/output';

type NewDraft = OutputDraft & { sourceKey: string; file: File | null };
const base = '/outputs';

function form(payload: unknown, files: (File | null)[]) {
  const data = new FormData();
  data.set('payload', json(payload));
  files.forEach((file, index) => { if (file) data.set(`file-${index}`, file); });
  return data;
}

function entry(contractId: string, billingPeriod: string, lines: NewDraft[], acceptExceptions = false) {
  return form({ contractId, billingPeriod, acceptExceptions, lines: lines.map(({ file, ...line }) => line) }, lines.map(line => line.file));
}

export const outputsApi = {
  options: () => api<OutputOptions>(`${base}/options`),
  list: (query: URLSearchParams) => api<{ items: OutputLine[]; total: number }>(`${base}?${query}`),
  get: (id: string) => api<OutputLine>(`${base}/${id}`),
  check: (contractId: string, period: string, lines: NewDraft[]) =>
    api<{ lines: { index: number; error: string | null; exception: string | null; missingPrice: boolean }[] }>(`${base}/check`, {
      method: 'POST', body: entry(contractId, period, lines),
    }),
  create: (contractId: string, period: string, lines: NewDraft[], acceptExceptions: boolean) =>
    api<{ items: OutputLine[] }>(base, { method: 'POST', body: entry(contractId, period, lines, acceptExceptions) }),
  adjust: (id: string, line: OutputDraft, version: number, reason: string, file: File) =>
    api<OutputLine>(`${base}/${id}/adjust`, { method: 'POST', body: form({ ...line, version, reason }, [file]) }),
  sources: () => api<Choice[]>(`${base}/area-sources`),
  periods: () => api<OutputPeriod[]>(`${base}/periods`),
  period: (id: string) => api<PeriodDetail>(`${base}/periods/${id}`),
  transition: (period: OutputPeriod, action: 'submit' | 'return' | 'lock', reason?: string) =>
    api<PeriodDetail>(`${base}/periods/${period.id}/${action}`, { method: 'POST', body: json({ revision: period.revision, reason }) }),
  async download(line: string, evidence: Evidence) {
    const token = await getContractAccessToken();
    const response = await fetch(`/api/v1${base}/${line}/files/${evidence.id}`, { headers: { Authorization: `Bearer ${token}` } });
    if (!response.ok) throw new ApiError((await response.json().catch(() => ({}))).code ?? 'FILE_UNAVAILABLE', response.status);
    const href = URL.createObjectURL(await response.blob());
    const link = document.createElement('a');
    link.href = href;
    link.download = evidence.name;
    link.click();
    window.setTimeout(() => URL.revokeObjectURL(href), 30_000);
  },
};
