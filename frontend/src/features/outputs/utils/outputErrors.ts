import { ApiError } from '@/features/contracts/api/contractHttp';

const messages: Record<string, string> = {
  FORBIDDEN: 'Bạn không có quyền truy cập dữ liệu này.',
  NOT_FOUND: 'Không tìm thấy dữ liệu trong phạm vi của bạn.',
  OUTPUT_LOCKED: 'Kỳ đã khóa. Không thể ghi nhận hoặc điều chỉnh trực tiếp.',
  OUTPUT_STALE: 'Dữ liệu đã thay đổi. Hãy tải và đối chiếu lại phiên bản hiện hành.',
  OUTPUT_BLOCKED: 'Kỳ còn dòng chưa đủ điều kiện hoặc chưa được chuyển xem xét.',
  OUTPUT_DUPLICATE: 'Dòng nguồn này đã được ghi nhận.',
  OUTPUT_INVALID: 'Kiểm tra dữ liệu bắt buộc của từng dòng.',
  OUTPUT_UNLOCK_PERIOD: 'Trạng thái kỳ hiện tại không cho phép thực hiện thao tác này.',
  OUTPUT_UNLOCK_NO_SNAPSHOT: 'Kỳ chưa có phiên bản chốt để lập đề nghị.',
  OUTPUT_UNLOCK_STALE: 'Kỳ hoặc phiên bản gốc đã thay đổi. Tải lại và rà soát căn cứ.',
  OUTPUT_UNLOCK_FIELDS: 'Bổ sung các mục bắt buộc trước khi trình.',
  OUTPUT_UNLOCK_OVERLAP: 'Có bản ghi thuộc đề nghị đang xử lý.',
  OUTPUT_UNLOCK_PAY_UNKNOWN: 'Có bảng thanh toán chưa xác định được phiên bản. Cần đối chiếu trước khi trình.',
  OUTPUT_UNLOCK_IMPACT_CHANGED: 'Dữ liệu thanh toán đã đổi. Tra cứu lại ảnh hưởng trước khi trình.',
  OUTPUT_UNLOCK_BUSY: 'Kỳ đang được điều chỉnh theo đề nghị khác.',
  OUTPUT_UNLOCK_NOT_APPROVED: 'Đề nghị hiện không có hiệu lực để mở khóa kỳ.',
  OUTPUT_UNLOCK_OUTSIDE_SCOPE: 'Dòng nằm ngoài phạm vi mở khóa đã duyệt. Liên hệ Trưởng phòng nếu phát sinh phạm vi điều chỉnh.',
  OUTPUT_RELOCK_STALE: 'Dữ liệu hoặc xác nhận đã thay đổi. Tải lại tổng hợp trước khi khóa lại.',
  OUTPUT_HOLD_EXISTS: 'Dòng đã có yêu cầu đối soát đang mở.',
  OUTPUT_HOLD_UNCONFIRMED: 'Cần xác nhận bản ghi và hoàn tất điều chỉnh, nếu có, trước khi kết thúc đối soát.',
  OUTPUT_CONTRACT_NOT_SIGNED: 'Hợp đồng chưa hoàn tất ký đủ hai bên.',
  OUTPUT_SIGNING_EVIDENCE_MISSING: 'Chưa đủ căn cứ xác minh thời điểm hợp đồng ký đủ hai bên. Vui lòng đối soát hồ sơ ký.',
  OUTPUT_BEFORE_CONTRACT_SIGNING: 'Thời điểm thực hiện dịch vụ sớm hơn thời điểm hợp đồng ký đủ hai bên.',
  OUTPUT_OUTSIDE_TERM: 'Hợp đồng hoặc phụ lục ngoài hiệu lực tại thời điểm phát sinh.',
  OUTPUT_OUTSIDE_SERVICE: 'Dịch vụ hoặc khu vực nằm ngoài phạm vi hợp đồng.',
  OUTPUT_AREA_UNAVAILABLE: 'Khu vực chưa đủ điều kiện khai thác dịch vụ.',
  OUTPUT_SOURCE_RECHECK: 'Hãy tiếp nhận phiên bản đã xác nhận lại từ khu vực để cập nhật dòng sản lượng.',
  OUTPUT_SOURCE_REFERENCE_EXISTS: 'Mã dòng chứng từ đã được bàn giao cho hợp đồng tại khu vực này.',
  OUTPUT_SOURCE_IDENTITY: 'Phiên bản xác nhận lại phải giữ hợp đồng, khu vực, kỳ và mã dòng chứng từ gốc.',
  INVALID_FILE: 'Chứng từ không hợp lệ. Chọn tệp PDF, Office hoặc ảnh tối đa 20 MB.',
  FILE_UNAVAILABLE: 'Không thể tải chứng từ này.',
};

export function outputError(error: unknown) {
  return error instanceof ApiError ? outputMessage(error.code) : 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}

export function outputMessage(code: string) {
  return messages[code] ?? 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}
