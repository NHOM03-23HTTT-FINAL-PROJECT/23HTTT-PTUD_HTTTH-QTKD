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
  PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentLinesTable, PaymentReconciliationCard, PaymentStatusBadge, PaymentSteps, PaymentTotals,
} from '../components/PaymentParts';
import type { PaymentDetail, PaymentStatus, PaymentVolumeResult } from '../types/payment';
import { paymentError } from '../utils/paymentFormat';
import { RevisionHistory } from './PaymentRevisionPage';

const REVISABLE: PaymentStatus[] = ['Submitted', 'Approved', 'Signing', 'Signed', 'Issued'];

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
  const volume = data.reconciliation.volume;
  const flagged = volume?.status === 'Discrepancy' ? volume.discrepancyLineIds : [];
  const withRevision = (REVISABLE.includes(data.status) || data.status === 'Revision') && can('payments.request-revision');
  const revision = useOutputRequest(
    (signal) => (withRevision ? paymentsApi.revision(data.code, signal) : Promise.resolve(null)), `${data.code}:${data.status}:${withRevision}`).result;
  const pendingRevision = revision?.requests.find((r) => r.status === 'Pending');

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

  async function sendVolume() {
    setBusy(true);
    setError('');
    try {
      setData(await paymentsApi.sendVolume(data.code));
      showToast({ title: 'Đã gửi yêu cầu xác nhận sản lượng', description: `${data.code} chờ Phòng Khai thác xác nhận.` });
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setBusy(false);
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
          {data.canEdit && can('payments.create') && (
            <ButtonLink to={ROUTES.paymentEdit(data.code)} variant="secondary">Chỉnh sửa</ButtonLink>
          )}
          {revision && (revision.canRequest || revision.requests.length > 0) && (
            <ButtonLink to={ROUTES.paymentRevision(data.code)} variant={revision.canAdjust ? 'primary' : 'secondary'}>
              {revision.canRequest ? 'Lập yêu cầu chỉnh sửa' : revision.canAdjust ? 'Lập bảng điều chỉnh' : 'Xem yêu cầu chỉnh sửa'}
            </ButtonLink>
          )}
          {data.canReconcile && can('payments.reconcile') && (
            <ButtonLink to={ROUTES.paymentReconcile(data.code)}>Đối soát đơn giá và số liệu</ButtonLink>
          )}
          {data.canSendVolume && can('payments.reconcile') && (
            <Button disabled={busy} onClick={sendVolume}>{busy ? 'Đang gửi…' : 'Gửi xác nhận sản lượng'}</Button>
          )}
        </div>
      </div>
      <PaymentSteps status={data.status} />

      {error && (
        <Alert tone="danger" title={draft ? 'Chưa xác nhận được kết quả tính tiền' : 'Chưa gửi được yêu cầu xác nhận sản lượng'}
          action={<Button variant="secondary" onClick={reload}>Tải lại</Button>}>
          {error}
        </Alert>
      )}
      {sourceChange && (
        <Alert tone="warning" title={sourceChange.periodUnlocked ? 'Kỳ sản lượng đang được mở khóa' : 'Dữ liệu nguồn đã thay đổi'}
          action={!sourceChange.periodUnlocked && data.canEdit && can('payments.create')
            ? <ButtonLink to={ROUTES.paymentEdit(data.code)} variant="secondary">Xem và xử lý</ButtonLink> : undefined}>
          {sourceChange.message}
        </Alert>
      )}
      {data.status === 'Revision' && !data.canEdit && (
        <Alert tone="info" title="Bảng đang Yêu cầu sửa">
          Chỉ người lập bảng ({data.createdBy}) được chỉnh sửa và trình duyệt lại bảng này.
        </Alert>
      )}
      {pendingRevision && (
        <Alert tone="warning" title="Đang có yêu cầu chỉnh sửa chờ Giám đốc duyệt">
          {pendingRevision.requestedBy} gửi lúc {formatDateTime(pendingRevision.requestedAt)}. Việc duyệt, ký và phát hành bảng tạm dừng đến khi có quyết định.
        </Alert>
      )}
      {data.warnings.map((w) => <Alert key={w.code} tone="warning" title="Lưu ý">{w.message}</Alert>)}
      {draft && !sourceChange && failed.length > 0 && (
        <Alert tone="danger" title="Chưa thể xác nhận kết quả tính tiền">{failed.map((c) => c.message).join('. ')}</Alert>
      )}

      {volume && <VolumeAlert volume={volume} />}

      <div className={draft ? undefined : 'pay-columns'}>
        <PaymentCard title="Nguồn dữ liệu">
          <PaymentFacts values={[
            ['Sản lượng', `Phiên bản ${source.volumeRevision}${source.lockedBy ? ` · khóa bởi ${source.lockedBy}` : ''}`],
            ['Thời điểm khóa', source.lockedAt ? formatDateTime(source.lockedAt) : null],
            ['Bảng giá', `${source.priceList} · hiệu lực từ ${source.priceListFrom.split('-').reverse().join('/')}`],
            ['Khách hàng', `${source.customerName} · MST ${source.taxCode}`],
            ['Người lập', `${data.createdBy} · ${formatDateTime(data.createdAt)}`],
          ]} />
        </PaymentCard>
        {!draft && <PaymentReconciliationCard reconciliation={data.reconciliation} />}
      </div>

      <PaymentCard title="Chi tiết dịch vụ" subtitle="Sản lượng và đơn giá lấy từ nguồn đã duyệt, không chỉnh sửa trực tiếp.">
        <PaymentLinesTable withAmount lines={data.lines.map((line) => ({ ...line, key: line.lineId, flagged: flagged.includes(line.lineId) }))} />
        <PaymentTotals subtotal={data.subtotal} tax={data.taxAmount} total={data.totalAmount} />
      </PaymentCard>

      {revision && revision.requests.length > 0 && (
        <RevisionHistory view={revision}
          download={(r) => paymentsApi.revisionFile(data.code, r.id, r.fileName!).catch((e) => setError(paymentError(e)))} />
      )}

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

function VolumeAlert({ volume }: { volume: PaymentVolumeResult }) {
  const at = (value: string | null) => (value ? formatDateTime(value) : '—');
  if (volume.status === 'Pending')
    return <Alert tone="success" title="Đã gửi yêu cầu xác nhận sản lượng">
      {volume.requestedBy} gửi lúc {at(volume.requestedAt)}. Bảng chờ Phòng Khai thác đối chiếu và xác nhận.
    </Alert>;
  if (volume.status === 'Confirmed')
    return <Alert tone="success" title="Phòng Khai thác đã xác nhận sản lượng">
      {volume.actorName} xác nhận lúc {at(volume.actedAt)} trên phiên bản sản lượng {volume.revision}.
    </Alert>;
  if (volume.status === 'Discrepancy')
    return <Alert tone="danger" title="Phòng Khai thác báo sai lệch sản lượng">
      {volume.actorName} báo lúc {at(volume.actedAt)}: {volume.note} Các dòng sai lệch được đánh dấu bên dưới; cần chỉnh sửa bảng rồi gửi lại.
    </Alert>;
  return <Alert tone="warning" title="Yêu cầu xác nhận sản lượng không còn hiệu lực">
    Kỳ sản lượng đã được khóa lại với phiên bản mới. Xử lý thay đổi dữ liệu nguồn rồi gửi lại yêu cầu.
  </Alert>;
}
