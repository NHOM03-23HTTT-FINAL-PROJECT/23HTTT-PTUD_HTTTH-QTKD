import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import type { PaymentStatus, PaymentStepState, PaymentVolumeStatus } from '../types/payment';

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

export const PAYMENT_STEP_BADGE: Record<PaymentStepState, { label: string; tone: BadgeTone }> = {
  WaitingAssignment: { label: 'Chờ phân công', tone: 'warning' },
  InProgress: { label: 'Đang xử lý', tone: 'warning' },
  Approved: { label: 'Đã duyệt', tone: 'success' },
  RevisionRequested: { label: 'Yêu cầu sửa', tone: 'warning' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Skipped: { label: 'Đã hủy bước', tone: 'neutral' },
  NotDue: { label: 'Chưa đến lượt', tone: 'neutral' },
};

export const PAYMENT_DECISION_LABEL: Record<string, { label: string; tone: BadgeTone }> = {
  Approve: { label: 'Đã duyệt', tone: 'success' },
  RequestRevision: { label: 'Yêu cầu sửa', tone: 'warning' },
  Reject: { label: 'Từ chối', tone: 'danger' },
};

export const VOLUME_STATUS: Record<PaymentVolumeStatus, { label: string; tone: BadgeTone }> = {
  Pending: { label: 'Chờ xác nhận', tone: 'warning' },
  Confirmed: { label: 'Đã xác nhận', tone: 'success' },
  Discrepancy: { label: 'Có sai lệch', tone: 'danger' },
  Stale: { label: 'Không còn hiệu lực', tone: 'neutral' },
};

/** Thứ tự trạng thái trên thanh tiến trình của bảng thanh toán. */
export const PAYMENT_STEPS: PaymentStatus[] = ['Draft', 'Calculated', 'Reconciled', 'Submitted', 'Approved', 'Signing', 'Signed', 'Issued'];

const money = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });
const quantity = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });

export const formatMoney = (value: number) => money.format(value);
export const formatQuantity = (value: number) => quantity.format(value);
export const formatTaxRate = (value: number) => `${quantity.format(value)}%`;

