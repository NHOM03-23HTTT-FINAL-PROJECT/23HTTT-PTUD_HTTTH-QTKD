import { ApiError } from '@/features/contracts/api/contractHttp';

const messages: Record<string, string> = {
  CANCELLATION_PENDING: 'Bảng thanh toán đang chờ duyệt đề nghị hủy. Chưa thể phân công người duyệt.',
  PAYMENT_ROUND_CLOSED: 'Lượt phê duyệt đã kết thúc. Hãy tải lại bảng thanh toán.',
  PAYMENT_STEP_ALREADY_ASSIGNED: 'Bước này đã được phân công. Hãy tải lại để xem người đang xử lý.',
  PAYMENT_STEP_NOT_READY: 'Bước này chưa đến lượt hoặc đã được xử lý.',
  PAYMENT_ASSIGNEE_INELIGIBLE: 'Người được chọn không còn đủ điều kiện nhận bước duyệt.',
  PAYMENT_SIGNING_PAUSED: 'Có đề nghị đang chờ xử lý. Phiên ký đang tạm dừng.',
  PAYMENT_SIGNING_IN_PROGRESS: 'Bảng thanh toán đã có phiên ký đang chạy. Hãy tải lại để xem phiên hiện tại.',
  PAYMENT_SIGNING_UNAVAILABLE: 'Phiên ký đã hết hạn hoặc không còn hoạt động.',
  PAYMENT_SIGNING_NEEDS_REVISION: 'Khách hàng đã từ chối ký. Hãy xử lý yêu cầu điều chỉnh trước khi gửi lại.',
  PAYMENT_SOURCE_CHANGED: 'Dữ liệu hiện tại không khớp với bản đã được phê duyệt.',
  PAYMENT_SIGNING_VERSION_CHANGED: 'Phiên ký không còn khớp phiên bản bảng thanh toán.',
  PAYMENT_DIRECTOR_REQUIRED: 'Chưa có Giám đốc đang hoạt động để ký.',
  PAYMENT_COMPANY_REPRESENTATIVE_REQUIRED: 'Chưa xác định được người ký đại diện công ty theo lượt duyệt của bảng thanh toán.',
  PAYMENT_CUSTOMER_SIGNER_REQUIRED: 'Hãy kiểm tra họ tên và địa chỉ email của đại diện khách hàng.',
  SIGNING_PUBLIC_URL_NOT_CONFIGURED: 'Hệ thống chưa cấu hình địa chỉ mở liên kết ký.',
  PAYMENT_NOT_APPROVED: 'Bảng thanh toán không ở trạng thái Đã duyệt.',
  PAYMENT_APPROVAL_REQUIRED: 'Bảng chưa có lượt phê duyệt hoàn tất để đối chiếu nội dung gửi ký. Hãy dùng bảng đã đi qua đầy đủ hai bước duyệt.',
};

export function workflowError(error: unknown) {
  if (error instanceof ApiError) {
    if (messages[error.code]) return messages[error.code];
    if (error.status === 403) return 'Bạn không có quyền thực hiện thao tác này.';
    if (error.status === 404) return 'Không tìm thấy hồ sơ trong phạm vi của bạn.';
    if (error.status === 409) return 'Trạng thái hồ sơ đã thay đổi. Hãy tải lại rồi thử lại.';
  }
  return 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}
