import { useState } from 'react';
import { useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import {
  PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentLinesTable, PaymentStatusBadge, PaymentSteps, PaymentTotals,
} from '../components/PaymentParts';
import type { PaymentDetail } from '../types/payment';
import { paymentError } from '../utils/paymentFormat';

export function PaymentDetailPage() {
  const code = useParams().code ?? '';
  const request = useOutputRequest(() => paymentsApi.get(code), code);
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" code={code} />
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không tải được bảng thanh toán" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && <PaymentWorkspace key={code} initial={request.result} reload={request.retry} />}
    </div>
  );
}

function PaymentWorkspace({ initial, reload }: { initial: PaymentDetail; reload: () => void }) {
  const { can } = useAuth();
  const { showToast } = useToast();
  const [data, setData] = useState(initial);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { source, sourceChange } = data;
  const draft = data.status === 'Draft';
  const failed = data.checks.filter((c) => !c.passed);
  const blocked = !!sourceChange || failed.length > 0;

  async function confirm() {
    setBusy(true);
    setError('');
    try {
      setData(await paymentsApi.confirm(data.code));
      showToast({ title: 'Đã xác nhận kết quả tính tiền', description: `${data.code} chuyển sang Đã tính tiền.` });
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setBusy(false);
      setConfirming(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title"><h1>{data.code}</h1><PaymentStatusBadge status={data.status} /></div>
          <p>{data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}</p>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.payments} variant="secondary">Về danh sách</ButtonLink>
          {draft && can('payments.create') && (
            <Button disabled={busy || blocked} onClick={() => setConfirming(true)}>Xác nhận kết quả tính tiền</Button>
          )}
        </div>
      </div>
      <PaymentSteps status={data.status} />

      {error && (
        <Alert tone="danger" title="Chưa xác nhận được kết quả tính tiền" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>
          {error}
        </Alert>
      )}
      {sourceChange && (
        <Alert tone="warning" title={sourceChange.periodUnlocked ? 'Kỳ sản lượng đang được mở khóa' : 'Dữ liệu nguồn đã thay đổi'}>
          {sourceChange.message}
        </Alert>
      )}
      {data.warnings.map((w) => <Alert key={w.code} tone="warning" title="Lưu ý">{w.message}</Alert>)}
      {draft && !sourceChange && failed.length > 0 && (
        <Alert tone="danger" title="Chưa thể xác nhận kết quả tính tiền">{failed.map((c) => c.message).join('. ')}</Alert>
      )}

      <PaymentCard title="Nguồn dữ liệu">
        <PaymentFacts values={[
          ['Sản lượng', `Phiên bản ${source.volumeRevision}${source.lockedBy ? ` · khóa bởi ${source.lockedBy}` : ''}`],
          ['Thời điểm khóa', source.lockedAt ? formatDateTime(source.lockedAt) : null],
          ['Bảng giá', `${source.priceList} · hiệu lực từ ${source.priceListFrom.split('-').reverse().join('/')}`],
          ['Khách hàng', `${source.customerName} · MST ${source.taxCode}`],
          ['Người lập', `${data.createdBy} · ${formatDateTime(data.createdAt)}`],
        ]} />
      </PaymentCard>

      <PaymentCard title="Chi tiết dịch vụ" subtitle="Sản lượng và đơn giá lấy từ nguồn đã duyệt, không chỉnh sửa trực tiếp.">
        <PaymentLinesTable withAmount lines={data.lines.map((line) => ({ ...line, key: line.lineId }))} />
        <PaymentTotals subtotal={data.subtotal} tax={data.taxAmount} total={data.totalAmount} />
      </PaymentCard>

      {confirming && (
        <Dialog title="Xác nhận kết quả tính tiền" tone="info" onClose={() => { if (!busy) setConfirming(false); }}
          actions={<>
            <Button variant="secondary" disabled={busy} onClick={() => setConfirming(false)}>Quay lại</Button>
            <Button disabled={busy} onClick={confirm}>Xác nhận</Button>
          </>}>
          <p>Bảng {data.code} sẽ chuyển sang Đã tính tiền với tổng tiền thanh toán theo kết quả đang xem.</p>
        </Dialog>
      )}
    </>
  );
}
