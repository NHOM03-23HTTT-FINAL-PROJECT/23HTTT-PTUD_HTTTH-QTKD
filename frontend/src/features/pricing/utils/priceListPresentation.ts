import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { documentErrorMessage } from '@/features/contracts/utils/documentPresentation';
import type { ConfirmationState, PriceListDraft } from '../types/priceList';

export const PRICE_LIST_STATUS_BADGE: Record<string, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Dự thảo', tone: 'neutral' },
  Submitted: { label: 'Chờ duyệt', tone: 'warning' },
  UnderReview: { label: 'Chờ duyệt', tone: 'warning' },
  RevisionRequested: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Approved: { label: 'Đã duyệt', tone: 'info' },
  Effective: { label: 'Đang áp dụng', tone: 'success' },
  Superseded: { label: 'Bị thay thế', tone: 'neutral' },
  Expired: { label: 'Hết hiệu lực', tone: 'neutral' },
  Cancelled: { label: 'Đã hủy', tone: 'neutral' },
};

export const EMPTY_PRICE_LIST_DRAFT: PriceListDraft = { effectiveFrom: '', effectiveTo: '', lines: [] };

const ERRORS: Record<string, string> = {
  CUSTOMER_SUSPENDED: 'Khách hàng đang bị tạm ngưng nên chưa lập được bảng giá.',
  CONTRACT_STATUS: 'Trạng thái hợp đồng hiện tại chưa cho phép thao tác này.',
  PRICE_LIST_STATUS: 'Bảng giá không còn ở trạng thái cho phép gửi hoặc ghi nhận phản hồi. Tải lại trang để xem trạng thái hiện tại.',
  PRICE_LIST_CHANGED: 'Nội dung bảng giá vừa được thay đổi. Tải lại trang rồi thực hiện lại.',
  CONTACTS_UNAVAILABLE: 'Chưa đọc được danh sách người nhận. Hãy cập nhật lại danh sách.',
  PRICE_RESELECT_CONTACT: 'Người nhận đã rời danh sách hoặc đổi địa chỉ email. Chọn lại người liên hệ hiện hành để gửi bản nháp này.',
  HANDOVER_DOWNLOAD_REQUIRED: 'Tải lại đúng phiên bản Word để xác nhận trao file.',
  IDEMPOTENCY_KEY_REUSED: 'Lần trao này đã được ghi nhận với thông tin khác. Kiểm tra lịch sử gửi.',
  FILE_UNAVAILABLE: 'Chưa tải được file Word. Hãy tải lại trước khi trao cho khách hàng.',
  MAIL_FAILED: 'Máy chủ email không gửi được thư. Kiểm tra địa chỉ người nhận và cấu hình SMTP rồi thử lại; lần gửi chưa được ghi nhận.',
  MAIL_NOT_CONFIGURED: 'Chưa cấu hình gửi email (SMTP) trên máy chủ nên chưa gửi được.',
  NOT_SENT: 'Chưa gửi nội dung bảng giá hiện tại cho khách hàng nên chưa ghi nhận được phản hồi.',
  DOCUMENT_REQUIRED: 'Cần đính kèm tài liệu xác nhận trước khi lưu phản hồi.',
  PRICE_LIST_PENDING_APPROVAL: 'Bảng giá đang chờ duyệt nên không sửa được. Rút hồ sơ trình duyệt hoặc chờ kết quả duyệt.',
  PRICE_LIST_DECIDED: 'Bảng giá đã duyệt hoặc đang áp dụng nên không sửa được. Tạo phiên bản mới để thay đổi giá.',
  PRICE_LIST_CLOSED: 'Bảng giá đã bị thay thế, hết hiệu lực hoặc đã hủy nên không sửa được. Lập bảng giá mới cho giai đoạn tiếp theo.',
  NO_CHANGES: 'Không có nội dung cần cập nhật.',
  FORBIDDEN: 'Chỉ người phụ trách bảng giá được thực hiện thao tác này.',
  USE_NEW_VERSION: 'Thời gian hiệu lực trùng với bảng giá đã duyệt hoặc đang áp dụng cùng phạm vi.',
};

export function priceListErrorMessage(error: unknown): string {
  return error instanceof ApiError && ERRORS[error.code] ? ERRORS[error.code] : documentErrorMessage(error);
}

const LOOKUP_ERRORS: Record<string, string> = {
  PRICE_LOOKUP_SCOPE_REQUIRED: 'Hãy nhập mã khách hàng hoặc mã hợp đồng và ngày cần tra.',
  PRICE_LOOKUP_PERIOD_TOO_LONG: 'Khoảng thời gian tra cứu tối đa là 367 ngày.',
  INVALID_PRICE_LOOKUP_FILTER: 'Hãy kiểm tra lại điều kiện tra cứu và thứ tự các ngày.',
};

export function priceLookupError(error: unknown): string {
  return error instanceof ApiError && LOOKUP_ERRORS[error.code] ? LOOKUP_ERRORS[error.code] : documentErrorMessage(error);
}

/** Lỗi theo trường: ngày, "lines" (phạm vi) hoặc "lines[i]" (dòng giá). */
export function priceListFieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || typeof error.details.fieldErrors !== 'object' || !error.details.fieldErrors) return {};
  return Object.fromEntries(
    Object.entries(error.details.fieldErrors as Record<string, unknown>).filter((e): e is [string, string] => typeof e[1] === 'string'),
  );
}

export type PriceConflict = { priceListCode: string; status: string; service: string; area: string | null; from: string; to: string };

export function priceConflicts(error: unknown): PriceConflict[] {
  return error instanceof ApiError && error.code === 'PRICE_OVERLAP' && Array.isArray(error.details.conflicts)
    ? (error.details.conflicts as PriceConflict[])
    : [];
}

/** Khoảng ngày giao nhau giữa bảng giá đang lập và bảng giá đã có. */
export function overlapRange(conflict: PriceConflict, from: string, to: string): [string, string] {
  return [from > conflict.from ? from : conflict.from, to < conflict.to ? to : conflict.to];
}

export const statusLabel = (status: string): string => PRICE_LIST_STATUS_BADGE[status]?.label ?? status;

export const CONFIRMATION_BADGE: Record<ConfirmationState, { label: string; tone: BadgeTone }> = {
  NotSent: { label: 'Chưa gửi', tone: 'neutral' },
  Pending: { label: 'Chờ khách hàng phản hồi', tone: 'warning' },
  Agreed: { label: 'Khách hàng đã đồng ý', tone: 'success' },
  Disagreed: { label: 'Không đồng ý', tone: 'danger' },
  NeedsResend: { label: 'Cần gửi lại', tone: 'warning' },
};

const CANCELLED_CONFIRMATION: Record<ConfirmationState, string> = {
  NotSent: 'Chưa gửi trước khi hủy',
  Pending: 'Chưa phản hồi trước khi hủy',
  Agreed: 'Đã đồng ý trước khi hủy',
  Disagreed: 'Không đồng ý trước khi hủy',
  NeedsResend: 'Chưa gửi lại trước khi hủy',
};

export function confirmationBadge(state: ConfirmationState, status: string): { label: string; tone: BadgeTone } {
  return status === 'Cancelled' ? { label: CANCELLED_CONFIRMATION[state], tone: 'neutral' } : CONFIRMATION_BADGE[state];
}

/** Only these statuses can still be sent to the customer and submitted. */
export const isOpenPriceList = (status: string): boolean => ['Draft', 'RevisionRequested', 'Rejected'].includes(status);

export const CHANNEL_LABEL: Record<string, string> = { Email: 'Email', ExportFile: 'Export file' };
