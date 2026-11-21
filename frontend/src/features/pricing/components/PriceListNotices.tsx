import { Alert } from '@/components/feedback/Alert';
import { formatDate } from '@/utils/format';
import type { PriceListDraft } from '../types/priceList';
import { overlapRange, priceConflicts, priceListErrorMessage, priceListFieldErrors, statusLabel } from '../utils/priceListPresentation';

type Props = { error: unknown; scopeError: boolean; draft: PriceListDraft };

/** Thông báo đỏ đầu trang (frame 01.7, 01.9, 01.10, 01.11): nêu rõ nội dung chưa hợp lệ và việc cần làm. */
export function PriceListNotices({ error, scopeError, draft }: Props) {
  const fields = priceListFieldErrors(error);
  const lineErrors = Object.entries(fields).filter(([key]) => key.startsWith('lines['))
    .map(([key, message]) => `Dòng ${Number(key.slice(6, -1)) + 1}: ${message}`);
  const dateErrors = ['effectiveFrom', 'effectiveTo'].map((k) => fields[k]).filter(Boolean);
  const conflicts = priceConflicts(error);
  const known = lineErrors.length > 0 || dateErrors.length > 0 || conflicts.length > 0 || Boolean(fields.lines);
  const showGeneric = error != null && !known && !scopeError && !['PRICE_LIST_EXISTS', 'USE_NEW_VERSION'].includes((error as { code?: string }).code ?? '');

  return (
    <>
      {scopeError && (
        <Alert tone="danger" title="Chưa xác định đầy đủ phạm vi áp dụng – chưa lưu">
          Cần bổ sung: Nhóm dịch vụ (hoặc chọn từng loại dịch vụ). Làm rõ phạm vi với khách hàng, cập nhật mục 2. Phạm vi áp dụng rồi lưu lại.
        </Alert>
      )}
      {conflicts.length > 0 && (
        <Alert tone="danger" title="Trùng thời gian với bảng giá đang áp dụng – chưa lưu">
          {conflicts.map((c) => {
            const [from, to] = overlapRange(c, draft.effectiveFrom, draft.effectiveTo);
            return (
              <span key={`${c.priceListCode}-${c.service}-${c.area}`} className="price-notice__line">
                {c.service} đã có giá trong {c.priceListCode} ({statusLabel(c.status)}). Khoảng bị trùng: {formatDate(from)} – {formatDate(to)}.
              </span>
            );
          })}
          Điều chỉnh thời gian hiệu lực (mục 3) hoặc bỏ dịch vụ trùng (mục 2) rồi lưu lại.
        </Alert>
      )}
      {lineErrors.length > 0 && (
        <Alert tone="danger" title="Dòng giá chưa hợp lệ – chưa lưu">
          {lineErrors.map((line) => <span key={line} className="price-notice__line">{line}</span>)}
          Sửa tại mục 2 hoặc mục 4 rồi lưu lại.
        </Alert>
      )}
      {dateErrors.length > 0 && (
        <Alert tone="danger" title="Thời gian hiệu lực không hợp lệ – chưa lưu">
          {dateErrors.join(' ')} Điều chỉnh mục 3. Thời gian hiệu lực rồi lưu lại.
        </Alert>
      )}
      {showGeneric && <Alert tone="danger" title="Chưa lưu được bảng giá">{priceListErrorMessage(error)}</Alert>}
    </>
  );
}
