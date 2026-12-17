import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { PaymentAlert as Alert } from '@/features/payments/components/PaymentFeedback';
import { Dialog } from '@/components/feedback/Dialog';
import { usePaymentToast as useToast } from '@/features/payments/components/PaymentFeedback';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { PAYMENT_ASSIGNMENT_QUERY, ROUTES } from '@/constants/routes';
import { contractOrigin } from '@/features/contracts/components/ContractOrigin';
import { SigningMilestones } from '@/features/contracts/components/SigningMilestones';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import {
  PaymentApprovalAlerts,
  PaymentDecisionCard,
  PaymentOpinionsCard,
  PaymentRouteCard,
  PaymentSubmissionNoteCard,
} from '../components/PaymentApprovalSection';
import { PaymentIssueAlerts, PaymentSignedInspectionSection } from '../components/PaymentIssueSection';
import {
  PaymentBreadcrumb,
  PaymentCard,
  PaymentChecklist,
  PaymentFacts,
  PaymentLinesTable,
  PaymentStatusBadge,
  PaymentSteps,
  PaymentTotals,
} from '../components/PaymentParts';
import { PaymentSubmitDialog } from '../components/PaymentSubmitDialog';
import { PaymentAssignmentDialog, PaymentSendSigningDialog } from '../components/PaymentWorkflowActions';
import type { PaymentApprovalReconciliationSummary, PaymentDetail, PaymentStatus, PaymentVolumeResult } from '../types/payment';
import { paymentError, paymentStepDepartment, SUBMIT_ROUTE_BLOCKER_CODES } from '../utils/paymentFormat';
import { RevisionHistory } from './PaymentRevisionPage';

const REVISABLE: PaymentStatus[] = ['Submitted', 'Approved', 'Signing', 'Signed', 'Issued'];
// Statuses a cancellation request may still stop; issued, rejected and cancelled statements are final.
const CANCELLABLE: PaymentStatus[] = ['Draft', 'Calculated', 'Reconciled', 'Submitted', 'Revision', 'Approved', 'Signing', 'Signed'];

export function PaymentDetailPage() {
  const code = useParams().code ?? '';
  const { key, state } = useLocation();
  const request = useOutputRequest(() => paymentsApi.get(code), `${code}:${key}`);
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" code={code} contract={contractOrigin(state)} />
      {request.pending && <p role="status">Đang tải dữ liệu…</p>}
      {!request.pending && request.error && (
        <Alert
          tone="danger"
          title="Không tải được bảng thanh toán"
          action={
            <Button variant="secondary" onClick={request.retry}>
              Thử lại
            </Button>
          }
        >
          {request.error}
        </Alert>
      )}
      {!request.pending && request.result && (
        <PaymentWorkspace key={code} initial={request.result} reload={request.retry} />
      )}
    </div>
  );
}

