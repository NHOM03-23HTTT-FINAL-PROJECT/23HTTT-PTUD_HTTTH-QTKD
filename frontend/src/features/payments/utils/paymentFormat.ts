import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import type { PaymentStatus, PaymentVolumeStatus } from '../types/payment';

export const PAYMENT_STATUS: Record<PaymentStatus, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Nháp', tone: 'neutral' },
  Calculated: { label: 'Đã tính tiền', tone: 'info' },
  Reconciled: { label: 'Đã đối soát', tone: 'info' },
  Submitted: { label: 'Trình duyệt', tone: 'warning' },
  Approved: { label: 'Đã duyệt', tone: 'success' },
  Signing: { label: 'Đang ký', tone: 'warning' },
  Signed: { label: 'Ký hoàn tất', tone: 'success' },
  Issued: { label: 'Phát hành', tone: 'success' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Revision: { label: 'Yêu cầu sửa', tone: 'warning' },
  Cancelled: { label: 'Đã hủy', tone: 'danger' },
};

export const VOLUME_STATUS: Record<PaymentVolumeStatus, { label: string; tone: BadgeTone }> = {
  Pending: { label: 'Chờ xác nhận', tone: 'warning' },
  Confirmed: { label: 'Đã xác nhận', tone: 'success' },
  Discrepancy: { label: 'Có sai lệch', tone: 'danger' },
  Stale: { label: 'Không còn hiệu lực', tone: 'neutral' },
};

/** Thứ tự trạng thái trên thanh tiến trình của bảng thanh toán. */
export const PAYMENT_STEPS: PaymentStatus[] = ['Draft', 'Calculated', 'Reconciled', 'Submitted', 'Approved', 'Signing', 'Signed', 'Issued'];

const money = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
const quantity = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });

export const formatMoney = (value: number) => money.format(value);
export const formatQuantity = (value: number) => quantity.format(value);

const messages: Record<string, string> = {
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  NOT_FOUND: 'Không tìm thấy bảng thanh toán hoặc hợp đồng trong phạm vi của bạn.',
  NETWORK: 'Không tải được dữ liệu sản lượng hoặc bảng giá. Vui lòng thử lại.',
  PAYMENT_DUPLICATE: 'Vừa có bảng thanh toán được tạo cho cùng hợp đồng và kỳ. Vui lòng kiểm tra lại dữ liệu.',
  PAYMENT_SOURCE_CHANGED: 'Hợp đồng, bảng giá hoặc sản lượng đã thay đổi. Vui lòng kiểm tra lại dữ liệu.',
  PAYMENT_NOT_DRAFT: 'Bảng thanh toán không còn ở trạng thái Nháp. Vui lòng tải lại.',
};

/** Ưu tiên thông báo nghiệp vụ do BE trả về; mã chưa biết dùng câu chung. */
export function paymentError(error: unknown) {
  if (!(error instanceof ApiError)) return 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
  const message = error.details.message;
  return typeof message === 'string' && message ? message : messages[error.code] ?? 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}
