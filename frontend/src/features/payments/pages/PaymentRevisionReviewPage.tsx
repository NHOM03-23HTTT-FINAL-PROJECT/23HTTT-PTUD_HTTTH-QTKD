import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { ROUTES } from '@/constants/routes';
import '@/features/customers/pages/CustomerPages.css';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentCard, PaymentFacts, PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentRevisionView } from '../types/payment';
import { formatMoney, PAYMENT_STATUS, paymentError } from '../utils/paymentFormat';
import { RevisionHistory, SIGNING, SOURCES } from './PaymentRevisionPage';

const MAX_TEXT = 2000;

export function PaymentRevisionReviewPage() {
  const code = useParams().code ?? '';
  const request = useOutputRequest(() => paymentsApi.revisionReview(code), code);
  return (
    <div className="pay-page">
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Thanh toán</span>
        <span className="breadcrumb__separator">/</span>
        <Link to={ROUTES.paymentRevisionRequests}>Yêu cầu chỉnh sửa chờ duyệt</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">{code}</span>
      </nav>
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert tone="danger" title="Không tải được yêu cầu chỉnh sửa" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && <Review key={code} initial={request.result} reload={request.retry} />}
    </div>
  );
}

function Review({ initial, reload }: { initial: PaymentRevisionView; reload: () => void }) {
  const { showToast } = useToast();
  const [data, setData] = useState(initial);
  const [comment, setComment] = useState('');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [rejecting, setRejecting] = useState(false);
  const [signedNotice, setSignedNotice] = useState('');

  const current = data.requests.find((r) => r.status === 'Pending');
  const latest = current ?? data.requests[0];
  const lines = latest ? data.lines.filter((l) => latest.lineIds.includes(l.volumeLineId)) : [];
  const download = (id: string, name: string) => paymentsApi.reviewFile(data.code, id, name).catch((e) => setError(paymentError(e)));

  async function decide(approve: boolean, text: string, confirmSigned = false) {
    if (!current) return;
    setBusy(true);
    setError('');
    try {
      const view = await paymentsApi.decideRevision(data.code, current.id, approve, text, confirmSigned);
      setData(view);
      setRejecting(false);
      setSignedNotice('');
      showToast(approve
        ? { title: 'Duyệt yêu cầu chỉnh sửa thành công', description: view.signed ? 'Kế toán được thông báo lập bảng điều chỉnh.' : `${view.code} chuyển sang Yêu cầu sửa.` }
        : { title: 'Đã không duyệt yêu cầu chỉnh sửa', description: `${view.code} giữ nguyên trạng thái; Kế toán được thông báo.` });
    } catch (failure) {
      setRejecting(false);
      if (failure instanceof ApiError && failure.code === 'STATEMENT_SIGNED') setSignedNotice(paymentError(failure));
      else { setError(paymentError(failure)); if (failure instanceof ApiError && failure.status === 409) reload(); }
    } finally {
      setBusy(false);
    }
  }

  function approve() {
    setTouched(true);
    if (comment.trim()) void decide(true, comment.trim());
  }

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title"><h1>Yêu cầu chỉnh sửa {data.code}</h1><PaymentStatusBadge status={data.status} /></div>
          <p>
            {data.customerName} · {data.contractCode} · Kỳ {formatPeriod(data.billingPeriod)}
            {latest && ` · lập bởi ${latest.requestedBy} ${formatDateTime(latest.requestedAt)}`}
          </p>
        </div>
      </div>

      {error && <Alert tone="danger" title="Chưa ghi nhận được quyết định">{error}</Alert>}
      {!current && latest && latest.status !== 'Withdrawn' && (
        <Alert tone={latest.status === 'Approved' ? 'success' : 'info'} title={latest.status === 'Approved' ? 'Đã duyệt yêu cầu chỉnh sửa' : 'Đã không duyệt yêu cầu chỉnh sửa'}>
          {latest.decidedBy} · {latest.decidedAt && formatDateTime(latest.decidedAt)} · "{latest.comment}".
          {latest.status === 'Approved' && (data.signed ? ' Bảng đã ký được giữ nguyên; Kế toán lập bảng điều chỉnh.' : ' Bảng chuyển sang Yêu cầu sửa để Kế toán chỉnh sửa.')}
        </Alert>
      )}
      {!current && (!latest || latest.status === 'Withdrawn') && (
        <Alert tone="info" title="Không có yêu cầu chờ duyệt">Yêu cầu chỉnh sửa của bảng này đã được rút hoặc chưa được gửi.</Alert>
      )}
      {current && data.sourceChange && <Alert tone="warning" title="Dữ liệu nguồn đã thay đổi">{data.sourceChange.message}</Alert>}

      {latest && (
        <PaymentCard title="Nội dung yêu cầu">
          <PaymentFacts values={[
            ['Nguồn phát hiện', SOURCES.find((s) => s.value === latest.source)?.label ?? latest.source],
            ['Trạng thái bảng', `${PAYMENT_STATUS[data.status].label} · ${formatMoney(data.totalAmount)} ₫`
              + (latest.statementStatus && latest.statementStatus !== data.status ? ` (lúc gửi: ${PAYMENT_STATUS[latest.statementStatus].label})` : '')],
            ['Bước duyệt đang chạy', data.step ? `${data.step.stepName} · ${data.step.assignee ?? 'Chờ phân công'}` : 'Không có'],
            ['Phiên ký đang chạy', data.signing
              ? `${SIGNING[data.signing.status]} · gửi lúc ${formatDateTime(data.signing.sentAt)} · chờ ${data.signing.customerSignerName}` : 'Không có'],
            ['Tệp căn cứ', latest.fileName
              ? <button type="button" className="pay-link" onClick={() => download(latest.id, latest.fileName!)}>{latest.fileName}</button> : 'Không có'],
          ]} />
          <PaymentFacts rows values={[
            ['Mô tả sai sót', latest.description],
            ['Lý do điều chỉnh', latest.reason],
            ['Dòng dịch vụ', lines.length ? lines.map((l) => l.serviceName).join(', ') : 'Không chọn'],
            ['Xử lý bảng khi duyệt', data.signed ? 'Giữ nguyên nội dung đã ký, Kế toán lập bảng điều chỉnh' : 'Dừng quy trình, chuyển sang Yêu cầu sửa'],
          ]} />
        </PaymentCard>
      )}

      {current && (
        <PaymentCard title="Quyết định của Giám đốc">
          <TextAreaField label="Ý kiến" required rows={3} maxLength={MAX_TEXT} value={comment} hint={`${comment.length}/${MAX_TEXT} ký tự`}
            error={touched && !comment.trim() ? 'Nhập ý kiến duyệt.' : undefined} onChange={(e) => setComment(e.target.value)} />
          <div className="pay-actions">
            <Button variant="danger" disabled={busy} onClick={() => setRejecting(true)}>Không duyệt</Button>
            <Button disabled={busy} onClick={approve}>{busy ? 'Đang ghi nhận…' : 'Duyệt yêu cầu chỉnh sửa'}</Button>
          </div>
        </PaymentCard>
      )}

      <RevisionHistory view={data} download={(r) => download(r.id, r.fileName!)} />

      {rejecting && <RejectDialog code={data.code} busy={busy} onClose={() => setRejecting(false)} onConfirm={(reason) => decide(false, reason)} />}
      {signedNotice && (
        <Dialog title="Bảng đã ký hoàn tất" tone="warning" width={520} onClose={() => { if (!busy) setSignedNotice(''); }}
          actions={<>
            <Button variant="secondary" disabled={busy} onClick={() => setSignedNotice('')}>Đóng</Button>
            <Button disabled={busy} onClick={() => decide(true, comment.trim(), true)}>{busy ? 'Đang ghi nhận…' : 'Vẫn duyệt'}</Button>
          </>}>
          <p>{signedNotice}</p>
        </Dialog>
      )}
    </>
  );
}

function RejectDialog({ code, busy, onClose, onConfirm }: { code: string; busy: boolean; onClose: () => void; onConfirm: (reason: string) => void }) {
  const [reason, setReason] = useState('');
  const [touched, setTouched] = useState(false);
  return (
    <Dialog title={`Không duyệt yêu cầu chỉnh sửa ${code}?`} tone="danger" width={520} onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button variant="danger" disabled={busy} onClick={() => { setTouched(true); if (reason.trim()) onConfirm(reason.trim()); }}>
          {busy ? 'Đang ghi nhận…' : 'Không duyệt'}
        </Button>
      </>}>
      <p>Bảng {code} giữ nguyên trạng thái; Kế toán được thông báo.</p>
      <TextAreaField label="Lý do" required rows={3} maxLength={MAX_TEXT} value={reason}
        error={touched && !reason.trim() ? 'Nhập lý do không duyệt.' : undefined} onChange={(e) => setReason(e.target.value)} />
    </Dialog>
  );
}
