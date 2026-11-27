import { ApiError } from '@/features/contracts/api/contractHttp';

const messages: Record<string, string> = {
  FORBIDDEN: 'Bạn không có quyền truy cập dữ liệu này.',
  NOT_FOUND: 'Không tìm thấy dữ liệu trong phạm vi của bạn.',
  OUTPUT_LOCKED: 'Kỳ đã khóa. Không thể ghi nhận hoặc điều chỉnh trực tiếp.',
  OUTPUT_STALE: 'Dữ liệu đã thay đổi. Hãy tải và đối chiếu lại phiên bản hiện hành.',
  OUTPUT_BLOCKED: 'Kỳ còn dòng chưa đủ điều kiện hoặc chưa được chuyển xem xét.',
  OUTPUT_DUPLICATE: 'Dòng nguồn này đã được ghi nhận.',
  OUTPUT_INVALID: 'Kiểm tra dữ liệu bắt buộc của từng dòng.',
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
