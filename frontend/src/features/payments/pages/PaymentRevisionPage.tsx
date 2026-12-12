import { type ReactNode, useId, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/customers/pages/CustomerPages.css';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentAdjustment, PaymentRevisionItem, PaymentRevisionLine, PaymentRevisionSource, PaymentRevisionView } from '../types/payment';
import { formatMoney, formatQuantity, PAYMENT_STATUS, paymentError } from '../utils/paymentFormat';

const MAX_TEXT = 2000;
const MAX_FILE = 20 * 1024 * 1024;
export const SOURCES: { value: PaymentRevisionSource; label: string }[] = [
  { value: 'Review', label: 'Kế toán tự rà soát' },
  { value: 'SourceChange', label: 'Cảnh báo dữ liệu nguồn thay đổi' },
  { value: 'SignedCheck', label: 'Kiểm tra bản đã ký' },
  { value: 'CustomerFeedback', label: 'Phản hồi của khách hàng' },
];
export const REQUEST_STATUS: Record<PaymentRevisionItem['status'], { label: string; tone: 'warning' | 'success' | 'danger' | 'neutral' }> = {
  Pending: { label: 'Chờ Giám đốc duyệt', tone: 'warning' },
  Approved: { label: 'Đã duyệt', tone: 'success' },
  Rejected: { label: 'Không duyệt', tone: 'danger' },
  Withdrawn: { label: 'Đã rút', tone: 'neutral' },
};
export const SIGNING = { Signing: 'Đang ký', PendingSend: 'Chờ gửi ký' } as const;

export function PaymentRevisionPage() {
  const code = useParams().code ?? '';
  const request = useOutputRequest(() => paymentsApi.revision(code), code);
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" code={code} />
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không tải được bảng thanh toán" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && <RevisionWorkspace key={code} initial={request.result} reload={request.retry} />}
    </div>
  );
}

