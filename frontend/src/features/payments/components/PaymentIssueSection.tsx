import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatDateTime, formatTime } from '@/utils/format';
import { newPaymentIdempotencyKey, paymentsApi } from '../api/paymentsApi';
import type { PaymentDeliveryView, PaymentDetail } from '../types/payment';
import { paymentError } from '../utils/paymentFormat';
import { PaymentCard } from './PaymentParts';

type PaymentIssueAlertsProps = {
  statement: PaymentDetail;
  canManage: boolean;
  canRequestRevision: boolean;
  onDeliveryUpdated: (delivery: PaymentDeliveryView) => void;
};

const signatureBlockerCodes = [
  'SIGNING_EVIDENCE_MISSING',
  'SIGNATURE_INVALID',
  'SIGNED_VERSION_MISMATCH',
  'SIGNING_SESSION_MISSING',
];

/**
 * SYS-PAY-09 · Các banner kiểm tra trước phát hành và trạng thái sau phát hành (Frames 09.2, 09.3, 09.4, 09.5, 09.6).
 */
export function PaymentIssueAlerts({ statement, canManage, canRequestRevision, onDeliveryUpdated }: PaymentIssueAlertsProps) {
  const { showToast } = useToast();
  const [retrying, setRetrying] = useState(false);
  const [retryError, setRetryError] = useState('');

  const issueCheck = statement.issueCheck;
  const delivery = statement.issueDelivery;

  async function handleRetryDelivery() {
    if (retrying) return;
    setRetrying(true);
    setRetryError('');
    try {
      const next = await paymentsApi.retryIssueDelivery(statement.code, newPaymentIdempotencyKey());
      onDeliveryUpdated(next);
      if (next.state === 'Sent') {
        showToast({
          title: 'Đã gửi lại bản phát hành cho khách hàng',
          description: `Bản phát hành ${statement.code} đã được gửi tới ${next.recipient}.`,
        });
      } else {
        showToast({
          title: 'Gửi lại bản phát hành chưa thành công',
          description: 'Hệ thống vẫn lưu trạng thái gửi lỗi để Kế toán thử gửi lại.',
        });
      }
    } catch (failure) {
      setRetryError(paymentError(failure));
    } finally {
      setRetrying(false);
    }
  }

  // Signed status alerts (09.2, 09.4, E3, E5)
  if (canManage && statement.status === 'Signed' && issueCheck && !issueCheck.canIssue) {
    const hasPendingRequest = issueCheck.blockers.some((b) => b.code === 'CHANGE_REQUEST_PENDING');
    if (hasPendingRequest) {
      // Frame 09.4: Pending change/cancellation request pauses issuance (E2.3)
      const req = statement.pendingChangeRequest;
      return (
        <Alert tone="warning" title="Tạm dừng phát hành bảng thanh toán (E2.3 / E2.1 / E6.1)">
          {req
            ? `Bảng đang có yêu cầu ${req.requestType === 'Cancellation' ? 'hủy' : 'chỉnh sửa'} do ${req.requestedBy} gửi lúc ${formatDateTime(req.requestedAt)} chờ Giám đốc duyệt (E2.3). Thao tác Xác nhận phát hành bị khóa cho đến khi yêu cầu chờ duyệt được xử lý xong.`
            : issueCheck.blockers.map((b) => b.message).join(' ')}
        </Alert>
      );
    }

    if (issueCheck.fileLoadError) return null;

    // Frame 09.2 / E5: Missing evidence, signature invalid, or signed snapshot mismatch -> keep Signed & guide to Change Request (SYS-PAY-14, A2)
    const needsChangeRequest = issueCheck.blockers.some((blocker) => signatureBlockerCodes.includes(blocker.code));
    return (
      <Alert
        tone="danger"
        title={needsChangeRequest ? 'Không thể phát hành – Bản đã ký chưa hợp lệ (E5)' : 'Không thể phát hành bảng thanh toán'}
        action={
          needsChangeRequest && canRequestRevision ? (
            <Link
              to={ROUTES.paymentRevision(statement.code)}
              className="alert__link"
            >
              Lập yêu cầu chỉnh sửa
            </Link>
          ) : undefined
        }
      >
        {issueCheck.blockers.map((b) => b.message).join(' ')}
      </Alert>
    );
  }

  // Issued status alerts (09.3, 09.5, 09.6)
  if (statement.status === 'Issued') {
    const adjustedRefs = statement.adjustedByStatements ?? [];
    const missingIssuedEvidence = issueCheck?.blockers.some((b) => b.code === 'ISSUED_FILE_EVIDENCE_MISSING') ?? false;

    return (
      <>
        {missingIssuedEvidence && (
          <Alert tone="warning" title="Thiếu bằng chứng bản phát hành lịch sử">
            Bản phát hành lịch sử này chưa có đủ tệp bản phát hành hoặc mã băm SHA-256 đã khóa nên không thể tải hoặc gửi lại. Các thông tin số liệu và trạng thái Phát hành vẫn được giữ nguyên để đối chiếu.
          </Alert>
        )}

        {retryError && (
          <Alert tone="danger" title="Không thể gửi lại bản phát hành">
            {retryError}
          </Alert>
        )}

        {delivery?.state === 'Failed' || delivery?.state === 'Pending' ? (
          // Frame 09.5: Issued & locked, but customer delivery failed or stalled in Pending (E7 · APR-07)
          <Alert
            tone="warning"
            title={
              delivery.state === 'Failed'
                ? `Đã phát hành ${statement.code} · Gửi email cho khách hàng thất bại (E7 · APR-07)`
                : `Đã phát hành ${statement.code} · Chưa hoàn tất gửi email cho khách hàng`
            }
            action={canManage && !missingIssuedEvidence ? (
              <button
                type="button"
                className="alert__link"
                disabled={retrying}
                onClick={handleRetryDelivery}
              >
                {retrying ? 'Đang gửi lại…' : 'Gửi lại bản phát hành'}
              </button>
            ) : undefined}
          >
            Bảng đã chuyển sang Phát hành (Issued) và khóa sửa trực tiếp
            {statement.issuedBy ? ` bởi ${statement.issuedBy}` : ''}
            {statement.issuedAt ? ` lúc ${formatDateTime(statement.issuedAt)}` : ''},{' '}
            {delivery.state === 'Failed'
              ? `nhưng chưa gửi được bản phát hành tới email khách hàng (${delivery.recipient}). Hệ thống đã ghi hàng đợi gửi lại.`
              : `nhưng email tới ${delivery.recipient} vẫn đang ở trạng thái chờ gửi. Bạn có thể bấm Gửi lại bản phát hành.`}
          </Alert>
        ) : statement.originalStatement ? (
          // Frame 09.6: Issued adjustment statement (A6)
          <Alert
            tone="success"
            title={`Đã phát hành bảng điều chỉnh ${statement.code} (A6)`}
            action={
              <Link to={ROUTES.paymentDetail(statement.originalStatement.code)} className="alert__link">
                Xem bảng gốc {statement.originalStatement.code}
              </Link>
            }
          >
            Đã ghi chú trên bảng gốc {statement.originalStatement.code} là &lsquo;Đã được điều chỉnh bởi {statement.code}&rsquo;. Toàn bộ số liệu, bản đã ký và lịch sử của bảng gốc {statement.originalStatement.code} được giữ nguyên bất biến (PAY-05).
          </Alert>
        ) : (
          // Frame 09.3: Standard Issued state
          <Alert tone="success" title={`Đã phát hành ${statement.code} (Issued)`}>
            {statement.issuedBy ? `Phát hành bởi ${statement.issuedBy}` : 'Đã phát hành'}
            {statement.issuedAt ? ` lúc ${formatDateTime(statement.issuedAt)}` : ''}
            {delivery?.state === 'Sent'
              ? ' · Đã gửi bản phát hành cho khách hàng.'
              : delivery?.recipient
                ? ` · Đang gửi bản phát hành tới ${delivery.recipient}.`
                : '.'}{' '}
            Số liệu và tệp ký bị khóa sửa trực tiếp (PAY-05).
          </Alert>
        )}

        {adjustedRefs.length > 0 && (
          <Alert tone="info" title="Bảng thanh toán gốc này đã có bảng điều chỉnh phát hành (A6)">
            Bảng thanh toán này vẫn giữ nguyên số liệu và tệp đã ký gốc, và đã được điều chỉnh bởi:{' '}
            {adjustedRefs.map((adj, idx) => (
              <span key={adj.id}>
                {idx > 0 ? ', ' : ''}
                <Link to={ROUTES.paymentDetail(adj.code)}>
                  <strong>{adj.code}</strong>
                </Link>
                {adj.issuedAt ? ` (phát hành ${formatDateTime(adj.issuedAt)})` : ''}
              </span>
            ))}
            .
          </Alert>
        )}
      </>
    );
  }

  return null;
}

