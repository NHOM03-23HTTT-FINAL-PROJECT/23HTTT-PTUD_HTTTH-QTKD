import { auditLogApi } from '@/features/audit-logs/api/auditLogApi';
import { EMPTY_AUDIT_FILTERS } from '@/features/audit-logs/types/auditLog';
import { apiRequest } from '@/lib/http/client';

/** GET /users (quyền users.manage): AuthUser của BE, Roles là mã vai trò FE (NV_KD, TP_PC…), Department là mã phòng ban. */
export type AdminUser = {
  id: string;
  username: string;
  email: string;
  fullName: string;
  department: string;
  roles: string[];
  status: 'Active' | 'TemporarilyLocked' | 'Disabled' | string;
};

/** GET /departments (quyền users.manage). */
export type AdminDepartment = {
  departmentId: string;
  departmentName: string;
  code: string;
  managerId: string | null;
};

export type FailedNotification = { id: string; content: string; recipient: string; recordType: string; createdAt: string };

/** Mã hiển thị ngắn; bảng thông báo chưa có mã riêng. */
export const notificationCode = (id: string) => `TB-${id.slice(0, 6).toUpperCase()}`;

/** Dữ liệu trang làm việc của Quản trị hệ thống, đọc trực tiếp từ BE. */
export const adminDashboardApi = {
  users: (signal?: AbortSignal) => apiRequest<AdminUser[]>('/users', { signal }),
  departments: (signal?: AbortSignal) => apiRequest<AdminDepartment[]>('/departments', { signal }),
  failedNotifications: (signal?: AbortSignal) => apiRequest<FailedNotification[]>('/dashboard/admin/failed-notifications', { signal }),
  /** Lưu ý: mỗi lần tra cứu nhật ký được BE ghi lại (UC-CHUNG-06). */
  recentAudit: (signal?: AbortSignal) => auditLogApi.search({ ...EMPTY_AUDIT_FILTERS, pageSize: 5 }, signal),
};
