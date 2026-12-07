import type { RoleCode } from '@/constants/roles';

/** Pháp chế và Ban Giám đốc xem khách hàng của hợp đồng ở chế độ chỉ đọc, không vào phân hệ Khách hàng. */
export const readsCustomerSummary = (roles: RoleCode[] = []) =>
  roles.some((role) => ['NV_PC', 'TP_PC', 'GD', 'TGD'].includes(role));
