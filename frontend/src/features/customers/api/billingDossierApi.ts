import { apiRequest } from '@/lib/http/client';
import type { Evidence } from '@/features/outputs/types/output';

export type BillingMark = 'matches-plan' | 'needs-clarification';
export type SuspendedCustomer = { code: string; name: string; suspendedAt: string | null; reason: string | null };
export type BillingPlanItem = { code: string; kind: string; department: string; option: string };
export type BillingLine = {
  id: string; recordCode: string | null; contractId: string; contractCode: string; billingPeriod: string; periodLocked: boolean;
  serviceName: string; unit: string | null; quantity: number; performedAt: string | null; areaName: string | null; evidence: Evidence[];
  mark: BillingMark | null; markNote: string | null; markedAt: string | null;
};
export type BillingStatement = {
  id: string; contractCode: string; billingPeriod: string; totalAmount: number; status: string; createdAt: string;
  followUp: 'complete' | 'approval' | 'revision' | 'replacement' | null;
};
export type BillingDossier = {
  customerId: string; code: string; name: string; suspendedAt: string; reason: string | null; followUpPlan: string | null;
  plan: BillingPlanItem[]; beforeSuspension: BillingLine[]; afterSuspension: BillingLine[]; statements: BillingStatement[];
};

const path = (code: string) => `/customers/${encodeURIComponent(code)}/billing-dossier`;

export const billingDossierApi = {
  customers: (signal?: AbortSignal) => apiRequest<SuspendedCustomer[]>('/billing-dossiers', { signal }),
  get: (code: string, signal?: AbortSignal) => apiRequest<BillingDossier>(path(code), { signal }),
  mark: (code: string, line: string, mark: BillingMark, note: string) =>
    apiRequest<void>(`${path(code)}/lines/${line}`, { method: 'PUT', body: JSON.stringify({ mark, note }) }),
};
