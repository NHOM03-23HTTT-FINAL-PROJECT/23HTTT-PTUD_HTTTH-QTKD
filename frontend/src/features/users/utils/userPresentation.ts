import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { DEPARTMENTS, ROLES, type DepartmentCode, type RoleCode } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';

export const USER_STATUS_BADGE: Record<string, { label: string; tone: BadgeTone }> = {
  Active: { label: 'Đang hoạt động', tone: 'success' },
  TemporarilyLocked: { label: 'Tạm khóa', tone: 'danger' },
  Disabled: { label: 'Vô hiệu hóa', tone: 'neutral' },
};

export const departmentName = (code: string) => DEPARTMENTS[code as DepartmentCode]?.name ?? code;

export const roleName = (code: string | undefined) => (code ? ROLES[code as RoleCode]?.name ?? code : '—');

export function usersPath(status?: string, keyword?: string): string {
  const params = new URLSearchParams();
  if (status) params.set('trang-thai', status);
  if (keyword) params.set('q', keyword);
  const query = params.toString();
  return query ? `${ROUTES.users}?${query}` : ROUTES.users;
}
