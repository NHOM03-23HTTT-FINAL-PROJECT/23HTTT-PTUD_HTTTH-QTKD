import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '../api/contractHttp';
import type { AdjustmentType, DocumentStatus } from '../types/appendix';
import type { SigningStatus } from '../types/signing';
import { CONTRACT_STATUS_BADGE } from './contractStatus';

export const ADJUSTMENT_LABELS: Record<AdjustmentType, string> = { extension: 'Gia hạn hợp đồng', services: 'Điều chỉnh dịch vụ và khu vực', terms: 'Điều chỉnh điều khoản', other: 'Khác' };
export function documentBadge(status: string): { label: string; tone: BadgeTone } {
  const key = status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase() as DocumentStatus;
  return CONTRACT_STATUS_BADGE[key] ?? { label: 'Chưa xác định', tone: 'neutral' };
}
export const SIGNING_BADGES: Record<SigningStatus, { label: string; tone: BadgeTone }> = {
  PendingSend: { label: 'Chờ gửi ký', tone: 'warning' }, Signing: { label: 'Đang ký', tone: 'info' },
  Succeeded: { label: 'Ký thành công', tone: 'success' }, Failed: { label: 'Ký thất bại', tone: 'danger' }, Cancelled: { label: 'Hủy ký', tone: 'neutral' },
  Declined: { label: 'Từ chối ký', tone: 'danger' },
};
const ERRORS: Record<string, string> = {
  CONTRACT_EXIT_EFFECTIVE_DATE_PASSED: 'Ngày hiệu lực dự kiến của văn bản hủy/chấm dứt đã qua. Không thể ký hồi tố; cần thống nhất lại ngày hiệu lực và trình duyệt lại văn bản.',
  NOT_OWNER: 'Chỉ người phụ trách hồ sơ mới được thực hiện thao tác này.', FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  NOT_FOUND: 'Hồ sơ không tồn tại hoặc không thuộc phạm vi được xem.', CONFLICT: 'Hồ sơ đã thay đổi. Hãy tải lại dữ liệu mới nhất trước khi tiếp tục.',
  STATUS: 'Trạng thái hồ sơ không còn cho phép thao tác này.', PARENT_STATUS: 'Trạng thái hợp đồng gốc không cho phép xử lý phụ lục.',
  CONTRACT_LIFECYCLE_ENDED: 'Hợp đồng đã kết thúc hiệu lực. Không thể tiếp tục xử lý hồ sơ.', APPENDIX_LIFECYCLE_ENDED: 'Phụ lục đã hết thời hạn áp dụng.',
  APPENDIX_DETAILS_UNAVAILABLE: 'Phụ lục cũ chưa có đầy đủ thông tin điều chỉnh. Vui lòng liên hệ người phụ trách để bổ sung từ hồ sơ gốc.',
  CANCELLATION_PENDING: 'Hồ sơ đang có đề nghị hủy chờ xử lý.', CONTRACT_EXIT_INELIGIBLE: 'Hợp đồng gốc không còn phù hợp để ký văn bản hủy ngang/chấm dứt (đã bắt đầu hiệu lực hoặc đã kết thúc).', EXTENSION_OVERLAP: 'Khoảng gia hạn trùng với một phụ lục khác, kể cả phụ lục đang nháp.',
  INVALID_EXTENSION: 'Ngày gia hạn chưa hợp lệ. Kiểm tra mốc kết thúc hiện hành, ngày kết thúc mới và thời gian áp dụng.',
  EXTENSION_BASE_CHANGED: 'Mốc gia hạn đã thay đổi. Hãy tải lại hợp đồng và chọn mốc mới nhất.', EXTENSION_BASE_NOT_SIGNED: 'Phụ lục gia hạn trước đó cần được ký trước khi gửi ký phụ lục này.',
  APPENDIX_DATES_OUTSIDE_CONTRACT: 'Thời gian áp dụng phụ lục nằm ngoài thời hạn hợp đồng và phần gia hạn.',
  SERVICE_CHANGE_CONFLICT: 'Thay đổi dịch vụ/khu vực không phù hợp với hợp đồng gốc hoặc phụ lục khác trong thời gian áp dụng.',
  APPENDIX_HAS_DEPENDENTS: 'Có phụ lục khác phụ thuộc vào nội dung này. Chưa thể chỉnh sửa hoặc hủy.', AREA_INACTIVE: 'Khu vực hoặc khu vực cha đã tạm ngưng. Hãy kiểm tra lại lựa chọn.',
  AREA_ALREADY_ASSIGNED: 'Dịch vụ đã được gán khu vực. Hãy tải lại danh sách.', AREA_SERVICE_UNAVAILABLE: 'Khu vực đã chọn không còn cung cấp dịch vụ này.',
  AREA_DUPLICATE: 'Hồ sơ đã có dịch vụ này tại khu vực đã chọn. Hãy chọn khu vực khác.',
  VALIDATION: 'Vui lòng kiểm tra các trường thông tin và bổ sung dữ liệu hợp lệ.', INVALID_FILE: 'Tệp không hợp lệ. Chọn định dạng được hỗ trợ và dung lượng không quá 20 MB.',
  FILE_UNAVAILABLE: 'Không thể tải tệp. Tệp có thể chưa sẵn sàng hoặc đã bị gỡ.', SIGNING_ALREADY_EXISTS: 'Hồ sơ đã có phiên ký. Hãy mở quá trình ký kết để tiếp tục theo dõi.',
  SIGNING_REQUIRES_APPROVED: 'Chỉ hồ sơ đã được phê duyệt mới có thể gửi ký.', SIGNING_CLOSED: 'Phiên ký đã kết thúc và không thể xử lý tiếp.',
  SIGNING_LINK_EXPIRED: 'Liên kết ký đã hết hạn. Vui lòng liên hệ người phụ trách hồ sơ.', SIGNING_NOT_CONFIGURED: 'Chức năng gửi ký chưa được cấu hình. Vui lòng liên hệ quản trị hệ thống.',
  SIGNING_MAIL_NOT_CONFIGURED: 'Chưa cấu hình SMTP gửi email mời ký. Vui lòng cấu hình SMTP rồi gửi lại yêu cầu.',
  APPENDIX_CODE_EXHAUSTED: 'Đã sử dụng hết dải mã phụ lục 6 chữ số. Vui lòng liên hệ quản trị hệ thống.',
  SIGNER_UNAVAILABLE: 'Người ký không còn đủ điều kiện ký. Hãy tải lại và chọn người có thẩm quyền.', VERSION_MISMATCH: 'Phiên bản hồ sơ không còn khớp với nội dung gửi ký.',
  IDEMPOTENCY_CONFLICT: 'Yêu cầu gửi lại không khớp với nội dung trước đó. Hãy kiểm tra hồ sơ trước khi tiếp tục.',
};
export function documentErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    return ERRORS[error.code] ?? (error.status === 403 ? ERRORS.FORBIDDEN : 'Chưa thể hoàn tất thao tác. Dữ liệu đã nhập được giữ lại; vui lòng thử lại.');
  }
  return 'Không thể kết nối tới hệ thống. Vui lòng kiểm tra kết nối và thử lại.';
}
export function documentFieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || !error.details.fieldErrors || typeof error.details.fieldErrors !== 'object') return {};
  return Object.fromEntries(Object.entries(error.details.fieldErrors as Record<string, unknown>).filter((entry): entry is [string, string] => typeof entry[1] === 'string'));
}
