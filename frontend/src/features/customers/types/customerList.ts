import type { SessionCheck } from '@/features/auth/types/auth';
import type { CustomerStatus } from './customer';

export type CustomerStatusFilter = CustomerStatus | 'all';

export type CustomerSort = 'updated-desc' | 'name-asc' | 'code-asc' | 'updated-asc' | 'name-desc' | 'code-desc' | 'taxCode-asc' | 'taxCode-desc' | 'status-asc' | 'status-desc';

export const CUSTOMER_PAGE_SIZE = 10;

/** Điều kiện tra cứu của UC-CUS-05; giữ trên URL để quay lại từ hồ sơ vẫn còn (A5.2). */
export type CustomerSearchQuery = {
  keyword: string;
  status: CustomerStatusFilter;
  sort: CustomerSort;
  page: number;
  size: number;
};

export type CustomerSearchRequest = CustomerSearchQuery & {
  userId: string;
  signedInAt: string;
  /** Lần thử lại sau lỗi tải dữ liệu (05.4). */
  retry: boolean;
};

export type CustomerListItem = {
  code: string;
  name: string;
  address: string;
  taxCode: string;
  status: CustomerStatus;
  updatedAt: string | null;
};

export type CustomerSearchResult = {
  items: CustomerListItem[];
  /** Tổng số trong phạm vi quyền của người tra cứu; không đếm bản ghi ngoài quyền (A1). */
  total: number;
  page: number;
  size: number;
};

/** UC-CHUNG-07 A2: quyết định tạm ngưng / kích hoạt lại gần nhất trong phạm vi quyền, đã kèm tên khách hàng. */
export type CustomerStatusDecisionItem = {
  customerCode: string;
  customerName: string;
  type: 'Suspend' | 'Reactivate';
  reason: string;
  by: string;
  at: string;
};

export type CustomerSearchErrorCode = 'INVALID_QUERY' | 'LOAD_FAILED' | 'FORBIDDEN' | 'SESSION_ENDED';

export class CustomerSearchError extends Error {
  readonly code: CustomerSearchErrorCode;
  /** Mã lỗi hiển thị cho người dùng khi báo hỗ trợ, ví dụ "CUS-LIST-503". */
  readonly reference?: string;
  readonly sessionStatus?: Exclude<SessionCheck['status'], 'active'>;

  constructor(code: CustomerSearchErrorCode, extra: Pick<CustomerSearchError, 'reference' | 'sessionStatus'> = {}) {
    super(code);
    this.name = 'CustomerSearchError';
    this.code = code;
    this.reference = extra.reference;
    this.sessionStatus = extra.sessionStatus;
  }
}
