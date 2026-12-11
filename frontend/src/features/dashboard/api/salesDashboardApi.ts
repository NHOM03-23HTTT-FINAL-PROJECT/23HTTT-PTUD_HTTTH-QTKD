import { apiRequest } from '@/lib/http/client';
import type { WorkTask, WorkWaiting } from '../types/workQueue';

export type SalesProgressState = 'done' | 'reviewing' | 'pending-accept' | 'unassigned' | 'waiting';

export type SalesDashboard = {
  generatedAt: string;
  counts: { expiring: number; needsRevision: number; priceTasks: number; inReview: number; draft: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  contracts: { code: string; title: string; customer: string; value: number; status: string; updatedAt: string }[];
  progress: { code: string; customer: string; steps: { label: string; state: SalesProgressState; person: string | null; at: string | null }[] } | null;
};

export type SalesManagerDashboard = {
  generatedAt: string;
  counts: { pendingAccept: number; reviewing: number; priceReview: number; laterStep: number; suspendedCustomers: number; expiring: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  contractsByStatus: { status: string; count: number }[];
  suspendedCustomers: { code: string; name: string; reason: string | null; at: string | null }[];
};

export const salesDashboardApi = {
  get: (signal?: AbortSignal) => apiRequest<SalesDashboard>('/dashboard/sales-staff', { signal }),
  getManager: (signal?: AbortSignal) => apiRequest<SalesManagerDashboard>('/dashboard/sales-manager', { signal }),
};
