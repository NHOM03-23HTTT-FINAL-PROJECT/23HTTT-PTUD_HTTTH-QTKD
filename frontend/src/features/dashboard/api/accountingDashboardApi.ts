import { apiRequest } from '@/lib/http/client';
import type { WorkTask, WorkWaiting } from '../types/workQueue';
import type { SalesDashboard } from './salesDashboardApi';

export type PaymentStatementRow = {
  id: string;
  contractCode: string;
  customer: string;
  billingPeriod: string;
  total: number;
  status: string;
  signingStatus: string | null;
};

export type AccountingDashboard = {
  generatedAt: string;
  counts: { priceWarnings: number; toCreate: number; needsFix: number; toSign: number; toIssue: number; toAssign: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  statements: PaymentStatementRow[];
  progress: SalesDashboard['progress'];
};

export const accountingDashboardApi = {
  get: (signal?: AbortSignal) => apiRequest<AccountingDashboard>('/dashboard/accounting', { signal }),
};
