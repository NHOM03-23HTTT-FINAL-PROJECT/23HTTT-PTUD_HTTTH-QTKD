import { useNavigate } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Icon } from '@/components/icon/Icon';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatDate } from '@/utils/format';
import type { PriceListDraft } from '../types/priceList';
import { statusLabel } from '../utils/priceListPresentation';

type Props = { error: ApiError; draft: PriceListDraft; contractCode: string; customerCode: string; onClose: () => void };

/** Frame 01.6 · cùng phạm vi, trùng thời gian: đây là thay đổi giá, hướng dẫn tạo phiên bản mới (SYS-PRC-13). */
export function PriceVersionDialog({ error, draft, contractCode, customerCode, onClose }: Props) {
  const navigate = useNavigate();
  const d = error.details as { priceListCode: string; status: string; from: string; to: string };
  const from = draft.effectiveFrom > d.from ? draft.effectiveFrom : d.from;
  const to = draft.effectiveTo < d.to ? draft.effectiveTo : d.to;
  return (
    <Dialog title="Đây là thay đổi giá của bảng giá đang áp dụng" icon="info" tone="info" width={560} onClose={onClose}
      actions={<>
        <Button variant="secondary" onClick={onClose}>Đóng</Button>
        <Button onClick={() => navigate(`/bang-gia/${encodeURIComponent(d.priceListCode)}`)}>Mở bảng giá {d.priceListCode}</Button>
      </>}>
      <p>{d.priceListCode} đang {statusLabel(d.status).toLowerCase()} cho cùng phạm vi – khách hàng {customerCode}, hợp đồng {contractCode} – và trùng thời gian với bảng giá bạn đang lập.</p>
      <div className="contract-info">
        <p className="contract-info__title"><Icon name="lock" /> Đối chiếu thời gian hiệu lực</p>
        <dl>
          <div><dt>Mã bảng giá hiện có</dt><dd>{d.priceListCode}</dd></div>
          <div><dt>Trạng thái</dt><dd>{statusLabel(d.status)}</dd></div>
          <div><dt>Bắt đầu bảng giá hiện có</dt><dd>{formatDate(d.from)}</dd></div>
          <div><dt>Kết thúc bảng giá hiện có</dt><dd>{formatDate(d.to)}</dd></div>
          <div><dt>Bắt đầu bảng giá đang lập</dt><dd>{formatDate(draft.effectiveFrom)}</dd></div>
          <div><dt>Kết thúc bảng giá đang lập</dt><dd>{formatDate(draft.effectiveTo)}</dd></div>
          <div><dt>Bắt đầu khoảng trùng</dt><dd>{formatDate(from)}</dd></div>
          <div><dt>Kết thúc khoảng trùng</dt><dd>{formatDate(to)}</dd></div>
          <div><dt>Phạm vi áp dụng</dt><dd>Trùng hoàn toàn</dd></div>
        </dl>
      </div>
      <p>Hệ thống không tạo bảng giá mới. Để áp dụng giá mới, tạo phiên bản mới của {d.priceListCode} (SYS-PRC-13).</p>
    </Dialog>
  );
}
