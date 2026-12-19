import { api, ApiError, getContractAccessToken, json } from '@/features/contracts/api/contractHttp';
import type { AreaHandover, AreaHandoverOptions, AreaSource, Evidence, OutputDraft, OutputLine, OutputOptions, OutputPeriod, PeriodDetail, OutputFilterOptions, OutputInputOptions, PeriodPage, PreparedPeriod } from '../types/output';
import type { HistoryIndex, HistoryPayment, LockedVersion, PaymentImpact, ReconciliationHold, RelockPreview, UnlockDetail, UnlockForm, UnlockPreview, UnlockSummary, VersionDetail } from '../types/unlock';

type NewDraft = OutputDraft & { sourceKey: string; file: File | null };
const base = '/outputs';
// The existing output list endpoint always returns ten records per page.
export const OUTPUT_LIST_PAGE_SIZE = 10;
const areaSources = `${base}/area-sources`;
const areaHandovers = (id: string) => `/areas/${id}/output-sources`;
const periodPath = (id: string) => `${base}/periods/${id}`;
const unlockPath = (id: string) => `${base}/unlock-requests/${id}`;
const post = <T,>(path: string, body: unknown) => api<T>(path, { method: 'POST', body: json(body) });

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
  handoverOptions: (id: string) => api<AreaHandoverOptions>(`${areaHandovers(id)}/options`),
  handOver: (areaId: string, handover: AreaHandover, file: File | null, sourceId?: string) =>
    api<AreaSource>(sourceId ? `${areaHandovers(areaId)}/${sourceId}` : areaHandovers(areaId),
      { method: 'POST', body: form(handover, [file]) }),
  downloadSource: (source: AreaSource, areaId?: string) =>
    download(`${areaId ? areaHandovers(areaId) : areaSources}/${source.id}/files/${source.revision}`, source.evidenceName),
  periods: () => api<OutputPeriod[]>(`${base}/periods`),
  preparations: (signal: AbortSignal) => api<PreparedPeriod[]>(`${base}/periods?includePreparation=true`, { signal }),
  periodsPage: <T = OutputPeriod>(query: URLSearchParams, signal?: AbortSignal) => api<PeriodPage<T>>(`${base}/periods?${query}`, { signal }),
  contractPeriods: (contractId: string, signal?: AbortSignal) =>
    api<PreparedPeriod[]>(`${base}/periods?includePreparation=true&contractId=${encodeURIComponent(contractId)}`, { signal }),
  period: (id: string, signal?: AbortSignal) => api<PeriodDetail>(`${base}/periods/${id}`, { signal }),
  transition: (period: OutputPeriod, action: 'submit' | 'return' | 'lock', reason?: string) =>
    api<PeriodDetail>(`${base}/periods/${period.id}/${action}`, { method: 'POST', body: json({ revision: period.revision, reason }) }),
  download: (line: string, evidence: Evidence) => download(`${base}/${line}/files/${evidence.id}`, evidence.name),
  preview: (line: string, evidence: Evidence) => fileBlob(`${base}/${line}/files/${evidence.id}`),
  unlockRequests: (period = '', code = '', status?: 'Pending', signal?: AbortSignal) => {
    const query = new URLSearchParams();
    if (period) query.set('period', period);
    if (code) query.set('code', code);
    if (status) query.set('status', status);
    return api<UnlockSummary[]>(`${base}/unlock-requests${query.size ? `?${query}` : ''}`, { signal });
  },
  unlockPreview: (period: string) => api<UnlockPreview>(`${periodPath(period)}/unlock-preview`),
  unlockImpact: (period: string, baseVersionId: string, lineIds: string[]) =>
    post<PaymentImpact>(`${periodPath(period)}/unlock-impact`, { baseVersionId, lineIds }),
  submitUnlock: (period: string, request: UnlockForm, files: File[]) =>
    api<UnlockDetail>(`${periodPath(period)}/unlock-requests`, { method: 'POST', body: form(request, files) }),
  unlockDetail: (id: string) => api<UnlockDetail>(unlockPath(id)),
  unlockEvidence: (id: string, file: Evidence) => download(`${unlockPath(id)}/files/${file.id}`, file.name),
  unlockSourceEvidence: (id: string, line: string, file: Evidence) => download(`${unlockPath(id)}/lines/${line}/files/${file.id}`, file.name),
  decideUnlock: (id: string, approve: boolean, note: string) => post<UnlockDetail>(`${unlockPath(id)}/decision`, { approve, note }),
  openUnlock: (id: string) => post<UnlockDetail>(`${unlockPath(id)}/open`, {}),
  relockPreview: (id: string) => api<RelockPreview>(`${unlockPath(id)}/relock-preview`),
  relock: (id: string, revision: number) => post<LockedVersion>(`${unlockPath(id)}/relock`, { revision }),
  history: (period: string, line: string) => api<HistoryIndex>(`${periodPath(period)}/history?${new URLSearchParams(line ? { line } : {})}`),
  versionDetail: (period: string, version: string, line: string) => {
    const query = new URLSearchParams();
    if (version) query.set('version', version);
    if (line) query.set('line', line);
    return api<VersionDetail>(`${periodPath(period)}/history/detail?${query}`);
  },
  historyEvidence: (period: string, version: string, line: string, file: Evidence) =>
    download(`${periodPath(period)}/history/${version}/lines/${line}/files/${file.id}`, file.name),
  historyPayment: (period: string, version: string, statement: string, line: string, signal?: AbortSignal) => {
    const query = line ? `?${new URLSearchParams({ line })}` : '';
    return api<HistoryPayment>(`${periodPath(period)}/history/${version}/payments/${statement}${query}`, { signal });
  },
  hold: (line: string) => api<ReconciliationHold | undefined>(`${base}/${line}/reconciliation`),
  startHold: (line: string, data: { reason: string; reportedBy: string; evidenceId?: string }) =>
    post<ReconciliationHold>(`${base}/${line}/reconciliation`, data),
  finishHold: (line: string, data: { conclusion: string; basis: string; adjusted: boolean }) =>
    post<ReconciliationHold>(`${base}/${line}/reconciliation/close`, data),
};