const messages: Record<string, string> = {
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  NOT_FOUND: 'Không tìm thấy bảng thanh toán hoặc hợp đồng trong phạm vi của bạn.',
  NETWORK: 'Không tải được dữ liệu sản lượng hoặc bảng giá. Vui lòng thử lại.',
  IDEMPOTENCY_KEY_REQUIRED: 'Thiếu khóa chống gửi lặp (Idempotency-Key). Vui lòng thử lại.',
  IDEMPOTENCY_CONFLICT: 'Khóa chống gửi lặp đã được dùng cho yêu cầu khác.',
  VERSION_MISMATCH: 'Số liệu hoặc phiên bản bảng thanh toán đã thay đổi. Vui lòng tải lại trang.',
  PAYMENT_DUPLICATE: 'Vừa có bảng thanh toán được tạo cho cùng hợp đồng và kỳ. Vui lòng kiểm tra lại dữ liệu.',
  PAYMENT_SOURCE_CHANGED: 'Hợp đồng, bảng giá hoặc sản lượng đã thay đổi. Vui lòng kiểm tra và đối soát lại dữ liệu.',
  PERIOD_UNLOCKED: 'Kỳ sản lượng đang mở khóa để điều chỉnh. Vui lòng chờ kỳ được khóa lại.',
  PAYMENT_NOT_DRAFT: 'Bảng thanh toán không còn ở trạng thái Nháp. Vui lòng tải lại.',
  NOT_STATEMENT_CREATOR: 'Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền trình duyệt (E3.1).',
  PAYMENT_REJECTED_FINAL: 'Bảng thanh toán đã bị từ chối nên kết thúc vĩnh viễn và không được trình lại (APR-04).',
  PAYMENT_ALREADY_SUBMITTED: 'Bảng thanh toán đang có một lượt phê duyệt chưa kết thúc.',
  PAYMENT_INVALID_STATUS: 'Trạng thái bảng thanh toán hiện tại không cho phép thực hiện thao tác này.',
  CHANGE_REQUEST_PENDING: 'Bảng thanh toán đang có yêu cầu chỉnh sửa hoặc yêu cầu hủy chờ Giám đốc duyệt.',
  RECONCILIATION_INCOMPLETE: 'Bảng thanh toán chưa hoàn tất đủ 3 bước đối soát hoặc kết quả đối soát đã hết hiệu lực.',
  HANDOVER_DOWNLOAD_REQUIRED: 'Cần tải file số liệu về trước khi xác nhận đã trao cho khách hàng.',
  PAYMENT_CHANGED: 'Số liệu đã thay đổi sau khi tải file. Hãy tải lại file rồi xác nhận đã trao.',
  IDEMPOTENCY_KEY_REUSED: 'Xác nhận trao file này đã được ghi nhận với nội dung khác. Hãy tải lại file.',
  DOCUMENT_REQUIRED: 'Cần đính kèm tài liệu xác nhận trước khi lưu. Quy tắc này áp dụng cho cả phản hồi Đồng ý và Chưa đồng ý.',
  MAIL_NOT_CONFIGURED: 'Hệ thống chưa cấu hình gửi email. Vui lòng liên hệ quản trị viên.',
  RECONCILIATION_INVALID: 'Kết quả đối soát không còn khớp dữ liệu nguồn hiện hành.',
  NO_ACCOUNTING_MANAGER: 'Hệ thống chưa có Kế toán trưởng đang hoạt động để nhận phân công bước Duyệt kế toán (E7.1).',
  NO_ACCOUNTING_REVIEWER: 'Hệ thống chưa có nhân sự Phòng Kế toán đủ điều kiện (khác người lập và có quyền duyệt) để xử lý bước Duyệt kế toán (E7.1).',
  NO_BOARD_APPROVER: 'Hệ thống chưa có lãnh đạo Ban Giám đốc đúng thẩm quyền đang hoạt động để tiếp nhận bước Ký duyệt (E7.1).',
  ROUTE_CHANGED: 'Giá trị hợp đồng đã thay đổi làm thay đổi thẩm quyền ký duyệt Ban Giám đốc. Vui lòng kiểm tra lại tuyến duyệt vừa tải lại trước khi xác nhận trình.',
  INVALID_WORKFLOW_SNAPSHOT: 'Dữ liệu snapshot tuyến duyệt của lượt hiện tại không hợp lệ. Vui lòng liên hệ quản trị viên.',
  SIGNING_PUBLIC_URL_NOT_CONFIGURED: 'Hệ thống chưa cấu hình địa chỉ công khai để khách hàng mở liên kết số liệu.',
  PAYMENT_NOT_SUBMITTED: 'Bảng thanh toán không còn ở trạng thái Trình duyệt. Vui lòng tải lại.',
  NOT_ASSIGNEE: 'Bạn không phải người được phân công ở bước phê duyệt hiện tại (APR-01).',
  STEP_OUT_OF_ORDER: 'Còn bước phê duyệt đứng trước chưa hoàn tất nên không thể duyệt vượt bước (APR-02).',
  STEP_ALREADY_PROCESSED: 'Bước phê duyệt này đã được xử lý trước đó. Hệ thống cập nhật kết quả hiện tại.',
  COMMENT_REQUIRED: 'Vui lòng nhập nhận xét hoặc lý do bắt buộc trước khi xác nhận (APR-03).',
  REVISION_DETAIL_REQUIRED: 'Vui lòng nhập rõ nội dung cần chỉnh sửa bắt buộc (SYS-PAY-05, A7.1).',
  NOT_RESPONSIBLE_ACCOUNTANT: 'Chỉ Nhân viên Kế toán phụ trách bảng thanh toán mới có quyền phát hành (E2.1).',
  PAYMENT_ALREADY_ISSUED: 'Bảng thanh toán đã được phát hành trước đó.',
  PAYMENT_NOT_SIGNED: 'Bảng thanh toán chưa ở trạng thái Ký hoàn tất nên chưa thể phát hành.',
  SIGNED_FILE_UNAVAILABLE: 'Không tải được tệp bản đã ký từ kho lưu trữ (E3). Vui lòng bấm Thử lại.',
  SIGNED_FILE_CHANGED: 'Tệp bản đã ký đã thay đổi so với bản vừa xem trước. Vui lòng tải lại trang để kiểm tra bản mới nhất.',
  ISSUED_FILE_EVIDENCE_MISSING: 'Bản phát hành lịch sử thiếu bằng chứng tệp hoặc mã băm SHA-256 đã khóa nên không thể tải hoặc gửi lại.',
  SIGNING_EVIDENCE_MISSING: 'Phiên ký thiếu bằng chứng ký điện tử (SigningEvidence) hợp lệ (E5). Bảng giữ trạng thái Ký hoàn tất.',
  SIGNATURE_INVALID: 'Bản đã ký thiếu chữ ký hợp lệ của một trong hai bên (E5). Bảng giữ trạng thái Ký hoàn tất.',
  SIGNED_VERSION_MISMATCH: 'Bản đã ký hoặc bằng chứng ký không khớp nội dung bản đã duyệt (E5). Bảng giữ trạng thái Ký hoàn tất.',
};

export const SUBMIT_ROUTE_BLOCKER_CODES = new Set([
  'NO_ACCOUNTING_MANAGER',
  'NO_ACCOUNTING_REVIEWER',
  'NO_BOARD_APPROVER',
]);

/** Xác định bộ phận xử lý bước phê duyệt theo loại bước (không suy từ thứ tự bước). */
export function paymentStepDepartment(step: { department?: string | null; name?: string | null } | null | undefined): 'KTOAN' | 'BGD' {
  if (step?.department === 'KTOAN' || step?.department === 'BGD') return step.department;
  const normalized = step?.name?.trim().toUpperCase() ?? '';
  if (normalized === 'DUYỆT KẾ TOÁN' || normalized === 'KẾ TOÁN' || normalized === 'ACCOUNTANT' || normalized === 'ACCOUNTING' || normalized === 'ACCOUNTING REVIEW') {
    return 'KTOAN';
  }
  return 'BGD';
}

/** Ưu tiên thông báo nghiệp vụ do BE trả về; mã chưa biết dùng câu chung. */
export function paymentError(error: unknown) {
  if (!(error instanceof ApiError)) return 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
  const message = error.details.message;
  return typeof message === 'string' && message ? message : messages[error.code] ?? 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}