function RevisionWorkspace({ initial, reload }: { initial: PaymentRevisionView; reload: () => void }) {
  const { showToast } = useToast();
  const navigate = useNavigate();
  const fileId = useId();
  const [data, setData] = useState(initial);
  const [source, setSource] = useState<PaymentRevisionSource | ''>(initial.sourceChange ? 'SourceChange' : '');
  const [selected, setSelected] = useState<string[]>(initial.lines.filter((l) => l.changed).map((l) => l.volumeLineId));
  const [description, setDescription] = useState('');
  const [reason, setReason] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [withdrawing, setWithdrawing] = useState<PaymentRevisionItem | null>(null);

  const fileError = file && file.size > MAX_FILE ? 'Tệp tối đa 20 MB.' : undefined;
  const chosen = data.lines.filter((l) => selected.includes(l.volumeLineId));
  const difference = chosen.reduce((sum, l) => sum + (l.newAmount === null ? 0 : l.newAmount - l.amount), 0);

  async function submit() {
    setTouched(true);
    if (!source || !description.trim() || !reason.trim() || fileError) return;
    setBusy(true);
    setError('');
    try {
      setData(await paymentsApi.requestRevision(data.code, { source, lineIds: selected, description: description.trim(), reason: reason.trim(), file }));
      showToast({ title: 'Gửi yêu cầu chỉnh sửa thành công', description: `${data.code} chờ Giám đốc duyệt; việc duyệt, ký và phát hành tạm dừng.` });
      setDescription(''); setReason(''); setFile(null); setTouched(false);
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setBusy(false);
    }
  }

  async function adjust() {
    setBusy(true);
    setError('');
    try {
      const view = await paymentsApi.adjust(data.code);
      const created = view.adjustments[0].code;
      showToast({ title: 'Đã lập bảng điều chỉnh', description: `${created} ở Nháp; kiểm tra số liệu rồi xác nhận kết quả tính tiền.` });
      navigate(ROUTES.paymentDetail(created));
    } catch (failure) {
      setError(paymentError(failure));
      setBusy(false);
    }
  }

  const adjustmentColumns: Column<PaymentAdjustment>[] = [
    { key: 'code', header: 'Mã bảng', width: 160, render: (a) => <Link to={ROUTES.paymentDetail(a.code)}>{a.code}</Link> },
    { key: 'ref', header: 'Tham chiếu', render: (a) => `Điều chỉnh ${data.code} · phiên bản sản lượng ${a.volumeRevision}` },
    { key: 'created', header: 'Lập lúc', width: 160, render: (a) => formatDateTime(a.createdAt) },
    { key: 'total', header: 'Tổng tiền (₫)', width: 150, align: 'end', render: (a) => formatMoney(a.totalAmount) },
    { key: 'status', header: 'Trạng thái', width: 150, render: (a) => <PaymentStatusBadge status={a.status} /> },
  ];

  const columns: Column<PaymentRevisionLine>[] = [
    {
      key: 'pick', header: '', width: 48,
      render: (l) => (
        <input type="checkbox" aria-label={`Chọn ${l.serviceName}`} disabled={!data.canRequest} checked={selected.includes(l.volumeLineId)}
          onChange={(e) => setSelected(e.target.checked ? [...selected, l.volumeLineId] : selected.filter((id) => id !== l.volumeLineId))} />
      ),
    },
    {
      key: 'service', header: 'Dịch vụ',
      render: (l) => <><span>{l.serviceName}</span>{l.areaCode && <span className="pay-sub">{l.areaCode}</span>}</>,
    },
    { key: 'quantity', header: 'Sản lượng trên bảng', width: 150, align: 'end', render: (l) => formatQuantity(l.quantity) },
    { key: 'price', header: 'Đơn giá (₫)', width: 130, align: 'end', render: (l) => formatMoney(l.unitPrice) },
    { key: 'amount', header: 'Thành tiền (₫)', width: 150, align: 'end', render: (l) => formatMoney(l.amount) },
    ...(data.sourceChange ? [
      { key: 'newQ', header: 'Sản lượng nguồn mới', width: 150, align: 'end' as const, render: (l: PaymentRevisionLine) => (l.changed && l.newQuantity !== null ? formatQuantity(l.newQuantity) : '—') },
      { key: 'diff', header: 'Chênh lệch (₫)', width: 140, align: 'end' as const, render: (l: PaymentRevisionLine) => (l.changed && l.newAmount !== null ? formatMoney(l.newAmount - l.amount) : '—') },
    ] : []),
  ];

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title"><h1>{data.canRequest ? 'Lập yêu cầu chỉnh sửa' : 'Yêu cầu chỉnh sửa'}</h1><PaymentStatusBadge status={data.status} /></div>
          <p>{data.code} · {data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}</p>
        </div>
        <div className="page-header__actions">
          {data.blockerKind === 'Editable' && <ButtonLink to={ROUTES.paymentEdit(data.code)}>Chỉnh sửa bảng thanh toán</ButtonLink>}
          {data.canAdjust && <Button disabled={busy} onClick={adjust}>{busy ? 'Đang lập…' : 'Lập số liệu bảng điều chỉnh'}</Button>}
          {data.blockerKind === 'Adjustment' && data.adjustmentCode && (
            <ButtonLink to={ROUTES.paymentDetail(data.adjustmentCode)}>Mở bảng điều chỉnh {data.adjustmentCode}</ButtonLink>
          )}
        </div>
      </div>

      {data.blocker && (data.blockerKind === 'Adjust'
        ? <Alert tone="success" title="Giám đốc đã duyệt yêu cầu chỉnh sửa">{data.blocker}</Alert>
        : data.blockerKind === 'Pending'
          ? <Alert tone="warning" title="Đang có yêu cầu chờ duyệt">{data.blocker}</Alert>
          : <Alert tone="danger" title="Không lập được yêu cầu chỉnh sửa">{data.blocker}</Alert>)}
      {error && (
        <Alert tone="danger" title="Chưa thực hiện được" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>{error}</Alert>
      )}
      {data.sourceChange && data.canRequest && (
        <Alert tone="warning" title="Dữ liệu nguồn đã thay đổi">
          {data.sourceChange.message} Các dòng bị ảnh hưởng đã được chọn sẵn kèm giá trị cũ, giá trị mới và chênh lệch.
        </Alert>
      )}
      {data.signed && data.canRequest && (
        <Alert tone="info" title="Bảng đã ký">
          Nội dung đã ký được giữ nguyên; nếu yêu cầu được duyệt, phần chênh lệch được xử lý bằng bảng điều chỉnh.
          {chosen.length > 0 && difference !== 0 && ` Chênh lệch dự kiến: ${difference > 0 ? '+' : ''}${formatMoney(difference)} ₫.`}
        </Alert>
      )}

      <PaymentCard title="Bảng gốc">
        <PaymentFacts values={[
          ['Bảng thanh toán', data.code],
          ['Trạng thái', PAYMENT_STATUS[data.status].label],
          ['Tổng tiền', `${formatMoney(data.totalAmount)} ₫`],
          ['Bước duyệt đang chạy', data.step ? `${data.step.stepName} · ${data.step.assignee ?? 'Chờ phân công'}` : 'Không có'],
          ['Phiên ký đang chạy', data.signing
            ? `${SIGNING[data.signing.status]} · gửi lúc ${formatDateTime(data.signing.sentAt)} · chờ ${data.signing.customerSignerName}` : 'Không có'],
        ]} />
      </PaymentCard>

      {data.adjustments.length > 0 && (
        <PaymentCard title={`Bảng điều chỉnh của ${data.code}`}>
          <DataTable columns={adjustmentColumns} rows={data.adjustments} rowKey={(a) => a.code} emptyText="Chưa có bảng điều chỉnh." />
        </PaymentCard>
      )}

      {data.canRequest && (
        <>
          <PaymentCard title="Dòng dịch vụ cần chỉnh" subtitle="Chọn các dòng liên quan đến sai sót (không bắt buộc).">
            <DataTable columns={columns} rows={data.lines} rowKey={(l) => l.volumeLineId} emptyText="Bảng chưa có dòng nào."
              rowClassName={(l) => (l.changed ? 'pay-row--warning' : undefined)} />
          </PaymentCard>

          <PaymentCard title="Nội dung yêu cầu">
            <SelectField label="Nguồn phát hiện" required placeholder="Chọn nguồn phát hiện" options={SOURCES} value={source}
              error={touched && !source ? 'Chọn nguồn phát hiện sai sót.' : undefined} onChange={(v) => setSource(v as PaymentRevisionSource)} />
            <TextAreaField label="Mô tả sai sót" required rows={4} maxLength={MAX_TEXT} value={description}
              error={touched && !description.trim() ? 'Nhập nội dung sai sót.' : undefined} hint={`${description.length}/${MAX_TEXT} ký tự`}
              onChange={(e) => setDescription(e.target.value)} />
            <TextAreaField label="Lý do điều chỉnh" required rows={3} maxLength={MAX_TEXT} value={reason}
              error={touched && !reason.trim() ? 'Nhập lý do chỉnh sửa.' : undefined} hint={`${reason.length}/${MAX_TEXT} ký tự`}
              onChange={(e) => setReason(e.target.value)} />
            <div className="pay-file">
              <span><strong>{file ? file.name : 'Tệp căn cứ (không bắt buộc)'}</strong>
                <small> {file ? `${Math.ceil(file.size / 1024)} KB` : 'PDF, Office, ảnh hoặc email, tối đa 20 MB'}</small></span>
              <input id={fileId} className="visually-hidden" type="file" accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png,.eml,.msg"
                onChange={(e) => { setFile(e.target.files?.[0] ?? null); e.target.value = ''; }} />
              <label htmlFor={fileId} className="btn btn--secondary">{file ? 'Chọn tệp khác' : 'Chọn tệp'}</label>
              {file && <Button variant="secondary" onClick={() => setFile(null)}>Bỏ tệp</Button>}
            </div>
            {fileError && <p className="pay-missing" role="alert">{fileError}</p>}
          </PaymentCard>

          <div className="pay-actions">
            <ButtonLink to={ROUTES.paymentDetail(data.code)} variant="secondary">Hủy</ButtonLink>
            <Button disabled={busy} onClick={submit}>{busy ? 'Đang gửi…' : 'Gửi yêu cầu'}</Button>
          </div>
        </>
      )}

      <RevisionHistory view={data} onWithdraw={setWithdrawing}
        download={(r) => paymentsApi.revisionFile(data.code, r.id, r.fileName!).catch((e) => setError(paymentError(e)))} />

      {withdrawing && (
        <WithdrawDialog code={data.code} request={withdrawing} onClose={() => setWithdrawing(null)}
          onDone={(view) => {
            setWithdrawing(null);
            setData(view);
            showToast({ title: 'Đã rút yêu cầu chỉnh sửa', description: `${data.code} tiếp tục quy trình hiện tại.` });
          }}
          onFailed={(message) => { setWithdrawing(null); setError(message); }} />
      )}
    </>
  );
}

