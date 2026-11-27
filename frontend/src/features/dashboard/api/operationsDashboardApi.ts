import { apiRequest } from '@/lib/http/client';
import type { WorkTask, WorkWaiting } from '../types/workQueue';

export type OperationsStaffDashboard = {
  generatedAt: string;
  counts: { areas: number; activeAreas: number; openPeriods: number; incompleteAreas: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  outputs: { areaCode: string; areaName: string; billingPeriod: string; status: string; quantity: number; unit: string }[];
};

export type OperationsManagerDashboard = {
  generatedAt: string;
  counts: { unassignedAreas: number; pendingLock: number; suspendedAreas: number };
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  workload: { name: string; areas: number; openPeriods: number }[];
};

export const operationsDashboardApi = {
  getStaff: (signal?: AbortSignal) => apiRequest<OperationsStaffDashboard>('/dashboard/operations-staff', { signal }),
  getManager: (signal?: AbortSignal) => apiRequest<OperationsManagerDashboard>('/dashboard/operations-manager', { signal }),
};