function PaymentWorkspace({ initial, reload }: { initial: PaymentDetail; reload: () => void }) {
  const { user, can } = useAuth();
  const { showToast } = useToast();
  const [searchParams, setSearchParams] = useSearchParams();
  const [data, setData] = useState(initial);
  const [confirming, setConfirming] = useState(false);
  const [submitOpen, setSubmitOpen] = useState(false);
  const [sendSigningOpen, setSendSigningOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const [error, setError] = useState('');
  const routeSectionRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!['Submitted', 'Approved', 'Signing', 'Signed'].includes(data.status)) return;
    const controller = new AbortController();
    let refreshing = false;

    async function refreshOnReturn() {
      if (document.visibilityState !== 'visible' || refreshing) return;
      refreshing = true;
      try {
        const updated = await paymentsApi.get(data.code, controller.signal);
        if (!controller.signal.aborted) setData(updated);
      } catch (failure) {
        if (!controller.signal.aborted) setError(paymentError(failure));
      } finally {
        refreshing = false;
      }
    }

    window.addEventListener('focus', refreshOnReturn);
    document.addEventListener('visibilitychange', refreshOnReturn);
    return () => {
      controller.abort();
      window.removeEventListener('focus', refreshOnReturn);
      document.removeEventListener('visibilitychange', refreshOnReturn);
    };
  }, [data.code, data.status]);

  const { sourceChange } = data;
  const draft = data.status === 'Draft';
  const trackingSigning = data.status === 'Approved' || data.status === 'Signing' || data.status === 'Signed';
  const failed = data.checks.filter((c) => !c.passed);
  const blocked = !!sourceChange || failed.length > 0;
  const isCreator = !data.createdById || user?.id === data.createdById;
  const canCreatePayments = can('payments.create');
  // Any accounting user holding the grant may ask to cancel an unissued statement; the cancellation page enforces their scope.
  const canRequestCancellation = can('payments.cancel') && CANCELLABLE.includes(data.status) && !data.approval?.canDecide;
  const role = user?.primaryRole.code;
  const canSendSigning = data.status === 'Approved' && can('payments.view') &&
    (role === 'NV_KTOAN' || role === 'TP_KTOAN') && user?.id === data.createdById;
  const submitBlockers = data.approval?.submitBlockers ?? [];
  // Thiếu người xử lý bước đầu (KTT / ứng viên kế toán / lãnh đạo BGD) được giải thích trong bản xem trước (04.2).
  const submitBlockedByChecks = !!data.approval && !data.approval.canSubmit &&
    (submitBlockers.length === 0 || submitBlockers.some((blocker) => !SUBMIT_ROUTE_BLOCKER_CODES.has(blocker.code)));
  const latestRound = data.approval?.rounds[0];

  const isBoardUser = user?.roles.some((r) => r === 'GD' || r === 'TGD') ?? false;
  const activeStep = latestRound?.steps.find((s) => s.state === 'InProgress' || s.state === 'WaitingAssignment');
  const activeDept = activeStep ? paymentStepDepartment(activeStep) : null;

  // Read-only approver view (Frame 05.5): Board viewing while accounting step is still active, or any non-assignee viewing an assigned step
  const isReadOnlyApproverView =
    data.status === 'Submitted' &&
    !data.approval?.canDecide &&
    ((isBoardUser && (activeDept === 'KTOAN' || (activeDept === 'BGD' && !!activeStep?.assigneeId && activeStep.assigneeId !== user?.id))) ||
      (!isCreator && !!activeStep?.assigneeId && activeStep.assigneeId !== user?.id));
  const volume = data.reconciliation.volume;
  const assignmentOpen = data.approval?.canAssign && searchParams.get(PAYMENT_ASSIGNMENT_QUERY) === '1';
  const withRevision = (REVISABLE.includes(data.status) || data.status === 'Revision') && can('payments.request-revision');
  const revision = useOutputRequest(
    (signal) => (withRevision ? paymentsApi.revision(data.code, signal) : Promise.resolve(null)), `${data.code}:${data.status}:${withRevision}`).result;
  const pendingRevision = revision?.requests.find((r) => r.status === 'Pending');

  function setAssignmentOpen(open: boolean) {
    setSearchParams((current) => {
      const next = new URLSearchParams(current);
      if (open) next.set(PAYMENT_ASSIGNMENT_QUERY, '1');
      else next.delete(PAYMENT_ASSIGNMENT_QUERY);
      return next;
    }, { replace: true });
  }

  async function confirm() {
    setBusy(true);
    setError('');
    try {
      setData(await paymentsApi.confirm(data.code));
      showToast({
        title: 'Đã xác nhận kết quả tính tiền',
        description: `${data.code} chuyển sang Đã tính tiền.`,
      });
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setBusy(false);
      setConfirming(false);
    }
  }

  async function handleDownloadIssuedFile() {
    setDownloading(true);
    setError('');
    try {
      const { blob, name } = await paymentsApi.openSignedFile(data.code, true, data.issueCheck?.signedFileId);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = name;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 30_000);
    } catch (failure) {
      setError(paymentError(failure));
    } finally {
      setDownloading(false);
    }
  }

  function scrollToApprovalProgress() {
    routeSectionRef.current?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }

  const periodText = formatPeriod(data.billingPeriod);
  const headerSubtitle = computeHeaderSubtitle(data, periodText);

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
    <div className={draft || data.status === 'Calculated' ? 'pay-page' : 'pay-page pay-workflow'}>
      <div className="page-header">
        <div className="page-header__title">
          <div className="pay-title">
            <h1>
              {data.code} · {data.customerName}
            </h1>
            <PaymentStatusBadge status={data.status} />
            {data.originalStatement && <StatusBadge label="Bảng điều chỉnh" tone="info" />}
          </div>
          <p>{headerSubtitle}</p>
        </div>

        <div className="page-header__actions">
          {data.approval?.canAssign && (
            <Button onClick={() => setAssignmentOpen(true)}>Phân công</Button>
          )}
          {draft && canCreatePayments && (
            <>
              <ButtonLink to={ROUTES.payments} variant="secondary">
                Hủy
              </ButtonLink>
              <Button disabled={busy || blocked} onClick={() => setConfirming(true)}>
                Xác nhận kết quả tính tiền
              </Button>
            </>
          )}

          {data.status === 'Reconciled' && canCreatePayments && isCreator && (
            <>
              {submitBlockedByChecks && (
                <Button variant="secondary" onClick={reload}>
                  Đối soát lại
                </Button>
              )}
              <Button
                disabled={busy || submitBlockedByChecks}
                title={
                  submitBlockedByChecks
                    ? data.approval?.submitBlockers.map((b) => b.message).join(' ')
                    : undefined
                }
                onClick={() => setSubmitOpen(true)}
              >
                Trình duyệt
              </Button>
            </>
          )}

          {data.status === 'Submitted' && !isReadOnlyApproverView && (
            <>
              <Button variant="secondary" onClick={scrollToApprovalProgress}>
                Tiến độ phê duyệt
              </Button>
            </>
          )}

          {data.status === 'Rejected' && (
            <>
              <Button variant="secondary" onClick={scrollToApprovalProgress}>
                Lịch sử phê duyệt
              </Button>
              {canCreatePayments && <ButtonLink to={ROUTES.paymentCreate}>Lập bảng thanh toán mới</ButtonLink>}
            </>
          )}

          {data.status === 'Revision' && (
            <>
              <Button variant="secondary" onClick={scrollToApprovalProgress}>
                Tiến độ phê duyệt
              </Button>
              {canCreatePayments && isCreator && (
                <ButtonLink to={`${ROUTES.paymentChangeRequests}?code=${encodeURIComponent(data.code)}`}>
                  Cập nhật &amp; đối soát lại
                </ButtonLink>
              )}
            </>
          )}

          {data.status === 'Approved' && canCreatePayments && isCreator && (
            <ButtonLink
              to={`${ROUTES.paymentChangeRequests}?code=${encodeURIComponent(data.code)}`}
              variant="secondary"
            >
              Lập yêu cầu chỉnh sửa
            </ButtonLink>
          )}

          {canSendSigning && <Button onClick={() => setSendSigningOpen(true)}>Gửi ký điện tử</Button>}

          {data.status === 'Signed' && canCreatePayments && isCreator && (
            <>
              <ButtonLink
                to={`${ROUTES.paymentChangeRequests}?code=${encodeURIComponent(data.code)}`}
                variant="secondary"
              >
                Lập yêu cầu chỉnh sửa
              </ButtonLink>
            </>
          )}

          {data.status === 'Signing' && (
            <ButtonLink to={ROUTES.paymentWorkflow(data.id)}>Tiến độ và ký</ButtonLink>
          )}

          {canRequestCancellation && (
            <ButtonLink to={ROUTES.paymentCancellationDetail(data.id)} variant="secondary">
              Yêu cầu hủy
            </ButtonLink>
          )}

          {data.status === 'Issued' && (
            <>
              <Button
                variant="secondary"
                disabled={downloading || (data.issueCheck?.blockers.some((b) => b.code === 'ISSUED_FILE_EVIDENCE_MISSING') ?? false)}
                title={
                  data.issueCheck?.blockers.some((b) => b.code === 'ISSUED_FILE_EVIDENCE_MISSING')
                    ? 'Thiếu bằng chứng bản phát hành lịch sử'
                    : undefined
                }
                onClick={handleDownloadIssuedFile}
              >
                {downloading ? 'Đang tải…' : 'Tải bản phát hành'}
              </Button>
              {canCreatePayments && (
                <ButtonLink
                  to={`${ROUTES.paymentChangeRequests}?code=${encodeURIComponent(data.code)}`}
                  variant="secondary"
                >
                  Lập yêu cầu chỉnh sửa
                </ButtonLink>
              )}
            </>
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
      {trackingSigning && <section className="signing-workspace__section">
        <div className="signing-workspace__heading">
          <h2>Tiến độ ký kết</h2>
          <StatusBadge label={data.status === 'Signed' ? 'Đã ký' : data.status === 'Signing' ? 'Đang ký' : 'Chưa tạo phiên'}
            tone={data.status === 'Signed' ? 'success' : data.status === 'Signing' ? 'info' : 'neutral'} />
        </div>
        <SigningMilestones approved sessionCreated={data.status === 'Signing' || !!data.issueCheck?.sessionId}
          signing={data.status === 'Signing'}
          bothSigned={['company', 'customer'].every(party => data.issueCheck?.signatures.some(signature => signature.party === party && signature.signedAt))}
          completed={data.status === 'Signed' && data.issueCheck?.sessionStatus === 'Succeeded'} />
        {data.status !== 'Signed' && <p className="signing-workspace__hint">
          {data.status === 'Approved' ? 'Chưa hỗ trợ tạo phiên ký điện tử từ bảng thanh toán.' : 'Chi tiết chữ ký hiển thị khi có dữ liệu kiểm tra bản đã ký.'}
        </p>}
      </section>}

      {error && (
        <Alert
          tone="danger"
          title="Không thể thực hiện thao tác trên bảng thanh toán"
          action={
            <Button variant="secondary" onClick={reload}>
              Tải lại
            </Button>
          }
        >
          {error}
        </Alert>
      )}

      <PaymentApprovalAlerts statement={data} readOnlyApproverView={isReadOnlyApproverView} viewerId={user?.id} />

      <PaymentIssueAlerts
        statement={data}
        canManage={canCreatePayments && isCreator}
        onDeliveryUpdated={(delivery) => setData((prev) => ({ ...prev, issueDelivery: delivery }))}
      />

      {sourceChange && data.status !== 'Submitted' && data.status !== 'Reconciled' && (
        <Alert
          tone="warning"
          title={sourceChange.periodUnlocked ? 'Kỳ sản lượng đang được mở khóa' : 'Dữ liệu nguồn đã thay đổi'}
          action={!sourceChange.periodUnlocked && data.canEdit && can('payments.create')
            ? <ButtonLink to={ROUTES.paymentEdit(data.code)} variant="secondary">Xem và xử lý</ButtonLink> : undefined}
        >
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
      {data.warnings.map((w) => (
        <Alert key={w.code} tone="warning" title="Lưu ý">
          {w.message}
        </Alert>
      ))}
      {draft && !sourceChange && failed.length > 0 && (
        <Alert tone="danger" title="Chưa thể xác nhận kết quả tính tiền">
          {failed.map((c) => c.message).join('. ')}
        </Alert>
      )}

      {volume && <VolumeAlert volume={volume} />}

      {data.status === 'Signed' ? (
        <PaymentSignedInspectionSection
          statement={data}
          canManage={canCreatePayments && isCreator}
          onReload={reload}
          onIssued={(updated) => setData(updated)}
        />
      ) : (
        <>
          <div ref={routeSectionRef}>
            <PaymentInfoRow
              statement={data}
              submitBlockedByChecks={submitBlockedByChecks}
              isReadOnlyApproverView={isReadOnlyApproverView}
            />
          </div>

          <PaymentCard
            title="Dòng dịch vụ"
            subtitle="Sản lượng tính phí lấy từ phiên bản đã khóa · đơn giá theo bảng giá có hiệu lực trong kỳ"
            className={draft || data.status === 'Calculated' ? undefined : 'pay-card--table'}
          >
            <PaymentLinesTable withAmount lines={data.lines.map((line) => ({ ...line, key: line.lineId }))} />
            <PaymentTotals subtotal={data.subtotal} tax={data.taxAmount} total={data.totalAmount} />
          </PaymentCard>

          <PaymentDecisionCard statement={data} onDecided={(updated) => setData(updated)} onReload={reload} />
        </>
      )}

      {revision && revision.requests.length > 0 && (
        <RevisionHistory view={revision}
          download={(r) => paymentsApi.revisionFile(data.code, r.id, r.fileName!).catch((e) => setError(paymentError(e)))} />
      )}

      {confirming && (
        <Dialog
          title="Xác nhận kết quả tính tiền"
          tone="info"
          onClose={() => {
            if (!busy) setConfirming(false);
          }}
          actions={
            <>
              <Button variant="secondary" disabled={busy} onClick={() => setConfirming(false)}>
                Quay lại
              </Button>
              <Button disabled={busy} onClick={confirm}>
                Xác nhận
              </Button>
            </>
          }
        >
          <p>
            Bảng {data.code} sẽ chuyển sang Đã tính tiền với tổng tiền thanh toán theo kết quả đang xem.
          </p>
        </Dialog>
      )}

      {submitOpen && (
        <PaymentSubmitDialog
          statement={data}
          onClose={() => setSubmitOpen(false)}
          onSubmitted={(updated, roundNo) => {
            setSubmitOpen(false);
            setData(updated);
            const latestSteps = updated.approval?.rounds[0]?.steps ?? [];
            const firstStep = latestSteps[0];
            const isDirectBoardFirstStep = paymentStepDepartment(firstStep) === 'BGD';
            showToast({
              title: roundNo > 1 ? `Đã trình lại ${data.code}` : `Đã trình duyệt ${data.code}`,
              description: isDirectBoardFirstStep
                ? `Đã khởi tạo Lượt duyệt #${roundNo} (${latestSteps.length} bước) và chuyển thẳng bước ${firstStep?.name ?? 'Ký duyệt'} tới ${firstStep?.assigneeName ?? 'Ban Giám đốc'}.`
                : `Đã khởi tạo Lượt duyệt #${roundNo} (${latestSteps.length} bước) và gửi thông báo Kế toán trưởng phân công bước đầu (SYS-PAY-16).`,
            });
          }}
        />
      )}
      {sendSigningOpen && canSendSigning && (
        <PaymentSendSigningDialog
          paymentId={data.id}
          onClose={() => setSendSigningOpen(false)}
          onSent={() => {
            setSendSigningOpen(false);
            reload();
          }}
        />
      )}
      {assignmentOpen && (
        <PaymentAssignmentDialog
          paymentId={data.id}
          onClose={() => setAssignmentOpen(false)}
          onAssigned={() => setAssignmentOpen(false)}
        />
      )}
    </div>
  );
}

function computeHeaderSubtitle(data: PaymentDetail, periodText: string) {
  const round = data.approval?.rounds[0];
  if (data.status === 'Submitted' && data.approval?.canDecide && round && data.approval.currentStepOrder) {
    return `${data.contractCode} · Kỳ ${periodText} · Lập bởi ${data.createdBy} · Lượt duyệt #${round.no} · bước ${data.approval.currentStepOrder}/${round.steps.length} giao bạn`;
  }
  if (data.originalStatement) {
    return `${data.contractCode} · Kỳ ${periodText} (Bảng điều chỉnh cho ${data.originalStatement.code}) · Lập bởi ${data.createdBy}`;
  }
  return `${data.contractCode} · Kỳ ${periodText} · Lập bởi ${data.createdBy} · Phòng Kế toán`;
}

function PaymentInfoRow({
  statement,
  submitBlockedByChecks,
  isReadOnlyApproverView,
}: {
  statement: PaymentDetail;
  submitBlockedByChecks: boolean;
  isReadOnlyApproverView: boolean;
}) {
  // Frames 09.3, 09.5, 09.6 (Issued): Single full-width Nguồn dữ liệu card
  if (statement.status === 'Issued') {
    return <PaymentSourceCard statement={statement} />;
  }

  // Frames 01.5, 01.8 (Draft / Calculated): Kết quả kiểm tra bảng nháp (Left) + Nguồn dữ liệu (Right)
  if (statement.status === 'Draft' || statement.status === 'Calculated') {
    return (
      <div className="pay-columns">
        <PaymentCard title="Kết quả kiểm tra bảng nháp">
          <PaymentChecklist items={statement.checks} />
        </PaymentCard>
        <PaymentSourceCard statement={statement} />
      </div>
    );
  }

  // Frames 04.1, 04.2, 04.4, 04.5 (Reconciled):
  // - Normal (04.1): Nguồn dữ liệu (Left) + Đối soát (Right)
  // - Blocked (04.5): Đối soát (Left) + Nguồn dữ liệu (Right)
  if (statement.status === 'Reconciled') {
    if (submitBlockedByChecks && statement.approvalReconciliation) {
      return (
        <div className="pay-columns">
          <PaymentReconciliationCard statement={statement} reconciliation={statement.approvalReconciliation} />
          <PaymentSourceCard statement={statement} />
        </div>
      );
    }
    return (
      <div className="pay-columns">
        <PaymentSourceCard statement={statement} />
        {statement.approvalReconciliation ? (
          <PaymentReconciliationCard statement={statement} reconciliation={statement.approvalReconciliation} />
        ) : (
          <PaymentCard title="Kết quả kiểm tra bảng nháp">
            <PaymentChecklist items={statement.checks} />
          </PaymentCard>
        )}
      </div>
    );
  }

  const latestRound = statement.approval?.rounds[0];
  if (!latestRound) {
    return <PaymentSourceCard statement={statement} />;
  }

  // Frame 05.5: Read-only approver view (out-of-order / non-assignee) -> Single full-width Tuyến duyệt card
  if (isReadOnlyApproverView) {
    return <PaymentRouteCard statement={statement} />;
  }

  const decidedCount = latestRound.steps.filter((s) => s.decision !== null).length;
  const canShowDecisionContext =
    statement.status === 'Submitted' &&
    statement.approval?.canDecide &&
    statement.approval.decisionWarnings.length === 0;

  // Frames 05.2, 05.3: reviewer context, then the source and reconciliation behind the service lines.
  if (canShowDecisionContext && statement.approvalReconciliation) {
    return (
      <div className="pay-review-context">
        <div className="pay-columns">
          {decidedCount === 0 ? (
            <PaymentSubmissionNoteCard round={latestRound} />
          ) : (
            <PaymentOpinionsCard statement={statement} includeSubmissionNote />
          )}
          <PaymentRouteCard statement={statement} />
        </div>
        <div className="pay-columns">
          <PaymentSourceCard statement={statement} />
          <PaymentReconciliationCard statement={statement} reconciliation={statement.approvalReconciliation} />
        </div>
      </div>
    );
  }

  // Frame 05.9: warning pauses approval; retain the compact reconciliation context.
  if (statement.status === 'Submitted' && statement.approval?.canDecide && statement.approvalReconciliation) {
    return (
      <div className="pay-columns">
        <PaymentReconciliationCard statement={statement} reconciliation={statement.approvalReconciliation} compact />
        <PaymentRouteCard statement={statement} />
      </div>
    );
  }

  // Frames 05.3, 05.6, 05.7, Revision (decidedSteps > 0 and not Rejected): Tuyến duyệt (Left) + Ý kiến trong lượt duyệt (Right)
  if (decidedCount > 0 && statement.status !== 'Rejected') {
    return (
      <div className="pay-columns">
        <PaymentOpinionsCard statement={statement} />
        <PaymentRouteCard statement={statement} />
      </div>
    );
  }

  // Frames 04.3 (Submitted waiting Step 1 assignment) & 04.6 (Rejected): Tuyến duyệt (Left) + Nguồn dữ liệu (Right)
  return (
    <div className="pay-columns">
      <PaymentSourceCard statement={statement} />
      <PaymentRouteCard statement={statement} />
    </div>
  );
}

function PaymentSourceCard({ statement }: { statement: PaymentDetail }) {
  const { source } = statement;
  const priceFromText = source.priceListFrom.includes('-')
    ? source.priceListFrom.split('-').reverse().join('/')
    : source.priceListFrom;

  const lockedText = [
    `Phiên bản v${source.volumeRevision}`,
    source.lockedBy,
    source.lockedAt ? formatDateTime(source.lockedAt) : null,
  ]
    .filter(Boolean)
    .join(' · ');

  const thirdItem: [string, ReactNode] = statement.originalStatement
    ? [
        'Tham chiếu bảng thanh toán gốc',
        <span key="orig">
          <Link to={ROUTES.paymentDetail(statement.originalStatement.code)} className="pay-code-link">
            {statement.originalStatement.code}
          </Link>
          {statement.originalStatement.issuedAt
            ? ` (Phát hành ${formatDateTime(statement.originalStatement.issuedAt).split(' ')[0]} · Trạng thái ghi chú: Đã được điều chỉnh)`
            : ' (Trạng thái ghi chú: Đã được điều chỉnh)'}
        </span>,
      ]
    : ['Khách hàng tại thời điểm lập', `${source.customerName} · MST ${source.taxCode}`];

  return (
    <PaymentCard title="Nguồn dữ liệu">
      <PaymentFacts
        stack
        values={[
          ['Sản lượng đã khóa', lockedText],
          ['Bảng giá áp dụng', `${source.priceList} (hiệu lực ${priceFromText})`],
          thirdItem,
        ]}
      />
    </PaymentCard>
  );
}

function PaymentReconciliationCard({
  statement,
  reconciliation,
  compact = false,
}: {
  statement: PaymentDetail;
  reconciliation: PaymentApprovalReconciliationSummary;
  compact?: boolean;
}) {
  const sourceChanged = !!statement.sourceChange && statement.status === 'Reconciled';
  const newRev = statement.sourceChange?.newVolumeRevision;
  const priceCode = statement.source.priceList.split('·')[0]?.trim() || statement.source.priceList;

  const volumeBadge = sourceChanged
    ? { label: 'Hết hiệu lực', tone: 'danger' as const }
    : reconciliation.volumeConfirmed
      ? { label: 'Đã xác nhận', tone: 'success' as const }
      : { label: 'Chưa xong', tone: 'warning' as const };

  const priceBadge = reconciliation.priceConfirmed
    ? { label: 'Khớp', tone: 'success' as const }
    : { label: 'Chưa xong', tone: 'warning' as const };

  const customerBadge =
    reconciliation.customerResult === 'Agreed'
      ? { label: 'Đã đồng ý', tone: 'success' as const }
      : reconciliation.customerResult === 'Disagreed'
        ? { label: 'Chưa thống nhất', tone: 'danger' as const }
        : { label: 'Chờ phản hồi', tone: 'warning' as const };

  const customerDate = reconciliation.completedAt
    ? formatDateTime(reconciliation.completedAt).split(' ')[0]
    : null;

  return (
    <PaymentCard title="Đối soát">
      <ul className="pay-route-list">
        <li className="pay-route-item">
          <div>
            <p className="pay-route-item__title pay-route-item__title--regular">
              {compact ? 'Sản lượng' : 'Sản lượng (Phòng Khai thác)'}
            </p>
            <p className="pay-route-item__sub">
              {sourceChanged
                ? `Bản đối soát v${statement.source.volumeRevision}${newRev ? ` · Kỳ hiện tại đã lên v${newRev}` : ' · Kỳ sản lượng đã thay đổi'}`
                : reconciliation.volumeConfirmed
                  ? compact
                    ? `Đã xác nhận · v${statement.source.volumeRevision}`
                    : `Đã xác nhận · phiên bản v${statement.source.volumeRevision}`
                  : 'Chưa hoàn tất đối soát sản lượng'}
            </p>
          </div>
          <StatusBadge label={volumeBadge.label} tone={volumeBadge.tone} />
        </li>

        <li className="pay-route-item">
          <div>
            <p className="pay-route-item__title pay-route-item__title--regular">
              {compact ? 'Đơn giá' : 'Đơn giá & bảng giá'}
            </p>
            <p className="pay-route-item__sub">
              {reconciliation.priceConfirmed
                ? compact
                  ? 'Khớp'
                  : `Khớp ${priceCode} · v${statement.source.volumeRevision}`
                : 'Chưa xác nhận đơn giá'}
            </p>
          </div>
          <StatusBadge label={priceBadge.label} tone={priceBadge.tone} />
        </li>

        <li className="pay-route-item">
          <div>
            <p className="pay-route-item__title pay-route-item__title--regular">
              {compact ? 'Khách hàng' : 'Khách hàng xác nhận số liệu'}
            </p>
            <p className="pay-route-item__sub">
              {reconciliation.customerResult === 'Agreed'
                ? compact
                  ? `Đồng ý${customerDate ? ` ${customerDate.slice(0, 5)}` : ''}`
                  : `Đã đồng ý${customerDate ? ` · ${customerDate}` : ''}`
                : reconciliation.customerFeedback || 'Chưa có xác nhận đồng ý của khách hàng'}
            </p>
          </div>
          <StatusBadge label={customerBadge.label} tone={customerBadge.tone} />
        </li>
      </ul>
    </PaymentCard>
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