export function RevisionHistory({ view, download, onWithdraw }: {
  view: PaymentRevisionView; download: (request: PaymentRevisionItem) => void; onWithdraw?: (request: PaymentRevisionItem) => void;
}) {
  return (
    <PaymentCard title="Yêu cầu chỉnh sửa">
      {view.requests.length === 0 ? <p className="pay-empty">Chưa có yêu cầu chỉnh sửa.</p> : (
        <ol className="pay-requests">
          {view.requests.map((r) => {
            const facts: [string, ReactNode][] = [
              ['Nguồn phát hiện', SOURCES.find((s) => s.value === r.source)?.label ?? r.source],
              ['Trạng thái bảng lúc gửi', r.statementStatus ? PAYMENT_STATUS[r.statementStatus].label : '—'],
              ['Mô tả sai sót', r.description],
              ['Lý do điều chỉnh', r.reason],
              ['Dòng dịch vụ', r.lineIds.length
                ? view.lines.filter((l) => r.lineIds.includes(l.volumeLineId)).map((l) => l.serviceName).join(', ') : 'Không chọn'],
              ['Tệp căn cứ', r.fileName ? <button type="button" className="pay-link" onClick={() => download(r)}>{r.fileName}</button> : 'Không có'],
            ];
            if (r.decidedAt) facts.push(['Quyết định', `${r.decidedBy} · ${formatDateTime(r.decidedAt)}\n${r.comment}`]);
            if (r.withdrawnAt) facts.push(['Rút yêu cầu', `${formatDateTime(r.withdrawnAt)}\n${r.withdrawnReason}`]);
            return (
              <li key={r.id} className="pay-request">
                <div className="pay-request__head">
                  <StatusBadge label={REQUEST_STATUS[r.status].label} tone={REQUEST_STATUS[r.status].tone} />
                  <span>{r.requestedBy} gửi lúc {formatDateTime(r.requestedAt)}</span>
                  {r.canWithdraw && onWithdraw && (
                    <div className="pay-actions"><Button variant="secondary" onClick={() => onWithdraw(r)}>Rút yêu cầu</Button></div>
                  )}
                </div>
                <PaymentFacts rows values={facts} />
              </li>
            );
          })}
        </ol>
      )}
    </PaymentCard>
  );
}

