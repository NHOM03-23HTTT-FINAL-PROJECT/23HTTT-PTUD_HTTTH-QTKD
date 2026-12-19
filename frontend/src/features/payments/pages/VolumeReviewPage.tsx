import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { notifyApprovalsChanged } from '@/features/contracts/api/approvalEvents';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentCard } from '../components/PaymentParts';
import type { PaymentVolumeLine, PaymentVolumeReview } from '../types/payment';
import { formatQuantity, paymentError, VOLUME_STATUS } from '../utils/paymentFormat';

export function VolumeReviewPage() {
  const code = useParams().code ?? '';
  return <VolumeReviewRecord code={code} />;
}

export function VolumeReviewRecord({ code, embedded = false }: { code: string; embedded?: boolean }) {
  const request = useOutputRequest((signal) => paymentsApi.volumeReview(code, signal), code, paymentError);
  return (
    <div className="pay-page">
      {!embedded && <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={ROUTES.volumeQueue}>Xác nhận sản lượng</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">{code}</span>
      </nav>}
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không tải được dữ liệu đối chiếu" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error} Chưa thể xác nhận cho đến khi tải được dữ liệu vận hành.
        </Alert>
      )}
      {!request.pending && request.result && <VolumeWorkspace key={code} initial={request.result} reload={request.retry} embedded={embedded} />}
    </div>
  );
}

function VolumeWorkspace({ initial, reload, embedded }: { initial: PaymentVolumeReview; reload: () => void; embedded: boolean }) {
  const { showToast } = useToast();
  const [data, setData] = useState(initial);
  const [reporting, setReporting] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { result } = data;
  const pending = result.status === 'Pending';
  const differing = data.lines.filter((l) => l.difference !== 0);
  const flagged = result.status === 'Discrepancy' ? result.discrepancyLineIds : differing.map((l) => l.lineId);

  async function run(action: () => Promise<PaymentVolumeReview>, title: string) {
    setBusy(true);
    setError('');
    try {
      setData(await action());
      setReporting(false);
      showToast({ title, description: `Đã thông báo cho Nhân viên Kế toán của ${data.code}.` });
      notifyApprovalsChanged();
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setBusy(false);
    }
  }

  const columns: Column<PaymentVolumeLine>[] = [
    { key: 'service', header: 'Dịch vụ', render: (l) => l.serviceName },
    { key: 'area', header: 'Khu vực', width: 120, render: (l) => l.areaCode ?? '—' },
    { key: 'unit', header: 'Đơn vị', width: 90, render: (l) => l.unit },
    { key: 'charged', header: 'SL tính phí', width: 120, align: 'end', render: (l) => formatQuantity(l.chargedQuantity) },
    {
      key: 'locked', header: `SL đã khóa (v${data.volumeRevision})`, width: 140, align: 'end',
      render: (l) => l.lockedQuantity === null ? '—' : formatQuantity(l.lockedQuantity),
    },
    {
      key: 'operational', header: 'Dữ liệu vận hành · chứng từ', width: 220,
      render: (l) => <><span>{formatQuantity(l.operationalQuantity)}</span><span className="pay-sub">{l.document ?? 'Không có chứng từ'}</span></>,
    },
    {
      key: 'difference', header: 'Chênh lệch', width: 110, align: 'end',
      render: (l) => l.difference === 0 ? '0' : <strong className="pay-missing">{l.difference > 0 ? '+' : ''}{formatQuantity(l.difference)}</strong>,
    },
  ];

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title">{embedded ? <h3>Kết quả đối chiếu</h3> : <h1>Xác nhận sản lượng {data.code}</h1>}<StatusBadge {...VOLUME_STATUS[result.status]} /></div>
          <p>{data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}</p>
        </div>
        <div className="page-header__actions">

          {pending && data.canAct && <>
            <Button variant="secondary" disabled={busy} onClick={() => setReporting(true)}>Báo sai lệch</Button>
            <Button disabled={busy || differing.length > 0}
              onClick={() => run(() => paymentsApi.confirmVolume(data.code, data.volumeRevision), 'Xác nhận sản lượng thành công')}>
              Xác nhận sản lượng
            </Button>
          </>}
        </div>
      </div>

      {error && (
        <Alert tone="danger" title="Chưa lưu được kết quả" action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>{error}</Alert>
      )}
      {data.blocker && <Alert tone="warning" title="Chưa thể xác nhận">{data.blocker}</Alert>}
      {pending && data.canAct && differing.length > 0 && (
        <Alert tone="warning" title={`${differing.length} dòng chênh lệch với dữ liệu vận hành`}>
          Không thể xác nhận khi còn chênh lệch. Kiểm tra các dòng được đánh dấu và chọn "Báo sai lệch".
        </Alert>
      )}
      {result.status === 'Confirmed' && (
        <Alert tone="success" title="Đã xác nhận sản lượng">
          {result.actorName} xác nhận lúc {result.actedAt ? formatDateTime(result.actedAt) : '—'} trên phiên bản {result.revision}.
        </Alert>
      )}
      {result.status === 'Discrepancy' && (
        <Alert tone="danger" title="Đã báo sai lệch">
          {result.actorName} báo lúc {result.actedAt ? formatDateTime(result.actedAt) : '—'}: {result.note}
        </Alert>
      )}

      <PaymentCard title="Yêu cầu xác nhận">
        <dl className="pay-facts">
          <div><dt>Kế toán gửi</dt><dd>{result.requestedBy ?? '—'}{result.requestedAt ? ` · ${formatDateTime(result.requestedAt)}` : ''}</dd></div>
          <div><dt>Phiên bản sản lượng</dt><dd>Phiên bản {data.volumeRevision}</dd></div>
        </dl>
      </PaymentCard>

      <PaymentCard title="Đối chiếu sản lượng" subtitle="Dữ liệu vận hành lấy từ dữ liệu khu vực mới nhất hoặc bản ghi sản lượng đã khóa.">
        <DataTable columns={columns} rows={data.lines} rowKey={(l) => l.lineId} emptyText="Bảng thanh toán chưa có dòng nào."
          rowClassName={(l) => flagged.includes(l.lineId) ? 'pay-row--danger' : undefined} />
      </PaymentCard>

      {reporting && (
        <ReportDialog lines={data.lines} preselected={differing.map((l) => l.lineId)} busy={busy} onClose={() => setReporting(false)}
          onSubmit={(note, lineIds) => run(() => paymentsApi.reportVolume(data.code, data.volumeRevision, note, lineIds), 'Đã báo sai lệch sản lượng')} />
      )}
    </>
  );
}

