import { apiRequest } from '@/lib/http/client';
import type { AdminUser } from '@/features/dashboard/api/adminDashboardApi';

export type CreateUserInput = { username: string; email: string; fullName: string; departmentId: string; role: string; password: string };
export type ReactivateUserInput = { reason: string; departmentId: string; role: string };

export type UserStatusChange = {
  action: 'USER_CREATED' | 'USER_SUSPENDED' | 'USER_REACTIVATED' | string;
  statusBefore: string | null;
  statusAfter: string | null;
  reason: string | null;
  actorName: string | null;
  at: string;
};

const post = <T>(path: string, body: unknown, headers?: HeadersInit) =>
  apiRequest<T>(path, { method: 'POST', headers, body: JSON.stringify(body) });

export const usersApi = {
  create: (input: CreateUserInput, idempotencyKey: string) => post<AdminUser>('/users', input, { 'Idempotency-Key': idempotencyKey }),
  availability: (input: { username?: string; email?: string }) => post<{ usernameTaken: boolean; emailTaken: boolean }>('/users/availability', input),
  suspend: (id: string, reason: string) => post<AdminUser>(`/users/${id}/suspend`, { reason }),
  reactivate: (id: string, input: ReactivateUserInput) => post<AdminUser>(`/users/${id}/reactivate`, input),
  statusHistory: (id: string, signal?: AbortSignal) => apiRequest<UserStatusChange[]>(`/users/${id}/status-history`, { signal }),
};
