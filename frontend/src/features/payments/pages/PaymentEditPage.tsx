import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentStatusBadge, PaymentSteps, PaymentTotals } from '../components/PaymentParts';
import type { PaymentDetail, PaymentEditLine, PaymentEditView } from '../types/payment';
import { formatMoney, formatQuantity, formatTaxRate, paymentError } from '../utils/paymentFormat';

export function PaymentEditPage() {
  const code = useParams().code ?? '';
  const request = useOutputRequest(() => paymentsApi.editView(code), code);
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" code={code} />
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không thể tải dữ liệu chỉnh sửa" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && <EditWorkspace key={code} data={request.result} reload={request.retry} />}
    </div>
  );
}

const value = (n: number | null, format: (v: number) => string) => (n === null ? '—' : format(n));

function EditWorkspace({ data, reload }: { data: PaymentEditView; reload: () => void }) {
  const navigate = useNavigate();
  const { showToast } = useToast();
  const [preview, setPreview] = useState(false);
  const [keeping, setKeeping] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const revision = data.status === 'Revision';
  const canSave = !data.blocker && (preview || revision);

  async function run(action: () => Promise<PaymentDetail>, title: string, description: string) {
    setBusy(true);
    setError('');
    try {
      await action();
      showToast({ title, description });
      navigate(ROUTES.paymentDetail(data.code));
    } catch (failure) {
      setError(paymentError(failure));
      setBusy(false);
    }
  }

  function update() {
    if (!data.hasChanges && !revision) {
      setError('Số liệu đã khớp dữ liệu nguồn hiện hành; không có nội dung cần lưu.');
      return;
    }
    setError('');
    setPreview(true);
  }

  const columns: Column<PaymentEditLine>[] = [
    {
      key: 'service', header: 'Dịch vụ',
      render: (l) => <><span>{l.serviceName}</span>{l.areaCode && <span className="pay-sub">{l.areaCode}</span>}</>,
    },
    { key: 'unit', header: 'Đơn vị', width: 100, render: (l) => l.unit },
    ...(preview
      ? [
        { key: 'oldQ', header: `SL phiên bản ${data.volumeRevision}`, width: 140, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldQuantity, formatQuantity) },
        { key: 'newQ', header: `SL phiên bản ${data.newVolumeRevision ?? '—'}`, width: 140, align: 'end' as const, render: (l: PaymentEditLine) => value(l.newQuantity, formatQuantity) },
        { key: 'price', header: 'Đơn giá (₫)', width: 130, align: 'end' as const, render: (l: PaymentEditLine) => value(l.newUnitPrice, formatMoney) },
        {
          key: 'diff', header: 'Chênh lệch (₫)', width: 150, align: 'end' as const,
          render: (l: PaymentEditLine) => formatMoney((l.newAmount ?? 0) - (l.oldAmount ?? 0)),
        },
        { key: 'amount', header: 'Thành tiền mới (₫)', width: 160, align: 'end' as const, render: (l: PaymentEditLine) => value(l.newAmount, formatMoney) },
        { key: 'taxRate', header: 'Thuế suất', width: 100, align: 'end' as const, render: (l: PaymentEditLine) => value(l.newTaxRate, formatTaxRate) },
        { key: 'tax', header: 'Tiền thuế mới (₫)', width: 150, align: 'end' as const, render: (l: PaymentEditLine) => value(l.newTaxAmount, formatMoney) },
      ]
      : [
        { key: 'quantity', header: 'Sản lượng tính phí', width: 150, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldQuantity, formatQuantity) },
        { key: 'price', header: 'Đơn giá (₫)', width: 140, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldUnitPrice, formatMoney) },
        { key: 'amount', header: 'Thành tiền (₫)', width: 160, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldAmount, formatMoney) },
        { key: 'taxRate', header: 'Thuế suất', width: 100, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldTaxRate, formatTaxRate) },
        { key: 'tax', header: 'Tiền thuế (₫)', width: 150, align: 'end' as const, render: (l: PaymentEditLine) => value(l.oldTaxAmount, formatMoney) },
      ]),
  ];
  const lines = preview ? data.lines : data.lines.filter((l) => l.oldQuantity !== null);

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title"><h1>{data.code}</h1><PaymentStatusBadge status={data.status} /></div>
          <p>{data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}</p>
        </div>
        <div className="page-header__actions">
          {data.noAmountChange && (
            <Button variant="secondary" disabled={busy} onClick={() => setKeeping(true)}>Không cần điều chỉnh</Button>
          )}
          <Button variant="secondary" disabled={busy || !!data.blocker || preview} onClick={update}>Cập nhật theo dữ liệu nguồn</Button>
        </div>
      </div>
      <PaymentSteps status={data.status} />

      {data.blocker && (
        <Alert tone="danger" title="Không thể chỉnh sửa bảng thanh toán" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>
          {data.blocker}
        </Alert>
      )}
      {error && (
        <Alert tone="danger" title="Chưa lưu được thay đổi" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>{error}</Alert>
      )}

      <PaymentCard title="Lý do cần sửa">
        <PaymentFacts values={[
          ['Lý do', data.reasons.length ? data.reasons.join(' · ') : 'Không có ghi nhận sai lệch.'],
          ['Sản lượng đang dùng', `Phiên bản ${data.volumeRevision}`],
          ['Bảng giá đang dùng', data.priceList],
          ...(preview ? [['Dữ liệu nguồn hiện hành', `Sản lượng phiên bản ${data.newVolumeRevision ?? '—'} · ${data.newPriceList ?? '—'}`] as [string, string]] : []),
        ]} />
      </PaymentCard>

      <PaymentCard title={preview ? 'Dòng dịch vụ (tạm tính)' : 'Dòng dịch vụ'}
        subtitle="Không nhập trực tiếp sản lượng và đơn giá; dòng thay đổi so với dữ liệu nguồn được tô sáng.">
        <DataTable columns={columns} rows={lines} rowKey={(l) => l.volumeLineId} emptyText="Bảng chưa có dòng nào."
          rowClassName={(l) => (preview && l.changed ? 'pay-row--warning' : undefined)} />
        {preview && data.newSubtotal !== null && data.newTaxAmount !== null && data.newTotalAmount !== null
          ? <PaymentTotals subtotal={data.newSubtotal} tax={data.newTaxAmount} total={data.newTotalAmount} />
          : <PaymentTotals subtotal={data.subtotal} tax={data.taxAmount} total={data.totalAmount} />}
      </PaymentCard>

      <div className="pay-actions">
        {preview
          ? <Button variant="secondary" disabled={busy} onClick={() => { setPreview(false); setError(''); }}>Hủy thay đổi</Button>
          : <ButtonLink to={ROUTES.paymentDetail(data.code)} variant="secondary">Quay lại</ButtonLink>}
        <Button disabled={busy || !canSave}
          onClick={() => run(() => paymentsApi.saveEdit(data.code, data.token), 'Đã lưu thay đổi',
            `${data.code} về Nháp. Xác nhận kết quả tính tiền rồi gửi đối soát sản lượng lại.`)}>
          {busy ? 'Đang lưu…' : 'Lưu thay đổi'}
        </Button>
      </div>

      {keeping && (
        <KeepDialog code={data.code} from={data.volumeRevision} to={data.newVolumeRevision} busy={busy} onClose={() => setKeeping(false)}
          onSubmit={(basis) => run(() => paymentsApi.keepSource(data.code, data.token, basis), 'Đã lưu kết luận không cần điều chỉnh',
            `${data.code} giữ nguyên số liệu và trạng thái.`)} />
      )}
    </>
  );
}

function KeepDialog({ code, from, to, busy, onClose, onSubmit }: {
  code: string; from: number; to: number | null; busy: boolean; onClose: () => void; onSubmit: (basis: string) => void;
}) {
  const [basis, setBasis] = useState('');
  const [touched, setTouched] = useState(false);
  return (
    <Dialog title="Kết luận không cần điều chỉnh" tone="info" width={520} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy} onClick={() => { setTouched(true); if (basis.trim()) onSubmit(basis.trim()); }}>Lưu kết luận</Button>
      </>}>
      <p>Áp dụng cho đối chiếu phiên bản {from} → {to ?? '—'} của {code}. Không có chênh lệch số tiền, thuế, tổng tiền.</p>
      <TextAreaField label="Căn cứ" required maxLength={2000} rows={3} value={basis}
        error={touched && !basis.trim() ? 'Nhập căn cứ kết luận không cần điều chỉnh.' : undefined}
        onChange={(e) => setBasis(e.target.value)} />
    </Dialog>
  );
}
