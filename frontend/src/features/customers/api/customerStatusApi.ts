import { ApiError, apiRequest } from '@/lib/http/client';
import { StatusChangeError } from '../types/customerStatus';
import type {
  ReactivateCustomerRequest,
  ReactivationContext,
  StatusChangeResult,
  SuspendCustomerRequest,
  SuspensionReview,
} from '../types/customerStatus';

function statusError(error: unknown): never {
  if (error instanceof ApiError) {
    if (error.status === 401) throw new StatusChangeError('SESSION_ENDED');
    if (error.status === 403) throw new StatusChangeError('FORBIDDEN');
    if (error.status === 404) throw new StatusChangeError('NOT_FOUND');
    if (error.code === 'REVIEW_INCOMPLETE') throw new StatusChangeError('REVIEW_INCOMPLETE');
    if (error.code === 'REVIEW_CHANGED') throw new StatusChangeError('REVIEW_CHANGED');
    if (error.code === 'PLAN_INCOMPLETE') throw new StatusChangeError('PLAN_INCOMPLETE');
    if (error.code === 'NOTIFICATION_CONFIGURATION_INVALID' || error.code === 'NOTIFICATION_RECIPIENTS_UNAVAILABLE')
      throw new StatusChangeError('NOTIFICATION_UNAVAILABLE');
    if (error.code === 'ALREADY_IN_STATUS') throw new StatusChangeError('ALREADY_IN_STATUS');
    if (error.code === 'CONDITIONS_NOT_MET') throw new StatusChangeError('CONDITIONS_NOT_MET');
    if (error.status === 409) throw new StatusChangeError('CONFLICT');
    if (error.status === 400) throw new StatusChangeError('VALIDATION');
    if (error.status >= 500) throw new StatusChangeError('SAVE_FAILED');
    throw new StatusChangeError('LOAD_FAILED');
  }
  throw error;
}

/*
 * Server permissions and review data drive both status actions. Browser actor IDs are stripped;
 * a failed API call is reported, never replaced by sample data.
 */
export const customerStatusApi = {
  getSuspensionReasonGroups() {
    // Labels for existing suspension history; these are not business confirmations.
    return [
      { code: 'CONG_NO', label: 'Công nợ quá hạn' },
      { code: 'VI_PHAM_HD', label: 'Vi phạm điều khoản hợp đồng' },
      { code: 'TRANH_CHAP', label: 'Tranh chấp đang giải quyết' },
      { code: 'VAN_HANH', label: 'Vấn đề vận hành, an toàn' },
      { code: 'DE_NGHI_KH', label: 'Theo đề nghị của khách hàng' },
      { code: 'KHAC', label: 'Lý do khác' },
    ];
  },

  /** UC-CUS-03 bước 2: rà soát hồ sơ, công việc bị ảnh hưởng. */
  async getSuspensionReview(code: string, _retry = false): Promise<SuspensionReview> {
    try { return await apiRequest(`/customers/${encodeURIComponent(code)}/suspension-review`); } catch (error) { statusError(error); }
  },

  async suspend(request: SuspendCustomerRequest): Promise<StatusChangeResult> {
    const { userId: _userId, signedInAt: _signedInAt, idempotencyKey, code, ...body } = request;
    try { return await apiRequest(`/customers/${encodeURIComponent(code)}/suspend`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: JSON.stringify(body) }); } catch (error) { statusError(error); }
  },

  /** UC-CUS-04: thông tin tạm ngưng hiện hành và điều kiện kích hoạt lại. */
  async getReactivationContext(code: string, _retry = false): Promise<ReactivationContext> {
    try { return await apiRequest(`/customers/${encodeURIComponent(code)}/reactivation-context`); } catch (error) { statusError(error); }
  },

  async reactivate(request: ReactivateCustomerRequest): Promise<StatusChangeResult> {
    const { userId: _userId, signedInAt: _signedInAt, idempotencyKey, code, ...body } = request;
    try { return await apiRequest(`/customers/${encodeURIComponent(code)}/reactivate`, { method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: JSON.stringify(body) }); } catch (error) { statusError(error); }
  },
};