type PaymentSignedInspectionSectionProps = {
  statement: PaymentDetail;
  canManage: boolean;
  onIssued: (updated: PaymentDetail) => void;
  onReload: () => void;
};

/**
 * SYS-PAY-09 · Khu vực kiểm tra bản đã ký, bảng đối chiếu chữ ký hai bên và nút Xác nhận phát hành (Frames 09.1, 09.2, 09.4).
 */
export function PaymentSignedInspectionSection({
  statement,
  canManage,
  onIssued,
  onReload,
}: PaymentSignedInspectionSectionProps) {
  const { showToast } = useToast();
  const [issuing, setIssuing] = useState(false);
  const [issueError, setIssueError] = useState('');
  const [openingFile, setOpeningFile] = useState(false);
  const [fileError, setFileError] = useState('');
  const [idemKey] = useState(() => newPaymentIdempotencyKey());
  const issueInFlight = useRef(false);

  if (statement.status !== 'Signed') return null;

  const check = statement.issueCheck;
  const signatures = check?.signatures ?? [];
  const canIssue = !!check?.canIssue && !!check.sessionId && !!check.signedFileId && !!check.signedFileSha256 && !fileError;
  const latestApprovedRound = statement.approval?.rounds.find((r) => r.result === 'Completed');

  async function handleSignedFile(download: boolean) {
    setOpeningFile(true);
    setFileError('');
    try {
      const { blob, name } = await paymentsApi.openSignedFile(statement.code, download, check?.signedFileId);
      const url = URL.createObjectURL(blob);
      if (download) {
        const link = document.createElement('a');
        link.href = url;
        link.download = name;
        document.body.appendChild(link);
        link.click();
        link.remove();
      } else window.open(url, '_blank', 'noopener,noreferrer');
      window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
    } catch (failure) {
      setFileError(paymentError(failure));
    } finally {
      setOpeningFile(false);
    }
  }

  async function handleConfirmIssue() {
    if (!canIssue || !check?.sessionId || !check.signedFileId || !check.signedFileSha256 || issueInFlight.current) return;
    issueInFlight.current = true;
    setIssuing(true);
    setIssueError('');
    try {
      const outcome = await paymentsApi.issue(
        statement.code,
        statement.version ?? check.version,
        check.sessionId,
        check.signedFileId,
        check.signedFileSha256,
        idemKey,
      );
      onIssued(outcome.statement);

      if (outcome.delivery?.state === 'Failed') {
        showToast({
          title: `Đã phát hành ${statement.code}`,
          description: 'Bảng đã khóa sửa, nhưng gửi email cho khách hàng gặp lỗi (E7). Bạn có thể bấm Gửi lại.',
        });
      } else {
        showToast({
          title: `Đã phát hành ${statement.code}`,
          description: outcome.delivery?.state === 'Sent'
            ? `${statement.code} đã khóa sửa trực tiếp và đã gửi bản phát hành cho khách hàng.`
            : `${statement.code} đã khóa sửa trực tiếp. Bản phát hành đang chờ gửi cho khách hàng.`,
        });
      }
    } catch (failure) {
      setIssueError(paymentError(failure));
    } finally {
      issueInFlight.current = false;
      setIssuing(false);
    }
  }

  const hasE5Blocker =
    !!check &&
    !check.fileLoadError &&
    check.blockers.some((blocker) => signatureBlockerCodes.includes(blocker.code));

  const fileSubtitle = check?.fileLoadError
    ? 'E3: Tạm thời không tải được tệp bản đã ký từ kho lưu trữ · Bảng giữ trạng thái Ký hoàn tất'
    : check?.matchesApprovedVersion
      ? `Đúng bản số liệu đã duyệt${latestApprovedRound ? ` (lượt #${latestApprovedRound.no})` : ''} · ${check?.signedFileName ?? `${statement.code}-da-ky`}`
      : 'Cảnh báo: Bản đã ký chưa khớp bản số liệu đã duyệt (E5)';

  return (
    <>
      <div className="signing-workspace__layout">
      <div className="signing-workspace__column">
      <section className="signing-workspace__section">
        <div className="signing-workspace__heading"><h2>Kết quả ký kết</h2></div>
        <div className="signing-workspace__parties">
          {(['company', 'customer'] as const).map(party => {
            const signature = signatures.find(item => item.party === party);
            return <div key={party}>
              <h3><Icon name={party === 'company' ? 'building' : 'users'} size={16} />
                {party === 'company' ? 'Bên công ty' : 'Bên khách hàng'}</h3>
              <StatusBadge label={signature ? signature.valid ? 'Hợp lệ' : 'Không hợp lệ' : 'Chưa có dữ liệu'}
                tone={signature ? signature.valid ? 'success' : 'danger' : 'neutral'} />
              <dl className="signing-workspace__facts signing-workspace__facts--stack">
                <div><dt>Người ký</dt><dd>{signature?.signerName || '—'}</dd></div>
                <div><dt>Thời điểm ký</dt><dd>{signature?.signedAt ? formatDateTime(signature.signedAt) : '—'}</dd></div>
                {signature?.detail && <div><dt>Bằng chứng ký</dt><dd>{signature.detail}</dd></div>}
              </dl>
            </div>;
          })}
        </div>
      </section>

      {!hasE5Blocker && (
        <PaymentCard title="Tài liệu đã ký" subtitle={fileSubtitle}>
          <div className="pay-file-row">
            <div className="pay-file-row__info">
              <Icon name="file" />
              <div>
                <p className="pay-file-row__name">{check?.signedFileName ?? `${statement.code}-da-ky`}</p>
                <p className="pay-file-row__meta">
                  {fileError || (check?.fileLoadError
                    ? 'Không thể tải tệp · vui lòng bấm Thử lại'
                    : check?.signedAt
                      ? `nhận lúc ${formatDateTime(check.signedAt)}`
                      : 'Chưa ghi nhận thời điểm nhận bản ký')}
                </p>
              </div>
            </div>

            {check?.fileLoadError ? (
              <Button variant="secondary" onClick={onReload}>
                Thử lại
              </Button>
            ) : (
              <div className="signing-workspace__file-actions">
                <Button variant="ghost" className="btn--icon" aria-label="Xem tài liệu" title="Xem tài liệu"
                  disabled={openingFile || !check?.signedFileId} onClick={() => void handleSignedFile(false)}><Icon name="eye" size={16} /></Button>
                <Button variant="ghost" className="btn--icon" aria-label="Tải tài liệu" title="Tải tài liệu"
                  disabled={openingFile || !check?.signedFileId} onClick={() => void handleSignedFile(true)}><span aria-hidden="true">↓</span></Button>
              </div>
            )}
          </div>
        </PaymentCard>
      )}

        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Lịch sử ký kết</h2></div>
          {signatures.some(signature => signature.signedAt) ? <ol className="contract-history">
            {[...signatures].sort((a, b) => (b.signedAt || '').localeCompare(a.signedAt || '')).map(signature => signature.signedAt && (
              <li key={signature.party}>
                <span className="contract-history__node"><Icon name="check" size={14} /></span>
                <time className="contract-history__time" dateTime={signature.signedAt}><strong>{formatTime(signature.signedAt)}</strong><span>{formatDate(signature.signedAt)}</span></time>
                <div className="contract-history__content"><strong>{signature.party === 'company' ? 'Công ty đã ký' : 'Khách hàng đã ký'}</strong></div>
                <span className="contract-history__meta">{signature.signerName || '—'}</span>
              </li>
            ))}
          </ol> : <p>Chưa có mốc thời gian ký.</p>}
        </section>
      </div>
      <aside className="signing-workspace__column" aria-label="Thông tin bổ trợ">
        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Phiên ký</h2></div>
          {check?.sessionId ? <dl className="signing-workspace__facts signing-workspace__facts--stack">
            <div><dt>Mã phiên</dt><dd>{check.sessionId}</dd></div>
            <div><dt>Phiên bản đã ký</dt><dd>{check.signedVersion ?? '—'}</dd></div>
          </dl> : <p>Chưa có thông tin phiên ký.</p>}
        </section>
      </aside>
      </div>
      {issueError && (
        <Alert
          tone="danger"
          title="Không thể phát hành bảng thanh toán"
          action={<Button variant="secondary" onClick={onReload}>Tải lại</Button>}
        >
          {issueError}
        </Alert>
      )}
      {canManage && <div className="pay-page-footer">
        <Button
          disabled={!canIssue || openingFile || issuing}
          onClick={handleConfirmIssue}
        >
          {issuing ? 'Đang phát hành…' : 'Xác nhận phát hành'}
        </Button>
      </div>}
    </>
  );
}