function WithdrawDialog({ code, request, onClose, onDone, onFailed }: {
  code: string; request: PaymentRevisionItem; onClose: () => void; onDone: (view: PaymentRevisionView) => void; onFailed: (message: string) => void;
}) {
  const [reason, setReason] = useState('');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  async function submit() {
    setTouched(true);
    if (!reason.trim()) return;
    setBusy(true);
    try { onDone(await paymentsApi.withdrawRevision(code, request.id, reason.trim())); }
    catch (e) { onFailed(paymentError(e)); }
  }
  return (
    <Dialog title="Rút yêu cầu chỉnh sửa" tone="warning" width={520} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Đóng</Button>
        <Button disabled={busy} onClick={submit}>{busy ? 'Đang rút…' : 'Rút yêu cầu'}</Button>
      </>}>
      <p>Yêu cầu gửi lúc {formatDateTime(request.requestedAt)} sẽ chuyển sang Đã rút; việc duyệt, ký và phát hành bảng được tiếp tục.</p>
      <TextAreaField label="Lý do rút" required rows={3} maxLength={MAX_TEXT} value={reason}
        error={touched && !reason.trim() ? 'Nhập lý do rút yêu cầu.' : undefined} onChange={(e) => setReason(e.target.value)} />
    </Dialog>
  );
}
