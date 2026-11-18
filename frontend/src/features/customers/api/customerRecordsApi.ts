import { ApiError, apiRequest } from '@/lib/http/client';
import { CustomerRecordsError } from '../types/customerRecords';
import type { CustomerRecordGroup, CustomerRecordsByGroup, ReportDiscrepancyRequest } from '../types/customerRecords';

/*
 * Lớp API hồ sơ liên quan của khách hàng (UC-CUS-06). Mỗi nhóm tải riêng để lỗi một nhóm không chặn các nhóm khác.
 * Nguồn chưa có (bảng giá, bảng thanh toán) được báo rõ là chưa sẵn sàng, không thay bằng dữ liệu mẫu.
 */
export const customerRecordsApi = {
  async getGroup<G extends CustomerRecordGroup>(
    _user: { id: string; signedInAt: string },
    code: string,
    group: G,
    _retry = false,
  ): Promise<CustomerRecordsByGroup[G]> {
    try { return await apiRequest(`/customers/${encodeURIComponent(code)}/records/${group}`); }
    catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 401) throw new CustomerRecordsError('SESSION_ENDED');
        if (error.status === 403) throw new CustomerRecordsError('FORBIDDEN');
        if (error.status === 404) throw new CustomerRecordsError('NOT_FOUND');
        if (error.code === 'SOURCE_UNAVAILABLE') throw new CustomerRecordsError('SOURCE_UNAVAILABLE');
        throw new CustomerRecordsError('LOAD_FAILED');
      }
      throw error;
    }
  },

  /** Bảng thanh toán chưa có phân hệ ở BE: chưa gửi được báo sai lệch. */
  async reportDiscrepancy(_request: ReportDiscrepancyRequest): Promise<{ reportedAt: string }> {
    throw new CustomerRecordsError('LOAD_FAILED');
  },
};
