import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { TextAreaField } from '@/components/form/TextAreaField';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListCancelResult, PriceListFull } from '../types/priceList';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

const ERRORS: Record<string, string> = {
  PRICE_LIST_PENDING_APPROVAL: 'Bảng giá đang chờ duyệt nên không hủy được. Rút hồ sơ trình duyệt trước, sau đó hủy bảng giá.',
  PRICE_LIST_DECIDED: 'Bảng giá đã duyệt hoặc đang áp dụng nên không hủy được. Nếu cần thay đổi giá, tạo phiên bản mới.',
  PRICE_LIST_CLOSED: 'Bảng giá đã bị thay thế, hết hiệu lực hoặc đã hủy; không ghi nhận thêm lần hủy. Tải lại trang để xem trạng thái hiện tại.',
  PRICE_LIST_STATUS: 'Trạng thái bảng giá vừa thay đổi nên chưa hủy được. Tải lại trang để xem trạng thái hiện tại.',
  PRICE_LIST_CHANGED: 'Bảng giá vừa được thay đổi nên chưa hủy được. Tải lại trang rồi thực hiện lại.',
  FORBIDDEN: 'Chỉ người phụ trách bảng giá được hủy bảng giá.',
};

const cancelError = (error: unknown) =>
  (error instanceof ApiError && ERRORS[error.code]) || `Hủy bảng giá thất bại; bảng giá giữ nguyên trạng thái. ${priceListErrorMessage(error)}`;

type Props = { data: PriceListFull; onClose: () => void; onCancelled: (result: PriceListCancelResult) => void };

export function CancelPriceListDialog({ data, onClose, onCancelled }: Props) {
  const p = data.priceList;
  const [reason, setReason] = useState('');
  const [missing, setMissing] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const fieldError = missing ? 'Nhập lý do hủy.' : priceListFieldErrors(error).reason;
  const scope = p.lines.map((l) => (l.areaName ? `${l.serviceName} · ${l.areaName}` : l.serviceName));

  async function confirm() {
    if (!reason.trim()) { setMissing(true); return; }
    setMissing(false);
    setBusy(true);
    setError(null);
    try {
      onCancelled(await priceListsApi.cancel(p.code, p.version, reason.trim()));
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title="Hủy bảng giá dự thảo" width={560} onClose={onClose}
      actions={<><Button variant="secondary" onClick={onClose} disabled={busy}>Không</Button>
        <Button variant="danger" onClick={() => void confirm()} disabled={busy}>{busy ? 'Đang hủy…' : 'Xác nhận hủy'}</Button></>}>
      <div className="dialog__body price-dialog">
        {error != null && !priceListFieldErrors(error).reason && <Alert tone="danger" title="Chưa hủy được bảng giá">{cancelError(error)}</Alert>}
        <dl className="price-meta">
          <dt>Mã bảng giá</dt><dd>{p.code}</dd>
          <dt>Mã khách hàng</dt><dd>{p.customerCode}</dd>
          <dt>Tên khách hàng</dt><dd>{p.customerName}</dd>
          <dt>Mã hợp đồng</dt><dd>{p.contractCode}</dd>
          <dt>Tên hợp đồng</dt><dd>{p.contractTitle}</dd>
          <dt>Phạm vi áp dụng</dt><dd>{scope.join('; ')}</dd>
          <dt>Thời gian hiệu lực</dt><dd>{formatDate(p.effectiveFrom)} – {formatDate(p.effectiveTo)}</dd>
        </dl>
        <Alert tone="warning" title="Bảng giá bị hủy sẽ không thể chỉnh sửa hoặc trình duyệt" />
        <TextAreaField label="Lý do hủy" required maxLength={2000} value={reason} disabled={busy}
          onChange={(e) => { setReason(e.target.value); if (missing) setMissing(false); }} error={fieldError} />
      </div>
    </Dialog>
  );
}
