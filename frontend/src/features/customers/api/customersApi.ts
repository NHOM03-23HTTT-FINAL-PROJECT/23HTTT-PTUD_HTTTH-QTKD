import { ApiError, apiRequest } from '@/lib/http/client';
import { CustomerSearchError } from '../types/customerList';
import { CreateCustomerError, UpdateCustomerError, type CustomerConflict } from '../types/customer';
import type { CustomerCatalogs } from '../components/customerFormat';
import type { CustomerSearchRequest, CustomerSearchResult, CustomerStatusDecisionItem } from '../types/customerList';
import type {
  CreateCustomerRequest,
  CreateCustomerResult,
  Customer,
  DuplicateCustomer,
  UpdateCustomerRequest,
  UpdateCustomerResult,
} from '../types/customer';

/* Uses the shared authenticated HTTP client; a failed request is reported, never replaced by sample data. */
export const customersApi = {
  /** UC-CUS-01: tạo hồ sơ khách hàng. */
  async create(request: CreateCustomerRequest): Promise<CreateCustomerResult> {
    try {
      return await apiRequest('/customers', { method: 'POST', headers: { 'Idempotency-Key': request.idempotencyKey }, body: JSON.stringify({ draft: request.draft, draftCode: request.saved?.code, draftVersion: request.saved?.version }) });
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.code === 'DUPLICATE_TAX_CODE') {
          const detail = error.detail as { existing?: DuplicateCustomer | null } | undefined;
          throw new CreateCustomerError('DUPLICATE_TAX_CODE', {
            existing: { ...detail?.existing, taxCode: request.draft.taxCode.trim() },
          });
        }
        if (error.code === 'IDEMPOTENCY_KEY_REUSED') throw new CreateCustomerError('IDEMPOTENCY_KEY_REUSED');
        if (error.status === 401) throw new CreateCustomerError('SESSION_ENDED');
        if (error.status === 403) throw new CreateCustomerError('FORBIDDEN');
        if (error.status === 400) throw new CreateCustomerError('VALIDATION');
        throw new CreateCustomerError('SAVE_FAILED');
      }
      throw error;
    }
  },

  /** UC-CUS-02: cập nhật thông tin khách hàng trên đúng phiên bản đang sửa. */
  async update(request: UpdateCustomerRequest): Promise<UpdateCustomerResult> {
    try {
      return await apiRequest(`/customers/${encodeURIComponent(request.code)}`, { method: 'PATCH', headers: { 'Idempotency-Key': request.idempotencyKey }, body: JSON.stringify({ baseVersion: request.baseVersion, draft: request.draft, reason: request.reason }) });
    } catch (error) {
      if (error instanceof ApiError) {
        const detail = error.detail as { latest?: Customer } | undefined;
        if (error.code === 'CONFLICT' && detail?.latest) {
          const last = detail.latest.history.at(-1);
          const conflict: CustomerConflict = { latest: detail.latest, updatedBy: last?.by ?? 'Không rõ', updatedAt: last?.at ?? detail.latest.createdAt ?? '' };
          throw new UpdateCustomerError('CONFLICT', { conflict });
        }
        if (error.status === 401) throw new UpdateCustomerError('SESSION_ENDED');
        if (error.status === 403) throw new UpdateCustomerError('FORBIDDEN');
        if (error.status === 404) throw new UpdateCustomerError('NOT_FOUND');
        if (error.code === 'IDEMPOTENCY_KEY_REUSED') throw new UpdateCustomerError('IDEMPOTENCY_KEY_REUSED');
        if (error.code === 'NO_CHANGES') throw new UpdateCustomerError('NO_CHANGES');
        if (error.code === 'IMMUTABLE_FIELD') throw new UpdateCustomerError('IMMUTABLE_FIELD');
        if (error.status === 400) throw new UpdateCustomerError('VALIDATION');
        throw new UpdateCustomerError('SAVE_FAILED');
      }
      throw error;
    }
  },

  /** UC-CUS-05: tra cứu khách hàng trong phạm vi quyền. */
  async search(request: CustomerSearchRequest): Promise<CustomerSearchResult> {
    const query = new URLSearchParams({ keyword: request.keyword, status: request.status, sort: request.sort, page: String(request.page), size: String(request.size) });
    try { return await apiRequest(`/customers?${query}`); }
    catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 401) throw new CustomerSearchError('SESSION_ENDED');
        if (error.status === 403) throw new CustomerSearchError('FORBIDDEN');
        if (error.status === 400) throw new CustomerSearchError('INVALID_QUERY');
        throw new CustomerSearchError('LOAD_FAILED');
      }
      throw error;
    }
  },

  /** UC-CHUNG-07 A2: một lần gọi, tối đa `size` quyết định gần nhất; không tải từng hồ sơ khách hàng. */
  async recentStatusDecisions(request: { userId: string; signedInAt: string; size: number }): Promise<CustomerStatusDecisionItem[]> {
    try {
      const result = await apiRequest<{ items: CustomerStatusDecisionItem[] }>(`/customers/status-decisions?size=${request.size}`);
      return result.items;
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 401) throw new CustomerSearchError('SESSION_ENDED');
        if (error.status === 403) throw new CustomerSearchError('FORBIDDEN');
        throw new CustomerSearchError('LOAD_FAILED');
      }
      throw error;
    }
  },

  async getCustomer(code: string): Promise<Customer | undefined> {
    try { return await apiRequest<Customer>(`/customers/${encodeURIComponent(code)}`); }
    catch (error) {
      if (error instanceof ApiError && (error.status === 403 || error.status === 404)) return undefined;
      throw error;
    }
  },

  /** Danh mục nhóm khách hàng và nhóm dịch vụ cho biểu mẫu. */
  async getFormOptions() {
    return apiRequest<CustomerCatalogs>('/customers/form-options');
  },
};
