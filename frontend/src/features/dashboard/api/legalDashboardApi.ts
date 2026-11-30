import type { ApprovalDecision, ContractStatus } from '@/features/contracts/types/contract';
import { apiRequest } from '@/lib/http/client';
import type { WorkTask, WorkWaiting } from '../types/workQueue';

export type LegalPendingDocument = {
  id: string;
  code: string;
  customer: string;
  documentType: string;
  value: number;
  reviewing: boolean;
  assignedAt: string;
};

export type LegalDashboard = {
  generatedAt: string;
  counts: { pendingAssign: number; pendingAccept: number; reviewing: number; reviewedThisMonth: number; approvedThisMonth: number; negativeThisMonth: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  pendingDocuments: LegalPendingDocument[];
  conclusions: { code: string; decision: 'Approve' | 'RequestRevision' | 'Reject'; comment: string | null; at: string }[];
};

export type LegalConclusionHistoryItem = {
  code: string;
  documentType: 'contract' | 'appendix';
  title: string;
  customerName: string;
  value: number;
  status: ContractStatus;
  decision: ApprovalDecision;
  comment: string | null;
  decidedAt: string;
  roundNo: number;
  stepOrder: number;
  stepCount: number;
  submittedAt: string;
  submittedByName: string | null;
  startDate: string | null;
  endDate: string | null;
  areas: string[];
  /** Hợp đồng vẫn đang bị yêu cầu chỉnh sửa hoặc bị từ chối bởi kết luận này. */
  stillOpen: boolean;
};

export const legalDashboardApi = {
  get: (signal?: AbortSignal) => apiRequest<LegalDashboard>('/dashboard/legal', { signal }),
  conclusions: (signal?: AbortSignal) => apiRequest<LegalConclusionHistoryItem[]>('/dashboard/legal/conclusions', { signal }),
};