function ReportDialog({ lines, preselected, busy, onClose, onSubmit }: {
  lines: PaymentVolumeLine[];
  preselected: string[];
  busy: boolean;
  onClose: () => void;
  onSubmit: (note: string, lineIds: string[]) => void;
}) {
  const [selected, setSelected] = useState(preselected);
  const [note, setNote] = useState('');
  const [touched, setTouched] = useState(false);
  const noteError = touched && !note.trim() ? 'Nhập ghi chú sai lệch.' : undefined;
  const lineError = touched && selected.length === 0 ? 'Chọn ít nhất một dòng sai lệch.' : undefined;

  function submit() {
    setTouched(true);
    if (note.trim() && selected.length > 0) onSubmit(note.trim(), selected);
  }

  return (
    <Dialog title="Báo sai lệch sản lượng" tone="danger" width={560} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Quay lại</Button>
        <Button variant="danger" disabled={busy} onClick={submit}>{busy ? 'Đang gửi…' : 'Gửi báo sai lệch'}</Button>
      </>}>
      <fieldset className="pay-pick">
        <legend>Dòng sai lệch</legend>
        {lines.map((l) => (
          <label key={l.lineId}>
            <input type="checkbox" checked={selected.includes(l.lineId)}
              onChange={(e) => setSelected(e.target.checked ? [...selected, l.lineId] : selected.filter((id) => id !== l.lineId))} />
            <span>{l.serviceName}{l.areaCode ? ` · ${l.areaCode}` : ''}</span>
            {l.difference !== 0 && <span className="pay-missing">{l.difference > 0 ? '+' : ''}{formatQuantity(l.difference)}</span>}
          </label>
        ))}
        {lineError && <p className="pay-missing" role="alert">{lineError}</p>}
      </fieldset>
      <TextAreaField label="Ghi chú" required maxLength={2000} rows={4} value={note} error={noteError}
        placeholder="Mô tả sai lệch so với dữ liệu vận hành thực tế" onChange={(e) => setNote(e.target.value)} />
    </Dialog>
  );
}
