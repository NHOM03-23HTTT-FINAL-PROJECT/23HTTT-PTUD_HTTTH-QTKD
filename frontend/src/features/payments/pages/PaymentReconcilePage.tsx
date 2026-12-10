import { useState } from 'react';
import { useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import {
  PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentReconciliationCard, PaymentStatusBadge, PaymentSteps,
} from '../components/PaymentParts';
import type { PaymentCustomerResult, PaymentPriceLine, PaymentReconcileView } from '../types/payment';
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

  async function run(action: () => Promise<PaymentReconcileView>, title: string) {
    setBusy(true);
    setError('');
    try {
      setData(await action());
      setDialog(null);
      showToast({ title });
    } catch (failure) {
      setError(paymentError(failure));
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
          ['Người nhận', customer.contactName ? `${customer.contactName} · ${customer.email}` : null],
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
      </PaymentCard>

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
                onClick={() => run(() => paymentsApi.completeReconciliation(data.code, note.trim()), 'Hoàn tất đối soát thành công')}>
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
        <SendDialog data={data} busy={busy} onClose={() => setDialog(null)}
          onSubmit={(name, email) => run(() => paymentsApi.sendToCustomer(data.code, name, email), 'Đã gửi số liệu cho khách hàng')} />
      )}
      {dialog === 'response' && (
        <ResponseDialog recipient={customer.contactName ?? data.customerName} busy={busy} onClose={() => setDialog(null)}
          onSubmit={(result, feedback) => run(() => paymentsApi.customerResponse(data.code, result, feedback), 'Đã ghi nhận phản hồi của khách hàng')} />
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

function SendDialog({ data, busy, onClose, onSubmit }: DialogProps & { data: PaymentReconcileView; onSubmit: (name: string, email: string) => void }) {
  const first = data.contacts[0];
  const [name, setName] = useState(data.customer.contactName ?? first?.name ?? '');
  const [email, setEmail] = useState(data.customer.email ?? first?.email ?? '');
  const [touched, setTouched] = useState(false);
  const emailValid = /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim());
  return (
    <Dialog title="Gửi số liệu cho khách hàng" tone="info" width={560} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy} onClick={() => { setTouched(true); if (name.trim() && emailValid) onSubmit(name.trim(), email.trim()); }}>
          {busy ? 'Đang gửi…' : 'Gửi số liệu'}
        </Button>
      </>}>
      <p className="pay-sub">{data.code} · Tổng tiền {formatMoney(data.totalAmount)} ₫ (gồm thuế {formatMoney(data.taxAmount)} ₫)</p>
      {data.contacts.length > 0 && (
        <SelectField label="Người liên hệ" placeholder="Chọn người liên hệ"
          value={data.contacts.find((c) => c.name === name.trim() && c.email === email.trim())?.email ?? ''}
          options={data.contacts.map((c) => ({ value: c.email, label: `${c.name} · ${c.email}${c.primary ? ' (chính)' : ''}` }))}
          onChange={(value) => { const c = data.contacts.find((x) => x.email === value); if (c) { setName(c.name); setEmail(c.email); } }} />
      )}
      <div className="pay-form-row">
        <InputField label="Người nhận" required maxLength={200} value={name} onChange={(e) => setName(e.target.value)}
          error={touched && !name.trim() ? 'Nhập người nhận.' : undefined} />
        <InputField label="Email" required type="email" maxLength={254} value={email} onChange={(e) => setEmail(e.target.value)}
          error={touched && !emailValid ? 'Email không hợp lệ.' : undefined} />
      </div>
      <p className="pay-sub">Email gồm dịch vụ, sản lượng, đơn giá, thành tiền, tiền thuế và tổng tiền của bảng.</p>
    </Dialog>
  );
}

function ResponseDialog({ recipient, busy, onClose, onSubmit }: DialogProps & {
  recipient: string;
  onSubmit: (result: PaymentCustomerResult, feedback: string) => void;
}) {
  const [result, setResult] = useState<PaymentCustomerResult>('Agreed');
  const [feedback, setFeedback] = useState('');
  const [touched, setTouched] = useState(false);
  const missing = result === 'Disagreed' && !feedback.trim();
  return (
    <Dialog title="Ghi nhận phản hồi của khách hàng" tone="info" width={520} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy} onClick={() => { setTouched(true); if (!missing) onSubmit(result, feedback.trim()); }}>Ghi nhận</Button>
      </>}>
      <p className="pay-sub">{recipient}</p>
      <fieldset className="pay-pick">
        <legend>Phản hồi</legend>
        <label><input type="radio" name="customer-result" checked={result === 'Agreed'} onChange={() => setResult('Agreed')} />Khách hàng đồng ý số liệu</label>
        <label><input type="radio" name="customer-result" checked={result === 'Disagreed'} onChange={() => setResult('Disagreed')} />Khách hàng chưa đồng ý</label>
      </fieldset>
      <TextAreaField label={result === 'Disagreed' ? 'Nội dung chênh lệch' : 'Nội dung phản hồi'} required={result === 'Disagreed'} maxLength={2000} rows={4}
        value={feedback} error={touched && missing ? 'Nhập nội dung chênh lệch khách hàng phản hồi.' : undefined}
        onChange={(e) => setFeedback(e.target.value)} />
    </Dialog>
  );
}
