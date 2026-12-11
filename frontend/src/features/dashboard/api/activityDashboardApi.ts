import { apiRequest } from '@/lib/http/client';

export type ActivityTotals = {
  activeAccounts: number; accounts: number; logins: number; previousLogins: number;
  failedLogins: number; lockedAccounts: number; operations: number;
};
export type DepartmentActivity = {
  departmentId: string; departmentName: string; accounts: number; activeAccounts: number;
  logins: number; operations: number; failedLogins: number;
};
export type ActiveAccount = {
  userId: string; fullName: string; username: string; departmentName: string; logins: number; operations: number; lastActedAt: string;
};
export type ActivityAlert = {
  type: 'FAILED_LOGINS' | 'OFF_HOURS' | 'HIGH_VOLUME' | 'INACTIVE';
  userId: string; fullName: string; username: string; count: number; days: number | null; ratio: number | null; lockedAt: string | null;
};
export type AdminActivity = {
  from: string; to: string; totals: ActivityTotals; departments: DepartmentActivity[]; topAccounts: ActiveAccount[]; alerts: ActivityAlert[];
};

export const activityDashboardApi = {
  /** fromDate/toDate là ngày YYYY-MM-DD theo giờ Việt Nam. Mỗi lần gọi được BE ghi nhật ký. */
  get: (fromDate: string, toDate: string, departmentId: string, signal?: AbortSignal) => {
    const params = new URLSearchParams({ from: `${fromDate}T00:00:00+07:00`, to: `${toDate}T23:59:59.999+07:00` });
    if (departmentId) params.set('departmentId', departmentId);
    return apiRequest<AdminActivity>(`/dashboard/admin/activity?${params}`, { signal });
  },
};
