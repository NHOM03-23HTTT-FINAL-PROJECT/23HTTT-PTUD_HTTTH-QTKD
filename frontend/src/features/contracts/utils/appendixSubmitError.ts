import { ApiError } from '../api/contractHttp';
import { documentErrorMessage, documentFieldErrors } from './documentPresentation';

export function appendixSubmitError(cause: unknown): string {
  if (!(cause instanceof ApiError)) return documentErrorMessage(cause);
  const items = Array.isArray(cause.details.items) ? cause.details.items.join('; ') : '';
  switch (cause.code) {
    case 'MISSING': return `Bổ sung rồi trình lại: ${items}.`;
    case 'AREA_INACTIVE': return items ? `Khu vực đã tạm ngưng; chờ Trưởng phòng Khai thác gán khu vực khác cho: ${items}.` : documentErrorMessage(cause);
    case 'APPENDIX_REVIEW_RUNNING': return `Hợp đồng gốc đang có phụ lục ${cause.details.appendixCode ?? 'khác'} trong quy trình duyệt. Chờ phụ lục đó có kết quả rồi trình lại.`;
    case 'NO_APPROVER': return 'Phòng của người phụ trách chưa có Trưởng phòng Kinh doanh để giao bước đầu.';
    case 'CUSTOMER_SUSPENDED': return 'Khách hàng đang bị tạm ngưng.';
    case 'VALIDATION': return Object.values(documentFieldErrors(cause)).join(' ') || documentErrorMessage(cause);
    default: return documentErrorMessage(cause);
  }
}
