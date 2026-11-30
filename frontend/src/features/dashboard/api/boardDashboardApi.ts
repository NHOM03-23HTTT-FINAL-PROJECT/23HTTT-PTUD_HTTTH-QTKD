import { apiRequest } from '@/lib/http/client';
import type { WorkTask, WorkWaiting } from '../types/workQueue';
import type { SalesDashboard } from './salesDashboardApi';

export type BoardDecision = 'Approve' | 'RequestRevision' | 'Reject';

export type BoardPendingContract = {
  id: string;
  code: string;
  customer: string;
  value: number;
  legalDecision: BoardDecision | null;
  legalNote: string | null;
  reviewing: boolean;
};

export type BoardDashboard = {
  generatedAt: string;
  counts: { pendingAssign: number; toSign: number; pendingAccept: number; reviewing: number; approvedThisMonth: number; negativeThisMonth: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  pendingContracts: BoardPendingContract[];
  results: { code: string; customer: string; decision: BoardDecision; comment: string | null; at: string }[];
  progress: SalesDashboard['progress'];
  unassigned: BoardUnassigned[];
  overview: { group: 'Contract' | 'PriceList' | 'Payment'; key: string; count: number }[];
};

export type BoardUnassigned = {
  id: string;
  code: string;
  customer: string;
  recordType: string;
  recordLabel: string;
  value: number;
  since: string;
};

export type BoardResultHistoryItem = {
  recordType: 'Contract' | 'Appendix' | 'TerminationDocument' | 'PriceList' | 'PaymentStatement';
  recordLabel: string;
  code: string;
  recordCode: string;
  title: string;
  customer: string;
  status: string;
  decision: BoardDecision;
  comment: string | null;
  decidedAt: string;
  roundNo: number;
  /** Hồ sơ vẫn đang bị yêu cầu chỉnh sửa hoặc bị từ chối bởi quyết định này. */
  stillOpen: boolean;
};

export const boardDashboardApi = {
  get: (signal?: AbortSignal) => apiRequest<BoardDashboard>('/dashboard/board', { signal }),
  results: (signal?: AbortSignal) => apiRequest<BoardResultHistoryItem[]>('/dashboard/board/results', { signal }),
};
