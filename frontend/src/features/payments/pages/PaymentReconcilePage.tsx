import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { CustomerHistoryTable } from '@/components/customer-confirmation/CustomerHistoryTable';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import {
  PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentReconciliationCard, PaymentStatusBadge, PaymentSteps,
} from '../components/PaymentParts';
import { RecordPaymentResponseDialog, SendPaymentFiguresDialog } from '../components/PaymentCustomerDialogs';
import type { PaymentPriceLine, PaymentReconcileView } from '../types/payment';
import { formatMoney, formatQuantity, paymentError } from '../utils/paymentFormat';

type Pending = 'mismatch' | 'send' | 'response' | null;

export function PaymentReconcilePage() {
  const code = useParams().code ?? '';
  const request = useOutputRequest(() => paymentsApi.reconciliation(code), code);
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" code={code} />
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không tải được dữ liệu đối soát" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && <ReconcileWorkspace key={code} initial={request.result} reload={request.retry} />}
    </div>
  );
}

function ReconcileWorkspace({ initial, reload }: { initial: PaymentReconcileView; reload: () => void }) {
  const { showToast } = useToast();
  const navigate = useNavigate();
  const [data, setData] = useState(initial);
  const [dialog, setDialog] = useState<Pending>(null);
  const [note, setNote] = useState(initial.note ?? '');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { price, customer } = data;
  const done = data.status === 'Reconciled';
  const open = !done && !data.blocker;
  const mismatched = data.lines.filter((l) => !l.matched).length;
  const canAnswer = open && !!customer.sentAt && !customer.result;
  const canSend = open && price.status === 'Matched' && !customer.result;
  const waitingForLink = open && customer.channel === 'Email' && !!customer.sentAt && !customer.result && !dialog;

  // Chờ khách trả lời qua liên kết: tải ngầm cho đến khi có phản hồi.
  useAutoRefresh(() => {
    if (!waitingForLink) return;
    void paymentsApi.reconciliation(data.code).then((next) => {
      if (!next.customer.result) return;
      setData(next);
      showToast({ title: next.customer.result === 'Agreed' ? 'Khách hàng đã đồng ý số liệu' : 'Khách hàng chưa đồng ý số liệu' });
    }).catch(() => undefined);
  }, 5000);

  async function run(action: () => Promise<PaymentReconcileView>, title: string) {
    setBusy(true);
    setError('');
    try {
      setData(await action());
      setDialog(null);
      showToast({ title });
      return true;
    } catch (failure) {
      setError(paymentError(failure));
      return false;
    } finally {
      setBusy(false);
    }
  }

  const columns: Column<PaymentPriceLine>[] = [
    {
      key: 'service', header: 'Dịch vụ',
      render: (l) => <><span>{l.serviceName}</span>{l.areaCode && <span className="pay-sub">{l.areaCode}</span>}</>,
    },
    { key: 'quantity', header: 'Sản lượng', width: 140, align: 'end', render: (l) => `${formatQuantity(l.quantity)} ${l.unit}` },
    { key: 'price', header: 'Đơn giá trên bảng (₫)', width: 170, align: 'end', render: (l) => formatMoney(l.unitPrice) },
    {
      key: 'list', header: 'Đơn giá theo bảng giá (₫)', width: 190, align: 'end',
      render: (l) => l.listPrice === null ? <span className="pay-missing">Không có đơn giá</span> : formatMoney(l.listPrice),
    },
    {
      key: 'result', header: 'Kết quả', width: 120,
      render: (l) => <StatusBadge label={l.matched ? 'Khớp' : 'Không khớp'} tone={l.matched ? 'success' : 'danger'} />,
    },
  ];

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title"><h1>Đối soát {data.code}</h1><PaymentStatusBadge status={data.status} /></div>
          <p>{data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}</p>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.paymentDetail(data.code)} variant="secondary">Về bảng thanh toán</ButtonLink>
        </div>
      </div>
      <PaymentSteps status={data.status} />

      {error && (
        <Alert tone="danger" title="Chưa lưu được kết quả đối soát" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>{error}</Alert>
      )}
      {data.blocker && <Alert tone="warning" title="Chưa thể đối soát">{data.blocker}</Alert>}
      {done && (
        <Alert tone="success" title="Hoàn tất đối soát">
          {data.reconciledBy} hoàn tất lúc {data.reconciledAt ? formatDateTime(data.reconciledAt) : '—'}. Bảng sẵn sàng trình duyệt.
        </Alert>
      )}
      {price.status === 'Mismatched' && (
        <Alert tone="danger" title="Đã ghi nhận đơn giá không khớp">
          {price.actorName} ghi nhận lúc {price.at ? formatDateTime(price.at) : '—'}: {price.note} Cần chỉnh sửa bảng thanh toán trước khi đối soát lại.
        </Alert>
      )}
      {customer.result === 'Disagreed' && (
        <Alert tone="danger" title="Khách hàng chưa đồng ý số liệu">
          {customer.feedback} Cần chỉnh sửa bảng thanh toán trước khi đối soát lại.
        </Alert>
      )}

      <PaymentReconciliationCard reconciliation={{
        volume: data.volume,
        priceConfirmedAt: price.status === 'Matched' ? price.at : null,
        priceMismatch: price.status === 'Mismatched',
        sentToCustomerAt: customer.sentAt,
        customerResult: customer.result,
      }} />

      <PaymentCard title="Đối chiếu đơn giá" subtitle={`Bảng giá có hiệu lực của kỳ: ${data.priceList}. Bảng giá chỉ áp dụng cho kỳ sau không dùng để so sánh.`}>
        <DataTable columns={columns} rows={data.lines} rowKey={(l) => l.lineId} emptyText="Bảng thanh toán chưa có dòng nào."
          rowClassName={(l) => l.matched ? undefined : 'pay-row--danger'} />
        {price.status === 'Matched' && (
          <p className="pay-sub">Đã xác nhận đơn giá khớp bởi {price.actorName} lúc {price.at ? formatDateTime(price.at) : '—'}.</p>
        )}
        {open && price.status === 'Unchecked' && (
          <div className="pay-actions">
            <Button variant="secondary" disabled={busy} onClick={() => setDialog('mismatch')}>Ghi nhận đơn giá không khớp</Button>
            <Button disabled={busy || mismatched > 0} onClick={() => run(() => paymentsApi.confirmPrices(data.code), 'Đã xác nhận đơn giá khớp')}>
              Xác nhận đơn giá khớp
            </Button>
          </div>
        )}
      </PaymentCard>

      <PaymentCard title="Xác nhận của khách hàng">
        <PaymentFacts values={[
          ['Hình thức gửi', customer.channel === 'ExportFile' ? 'Trao trực tiếp' : customer.channel === 'Email' ? 'Gửi qua email' : null],
          ['Người nhận', customer.contactName ? (customer.email ? `${customer.contactName} · ${customer.email}` : customer.contactName) : null],
          ['Gửi số liệu lúc', customer.sentAt ? formatDateTime(customer.sentAt) : 'Chưa gửi'],
          ['Phản hồi', customer.result === 'Agreed' ? `Đồng ý${customer.feedback ? ` · ${customer.feedback}` : ''}`
            : customer.result === 'Disagreed' ? 'Chưa đồng ý' : customer.sentAt ? 'Chưa phản hồi' : '—'],
          ['Ghi nhận bởi', customer.recordedBy ? `${customer.recordedBy} · ${customer.recordedAt ? formatDateTime(customer.recordedAt) : ''}` : null],
        ]} />
        {(canSend || canAnswer) && (
          <div className="pay-actions">
            {canSend && (
              <Button variant={customer.sentAt ? 'secondary' : 'primary'} disabled={busy} onClick={() => setDialog('send')}>
                {customer.sentAt ? 'Gửi lại số liệu' : 'Gửi số liệu cho khách hàng'}
              </Button>
            )}
            {canAnswer && <Button disabled={busy} onClick={() => setDialog('response')}>Ghi nhận phản hồi</Button>}
          </div>
        )}
        {waitingForLink && <p className="pay-sub">Đang chờ khách hàng trả lời qua liên kết trong email. Trang tự cập nhật khi có phản hồi.</p>}
      </PaymentCard>

      <CustomerHistoryTable rows={data.history} emptyText="Chưa gửi số liệu cho khách hàng."
        hint="Mỗi lần gửi và phản hồi được lưu riêng, không ghi đè lần trước."
        sub={(h) => h.outdated ? 'Số liệu đã được đối soát lại sau đó' : null}
        onDownload={(h) => void paymentsApi.downloadCustomerDocument(data.code, h.id, h.documentName ?? 'tai-lieu').catch((e) => setError(paymentError(e)))} />

      <PaymentCard title="Hoàn tất đối soát">
        {done ? (
          <PaymentFacts values={[['Ghi chú đối soát', data.note ?? '—']]} />
        ) : (
          <>
            {open && data.missing.length > 0 && <p className="pay-sub">Còn thiếu: {data.missing.join('; ')}.</p>}
            <TextAreaField label="Ghi chú đối soát" maxLength={2000} rows={3} value={note} disabled={!open || busy}
              onChange={(e) => setNote(e.target.value)} />
            <div className="pay-actions">
              <Button disabled={!open || busy || data.missing.length > 0}
                onClick={async () => {
                  // Nút "Trình duyệt" nằm ở trang chi tiết.
                  if (await run(() => paymentsApi.completeReconciliation(data.code, note.trim()), 'Hoàn tất đối soát thành công'))
                    navigate(ROUTES.paymentDetail(data.code));
                }}>
                Hoàn tất đối soát
              </Button>
            </div>
          </>
        )}
      </PaymentCard>

      {dialog === 'mismatch' && (
        <MismatchDialog busy={busy} onClose={() => setDialog(null)}
          onSubmit={(text) => run(() => paymentsApi.priceMismatch(data.code, text), 'Đã ghi nhận đơn giá không khớp')} />
      )}
      {dialog === 'send' && (
        <SendPaymentFiguresDialog data={data} onClose={() => setDialog(null)}
          onSent={(view, channel) => { setData(view); setDialog(null); showToast({ title: channel === 'Email' ? 'Đã gửi số liệu cho khách hàng' : 'Đã ghi nhận trao số liệu cho khách hàng' }); }} />
      )}
      {dialog === 'response' && (
        <RecordPaymentResponseDialog data={data} onClose={() => setDialog(null)}
          onSaved={(view) => { setData(view); setDialog(null); showToast({ title: 'Đã ghi nhận phản hồi của khách hàng' }); }} />
      )}
    </>
  );
}

type DialogProps = { busy: boolean; onClose: () => void };

function MismatchDialog({ busy, onClose, onSubmit }: DialogProps & { onSubmit: (note: string) => void }) {
  const [note, setNote] = useState('');
  const [touched, setTouched] = useState(false);
  return (
    <Dialog title="Ghi nhận đơn giá không khớp" tone="danger" width={520} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button variant="danger" disabled={busy} onClick={() => { setTouched(true); if (note.trim()) onSubmit(note.trim()); }}>Ghi nhận</Button>
      </>}>
      <TextAreaField label="Nội dung sai lệch" required maxLength={2000} rows={4} value={note}
        error={touched && !note.trim() ? 'Nhập nội dung sai lệch đơn giá.' : undefined}
        placeholder="Ví dụ: đơn giá nâng hạ 40ft khác thỏa thuận trong phụ lục" onChange={(e) => setNote(e.target.value)} />
    </Dialog>
  );
}
