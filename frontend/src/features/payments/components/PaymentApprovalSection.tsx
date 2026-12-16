import { useEffect, useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApprovalProgressCard } from '@/components/feedback/ApprovalProgressCard';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatDateTime } from '@/utils/format';
import { newPaymentIdempotencyKey, paymentsApi } from '../api/paymentsApi';
import type { PaymentApprovalRoundView, PaymentApprovalStepView, PaymentDetail } from '../types/payment';
import { PAYMENT_DECISION_LABEL, PAYMENT_STEP_BADGE, paymentError, paymentStepDepartment, SUBMIT_ROUTE_BLOCKER_CODES } from '../utils/paymentFormat';
import { PaymentCard } from './PaymentParts';
import { RequestState } from './WorkflowUi';

type PaymentApprovalAlertsProps = {
  statement: PaymentDetail;
  readOnlyApproverView: boolean;
  viewerId?: string;
};

/**
 * Các banner thông báo ngữ cảnh phê duyệt trên trang chi tiết (Frames 04.3, 04.5, 04.6, 05.5, 05.6, 05.7, 05.9).
 */
export function PaymentApprovalAlerts({ statement, readOnlyApproverView, viewerId }: PaymentApprovalAlertsProps) {
  const approval = statement.approval;
  const latestRound = approval?.rounds[0];

  // Frame 04.6: Rejected permanently (E3.2 · APR-04)
  if (statement.status === 'Rejected') {
    return (
      <Alert tone="danger" title="Bảng đã Bị từ chối – Không thể trình duyệt lại (E3.2 · APR-04)">
        {statement.code} đã bị từ chối ở Lượt duyệt #{latestRound?.no ?? 1} nên kết thúc xử lý vĩnh viễn. Nếu vẫn cần thu phí kỳ này, Nhân viên Kế toán lập bảng thanh toán mới (SYS-PAY-01).
      </Alert>
    );
  }

  // Frame 04.5: Blocking submit conditions on Reconciled statement (E4.1 / E4.2 / E4.3 / E3.1)
  const blockingChecks = approval?.submitBlockers.filter((blocker) => !SUBMIT_ROUTE_BLOCKER_CODES.has(blocker.code)) ?? [];
  if (statement.status === 'Reconciled' && blockingChecks.length > 0) {
    return (
      <Alert tone="danger" title="Chưa đủ điều kiện trình duyệt bảng thanh toán (E4.1 / E4.2 / E4.3)">
        {blockingChecks.map((blocker) => blocker.message).join(' ')}
      </Alert>
    );
  }

  // Revision status banner (after A7.1)
  if (statement.status === 'Revision') {
    const revStep = latestRound?.steps.find((s) => s.decision === 'RequestRevision');
    return (
      <Alert tone="warning" title={`Lượt duyệt #${latestRound?.no ?? 1} yêu cầu chỉnh sửa bảng thanh toán`}>
        {revStep ? (
          <>
            {revStep.assigneeName ?? revStep.name} yêu cầu chỉnh sửa{revStep.decidedAt ? ` lúc ${formatDateTime(revStep.decidedAt)}` : ''}.
            {revStep.revisionDetail ? ` Nội dung cần sửa: ${revStep.revisionDetail}.` : ''}
            {revStep.comment ? ` Lý do: ${revStep.comment}` : ''}
          </>
        ) : (
          'Vui lòng cập nhật số liệu theo SYS-PAY-14 và đối soát lại (SYS-PAY-02/03) trước khi trình duyệt lượt mới.'
        )}
      </Alert>
    );
  }

  // Frame 05.6: Final approval completed (Approved) — NO secondary customer button per locked user decision!
  if (statement.status === 'Approved' && latestRound) {
    const finalStep = latestRound.steps[latestRound.steps.length - 1];
    return (
      <Alert tone="success" title={`Đã hoàn tất phê duyệt ${statement.code} (Approved)`}>
        {finalStep?.assigneeName ? `${finalStep.assigneeName} phê duyệt` : 'Ban Giám đốc đã phê duyệt'}
        {finalStep?.decidedAt ? ` lúc ${formatDateTime(finalStep.decidedAt)}` : ''} · Lượt duyệt #{latestRound.no} hoàn tất. Hệ thống đã gửi thông báo nội bộ cho người lập bảng để chuyển sang Gửi ký điện tử (SYS-PAY-07).
      </Alert>
    );
  }

  if (statement.status === 'Submitted' && latestRound) {
    const step1 = latestRound.steps.find((s) => s.order === 1);
    const activeStep = latestRound.steps.find((s) => s.state === 'InProgress' || s.state === 'WaitingAssignment');
    const approvedSteps = latestRound.steps.filter((s) => s.state === 'Approved');
    const lastApprovedStep = approvedSteps.length > 0 ? approvedSteps[approvedSteps.length - 1] : undefined;

    const viewerHandedOffAccountingReview = !!viewerId &&
      lastApprovedStep?.assigneeId === viewerId &&
      paymentStepDepartment(lastApprovedStep) === 'KTOAN' &&
      activeStep?.state === 'InProgress' && !!activeStep.assigneeId &&
      activeStep.order === lastApprovedStep.order + 1 &&
      paymentStepDepartment(activeStep) === 'BGD';

    if (readOnlyApproverView && !viewerHandedOffAccountingReview) {
      const priorIncomplete = activeStep
        ? latestRound.steps.find((s) => s.order < activeStep.order && s.state !== 'Approved')
        : latestRound.steps.find((s) => s.state !== 'Approved');
      return (
        <Alert tone="danger" title="Không thể xử lý bước duyệt này (E4.1 / E4.2 / E4.3 / E9.1)">
          {priorIncomplete && activeStep && priorIncomplete.order < activeStep.order
            ? `Bước ${priorIncomplete.order} (${priorIncomplete.name}${priorIncomplete.assigneeName ? ` – ${priorIncomplete.assigneeName}` : ''}) chưa hoàn tất. Chỉ người được phân công ở bước hiện tại mới có quyền xử lý (APR-01 / APR-02).`
            : 'Bạn không phải người được giao ở bước phê duyệt hiện tại (APR-01) nên chỉ xem ở chế độ chỉ đọc.'}
        </Alert>
      );
    }

    // Frame 05.9: Source data changed or pending change/cancellation request pauses approval (A5, E8.3, E9.2)
    if (approval && approval.decisionWarnings.length > 0) {
      return (
        <Alert tone="warning" title="Cảnh báo: Dữ liệu nguồn thay đổi / Có yêu cầu đang chờ duyệt (A5, E8.3, E9.2)">
          {approval.decisionWarnings.map((w) => w.message).join(' ')}
        </Alert>
      );
    }

    // Direct transition to next Board step (v2/v3, supports 2-step & 3-step routes)
    if (lastApprovedStep && activeStep?.state === 'InProgress') {
      const title = viewerHandedOffAccountingReview
        ? `Đã chuyển sang bước ${activeStep.name}`
        : `Đã duyệt bước ${lastApprovedStep.name} · Chuyển thẳng bước ${activeStep.name}`;
      return (
        <Alert tone="info" title={title}>
          {lastApprovedStep.assigneeName ?? `Người duyệt bước ${lastApprovedStep.order}`} đã duyệt bước {lastApprovedStep.order}
          {lastApprovedStep.decidedAt ? ` lúc ${formatDateTime(lastApprovedStep.decidedAt)}` : ''}. Bước {activeStep.name} đã chuyển thẳng tới {activeStep.assigneeName ?? 'Ban Giám đốc'}; bảng giữ trạng thái Trình duyệt.
        </Alert>
      );
    }

    // Legacy v1 fallback: prior step approved, next step waiting for Board assignment (A10)
    if (lastApprovedStep && activeStep?.state === 'WaitingAssignment') {
      return (
        <Alert tone="info" title={`Đã duyệt bước ${lastApprovedStep.name} · Chờ phân công bước ${activeStep.name} (A10)`}>
          {lastApprovedStep.assigneeName ?? `Người duyệt bước ${lastApprovedStep.order}`} đã duyệt bước {lastApprovedStep.order}
          {lastApprovedStep.decidedAt ? ` lúc ${formatDateTime(lastApprovedStep.decidedAt)}` : ''}. Bước {activeStep.name} đã chuyển sang Chờ phân công và thông báo Giám đốc chỉ định người duyệt (SYS-PAY-16); bảng giữ trạng thái Trình duyệt.
        </Alert>
      );
    }

    // Direct Board first step (KTT submitted: 1-step < 2B or 2-step >= 2B)
    if (!lastApprovedStep && activeStep?.state === 'InProgress' && paymentStepDepartment(activeStep) === 'BGD') {
      return (
        <Alert tone="success" title={`Đã trình duyệt ${statement.code}`}>
          Đã tạo Lượt duyệt #{latestRound.no} (tuyến {latestRound.steps.length} bước) · bước {activeStep.name} đã chuyển thẳng tới {activeStep.assigneeName ?? 'Ban Giám đốc'}. Số liệu bị khóa sửa trực tiếp.
        </Alert>
      );
    }

    // Frame 04.3: Submitted and waiting for Step 1 assignment
    if (step1?.state === 'WaitingAssignment') {
      return (
        <Alert tone="success" title={`Đã trình duyệt ${statement.code}`}>
          Đã tạo Lượt duyệt #{latestRound.no} (tuyến {latestRound.steps.length} bước) · bước {step1.name} chuyển sang Chờ phân công và đã thông báo Kế toán trưởng (SYS-PAY-16). Số liệu bị khóa sửa trực tiếp.
        </Alert>
      );
    }

  }

  return null;
}

export function PaymentRouteCard({ statement, refresh }: { statement: PaymentDetail; refresh?: () => void }) {
  const rounds = statement.approval?.rounds ?? [];
  if (!rounds.length) return null;
  return <ApprovalProgressCard refresh={refresh} rounds={[...rounds].sort((a, b) => b.no - a.no).map(round => ({
    id: round.id, label: 'Lượt duyệt ' + round.no, version: round.recordVersion, by: round.submittedByName, at: round.submittedAt,
    badge: {
      label: { Running: 'Đang xử lý', Completed: 'Hoàn thành', RevisionRequested: 'Yêu cầu chỉnh sửa', Rejected: 'Từ chối', Withdrawn: 'Đã rút' }[round.result],
      tone: round.result === 'Completed' ? 'success' : round.result === 'Rejected' ? 'danger' : 'warning',
    },
    snapshot: round.snapshot && <dl className="price-progress__facts">
      <div><dt>Mã bảng thanh toán</dt><dd>{String(round.snapshot.code ?? '—')}</dd></div>
      <div><dt>Hợp đồng</dt><dd>{String(round.snapshot.contractCode ?? '—')}</dd></div>
      <div><dt>Kỳ tính phí</dt><dd>{String(round.snapshot.billingPeriod ?? '—')}</dd></div>
      {round.submissionNote && <div><dt>Ghi chú trình</dt><dd>{round.submissionNote}</dd></div>}
    </dl>,
    steps: round.steps.map(step => ({
      id: step.id, label: formatStepTitle(step),
      state: step.state === 'Approved' ? 'done' : step.state === 'InProgress' ? 'reviewing'
        : step.state === 'WaitingAssignment' ? 'unassigned' : step.state === 'Skipped' ? 'skipped'
        : step.state === 'RevisionRequested' || step.state === 'Rejected' ? 'stopped' : 'waiting',
      badge: PAYMENT_STEP_BADGE[step.state] ?? { label: step.state },
      meta: step.assigneeName || undefined,
      time: step.decidedAt || step.assignedAt ? { value: (step.decidedAt || step.assignedAt)!, label: formatDateTime((step.decidedAt || step.assignedAt)!) } : undefined,
      comment: step.comment || step.revisionDetail || undefined,
    })),
  }))} />;
}

export function PaymentSubmissionNoteCard({ round }: { round: PaymentApprovalRoundView }) {
  if (!round.submissionNote?.trim()) return null;

  return (
    <PaymentCard title="Ghi chú trình duyệt">
      <div className="pay-opinion">
        <p className="pay-opinion__meta">{round.submittedByName} · Ghi chú khi trình duyệt</p>
        <p className="pay-opinion__body">{round.submissionNote}</p>
      </div>
    </PaymentCard>
  );
}

export function PaymentOpinionsCard({
  statement,
  includeSubmissionNote = false,
}: {
  statement: PaymentDetail;
  includeSubmissionNote?: boolean;
}) {
  const rounds = statement.approval?.rounds ?? [];
  const round = rounds[0];
  if (!round) return null;

  const decidedSteps = round.steps.filter((s) => s.decision !== null);
  if (decidedSteps.length === 0) return null;

  return (
    <PaymentCard title={`Ý kiến trong lượt duyệt #${round.no}`}>
      <ul className="pay-opinions">
        {decidedSteps.map((step) => {
          const decLabel =
            step.decision === 'Approve'
              ? 'Duyệt'
              : step.decision
                ? (PAYMENT_DECISION_LABEL[step.decision]?.label ?? step.decision)
                : '';
          return (
            <li key={step.id} className="pay-opinion">
              <p className="pay-opinion__meta">
                {step.assigneeName ?? step.name} · {decLabel}
                {step.decidedAt ? ` · ${formatDateTime(step.decidedAt)}` : ''}
              </p>
              {step.revisionDetail && (
                <p className="pay-opinion__body">Nội dung cần sửa: {step.revisionDetail}</p>
              )}
              {step.comment && <p className="pay-opinion__body">{step.comment}</p>}
            </li>
          );
        })}
        {includeSubmissionNote && round.submissionNote?.trim() && (
          <li className="pay-opinion">
            <p className="pay-opinion__meta">Ghi chú trình · {round.submittedByName}</p>
            <p className="pay-opinion__body">{round.submissionNote}</p>
          </li>
        )}
      </ul>
    </PaymentCard>
  );
}

type PaymentDecisionCardProps = {
  statement: PaymentDetail;
  onDecided: (updated: PaymentDetail) => void;
  onReload: () => void;
};

/**
 * SYS-PAY-05 · Thẻ ra quyết định bước hiện tại & 2 hộp thoại Yêu cầu chỉnh sửa (05.4 / A7.1) và Từ chối (05.8 / A7.2, E8.1).
 * Chỉ hiển thị cho đúng người được phân công ở bước hiện tại (APR-01).
 */
function PaymentBoardSignatureDialog({ code, busy, error, onClose, onConfirm }: {
  code: string;
  busy: boolean;
  error: string;
  onClose: () => void;
  onConfirm: (canvas: string) => Promise<boolean>;
}) {
  const frame = useRef<HTMLIFrameElement>(null);
  const saving = useRef(false);
  const request = useOutputRequest((signal) => paymentsApi.approvalWhiteboard(code, signal), code, paymentError);

  useEffect(() => {
    async function receive(event: MessageEvent) {
      const target = frame.current?.contentWindow;
      if (!target || event.source !== target || event.data?.type !== 'payment-board-sign' ||
        typeof event.data.canvas !== 'string' || saving.current) return;

      saving.current = true;
      try {
        const ok = await onConfirm(event.data.canvas);
        target.postMessage({ type: 'payment-board-sign-result', ok }, '*');
      } finally {
        saving.current = false;
      }
    }

    window.addEventListener('message', receive);
    return () => window.removeEventListener('message', receive);
  }, [onConfirm]);

  return <Dialog title={`Ký duyệt bảng thanh toán ${code}`} width={760} onClose={() => { if (!busy) onClose(); }}
    actions={<Button variant="secondary" disabled={busy} onClick={onClose}>Đóng</Button>}>
    <RequestState {...request} />
    {request.result && <iframe ref={frame} srcDoc={request.result.html} sandbox="allow-scripts"
      title="Bảng trắng ký duyệt" style={{ width: '100%', height: 'min(480px, 62vh)', border: 0 }} />}
    {error && <Alert title="Không thể ký duyệt" tone="danger">{error}</Alert>}
  </Dialog>;
}

export function PaymentDecisionCard({ statement, onDecided, onReload }: PaymentDecisionCardProps) {
  const { showToast } = useToast();
  const approval = statement.approval;
  const [comment, setComment] = useState('');
  const [commentError, setCommentError] = useState('');
  const [busy, setBusy] = useState(false);
  const [apiError, setApiError] = useState('');
  const [stepChanged, setStepChanged] = useState(false);

  // Dialog mode: 'revision' (05.4) | 'reject' (05.8) | null
  const [dialogMode, setDialogMode] = useState<'revision' | 'reject' | 'sign' | null>(null);
  const [revisionDetail, setRevisionDetail] = useState('');
  const [revisionDetailError, setRevisionDetailError] = useState('');
  const [modalReason, setModalReason] = useState('');
  const [modalReasonError, setModalReasonError] = useState('');
  const [idemKey, setIdemKey] = useState(() => newPaymentIdempotencyKey());

  if (!approval?.canDecide || !approval.currentRoundId || !approval.currentStepId) {
    return null;
  }

  const stepOrder = approval.currentStepOrder ?? 1;
  const stepDept = paymentStepDepartment({ department: approval.currentStepDepartment, name: approval.currentStepName });
  const stepName = approval.currentStepName ?? (stepDept === 'KTOAN' ? 'Duyệt kế toán' : 'Ký duyệt');
  const isFinalSignStep = Boolean(approval.currentStepRequiresSignature);
  const primaryActionLabel = isFinalSignStep ? 'Ký duyệt' : 'Duyệt';
  const stepHeading =
    stepDept === 'KTOAN'
      ? `Quyết định bước ${stepOrder} · ${stepName} (Phòng Kế toán)`
      : `Quyết định bước ${stepOrder} · ${stepName} (Ban Giám đốc)`;

  async function submitDecision(action: 'approve' | 'revision' | 'reject', text: string, detail?: string, signatureCanvas?: string) {
    if (busy || stepChanged || !approval?.currentRoundId || !approval.currentStepId) return false;
    setBusy(true);
    setApiError('');
    try {
      const outcome = await paymentsApi.decide(
        statement.code,
        {
          roundId: approval.currentRoundId,
          stepId: approval.currentStepId,
          baseVersion: statement.version ?? 1,
          action,
          comment: text,
          revisionDetail: detail ?? null,
          signatureCanvas,
        },
        idemKey,
      );
      setIdemKey(newPaymentIdempotencyKey());
      setDialogMode(null);
      onDecided(outcome.statement);

      if (outcome.result === 'step-approved' || outcome.result === 'step1-approved') {
        const nextStep = outcome.statement.approval?.rounds[0]?.steps.find((s) => s.order > stepOrder && s.state === 'InProgress')
          ?? outcome.statement.approval?.rounds[0]?.steps.find((s) => s.order > stepOrder);
        showToast({
          title: `Đã duyệt bước ${stepName}`,
          description: nextStep?.assigneeName
            ? `${statement.code} đã chuyển thẳng bước ${nextStep.name} tới ${nextStep.assigneeName}.`
            : `${statement.code} đã hoàn tất bước ${stepName} và chuyển sang bước tiếp theo.`,
        });
      } else if (outcome.result === 'approved') {
        showToast({
          title: 'Đã hoàn tất phê duyệt bảng thanh toán',
          description: `${statement.code} chuyển sang Đã duyệt và đã thông báo người lập bảng.`,
        });
      } else if (outcome.result === 'revision') {
        showToast({
          title: 'Đã gửi yêu cầu bổ sung',
          description: `${statement.code} chuyển về Yêu cầu sửa và thông báo người lập bảng.`,
        });
      } else {
        showToast({
          title: 'Đã từ chối bảng thanh toán',
          description: `${statement.code} chuyển sang Bị từ chối và kết thúc luồng duyệt.`,
        });
      }
      return true;
    } catch (failure) {
      setApiError(paymentError(failure));
      if (failure instanceof ApiError && [
        'VERSION_MISMATCH', 'STEP_ALREADY_PROCESSED', 'STEP_OUT_OF_ORDER', 'NOT_ASSIGNEE', 'PAYMENT_NOT_SUBMITTED',
      ].includes(failure.code)) {
        setStepChanged(true);
        setDialogMode(null);
      }
      if (!signatureCanvas) setIdemKey(newPaymentIdempotencyKey());
      return false;
    } finally {
      setBusy(false);
    }
  }

  function handleApproveClick() {
    if (!approval?.canApprove) return;
    const trimmed = comment.trim();
    if (!trimmed) {
      setCommentError('E8.1 (APR-03): Vui lòng nhập nhận xét phê duyệt bắt buộc trước khi xác nhận.');
      return;
    }
    setCommentError('');
    setApiError('');
    if (isFinalSignStep) {
      setDialogMode('sign');
      return;
    }
    void submitDecision('approve', trimmed);
  }

  function openModal(mode: 'revision' | 'reject') {
    setApiError('');
    setRevisionDetail('');
    setRevisionDetailError('');
    setModalReason(comment.trim());
    setModalReasonError('');
    setDialogMode(mode);
  }

  function handleModalConfirm() {
    if (dialogMode === 'revision') {
      const detail = revisionDetail.trim();
      const reason = modalReason.trim();
      let hasErr = false;
      if (!detail) {
        setRevisionDetailError('E8.1 (A7.1): Vui lòng nhập rõ nội dung cần chỉnh sửa bắt buộc.');
        hasErr = true;
      } else {
        setRevisionDetailError('');
      }
      if (!reason) {
        setModalReasonError('E8.1 (APR-03): Vui lòng nhập lý do yêu cầu chỉnh sửa bắt buộc.');
        hasErr = true;
      } else {
        setModalReasonError('');
      }
      if (hasErr) return;
      void submitDecision('revision', reason, detail);
      return;
    }

    if (dialogMode === 'reject') {
      const reason = modalReason.trim();
      if (!reason) {
        setModalReasonError('E8.1 (APR-03): Vui lòng nhập lý do từ chối hoặc nhận xét bắt buộc trước khi xác nhận.');
        return;
      }
      setModalReasonError('');
      void submitDecision('reject', reason);
    }
  }

  if (stepChanged) {
    return (
      <Alert
        tone="danger"
        title="Không thể xử lý bước duyệt này (E4.1 / E4.2 / E4.3 / E9.1)"
        action={<Button variant="secondary" onClick={onReload}>Tải lại</Button>}
      >
        {apiError}
      </Alert>
    );
  }

  return (
    <>
      <PaymentCard title={stepHeading}>
        {apiError && !dialogMode && (
          <Alert tone="danger" title="Không thể ghi nhận quyết định phê duyệt">
            {apiError}
          </Alert>
        )}

        <TextAreaField
          label="Nhận xét"
          required
          rows={3}
          maxLength={2000}
          placeholder="Nhập nhận xét đối chiếu số liệu, đơn giá và kết quả đối soát…"
          value={comment}
          error={commentError}
          disabled={busy}
          onChange={(e) => {
            setComment(e.target.value);
            if (commentError && e.target.value.trim()) setCommentError('');
          }}
        />

        <div className="pay-footer-actions">
          <Button
            variant="secondary"
            className="pay-button--danger-outline"
            disabled={busy}
            onClick={() => openModal('reject')}
          >
            Từ chối
          </Button>
          <Button variant="secondary" disabled={busy} onClick={() => openModal('revision')}>
            Yêu cầu bổ sung
          </Button>
          <Button
            disabled={busy || !approval.canApprove}
            title={!approval.canApprove ? `Không thể chọn ${primaryActionLabel} khi dữ liệu nguồn đã thay đổi hoặc có yêu cầu chờ duyệt` : undefined}
            onClick={handleApproveClick}
          >
            {busy && !dialogMode ? 'Đang xử lý…' : primaryActionLabel}
          </Button>
        </div>
      </PaymentCard>

      {dialogMode === 'sign' && (
        <PaymentBoardSignatureDialog code={statement.code} busy={busy} error={apiError}
          onClose={() => setDialogMode(null)}
          onConfirm={(canvas) => submitDecision('approve', comment.trim(), undefined, canvas)} />
      )}

      {dialogMode === 'revision' && (
        <Dialog
          title={`Yêu cầu bổ sung ${statement.code}`}
          className="pay-dialog--figma"
          hideCloseButton
          tone="warning"
          width={560}
          initialFocus="first"
          onClose={() => {
            if (!busy) setDialogMode(null);
          }}
          actions={
            <>
              <Button variant="secondary" disabled={busy} onClick={() => setDialogMode(null)}>
                Hủy
              </Button>
              <Button disabled={busy} onClick={handleModalConfirm}>
                {busy ? 'Đang gửi…' : 'Gửi yêu cầu bổ sung'}
              </Button>
            </>
          }
        >
          <div className="pay-dialog-body">
            <p className="pay-dialog-summary">
              Bảng chuyển sang Yêu cầu sửa (Revision), lượt duyệt #{statement.approval?.rounds[0]?.no ?? 1} dừng và thông báo người lập bảng chỉnh sửa (SYS-PAY-14).
            </p>
            {apiError && (
              <Alert tone="danger" title="Không gửi được yêu cầu chỉnh sửa">
                {apiError}
              </Alert>
            )}
            <TextAreaField
              label="Nội dung cần chỉnh sửa"
              required
              rows={3}
              maxLength={2000}
              placeholder="Nêu cụ thể dòng dịch vụ, sản lượng, đơn giá hoặc phụ lục cần điều chỉnh…"
              value={revisionDetail}
              error={revisionDetailError}
              disabled={busy}
              onChange={(e) => {
                setRevisionDetail(e.target.value);
                if (revisionDetailError && e.target.value.trim()) setRevisionDetailError('');
              }}
            />
            <TextAreaField
              label="Lý do yêu cầu chỉnh sửa"
              required
              rows={3}
              maxLength={2000}
              placeholder="Nhập căn cứ, lý do yêu cầu Kế toán chỉnh sửa và đối soát lại…"
              value={modalReason}
              error={modalReasonError}
              disabled={busy}
              onChange={(e) => {
                setModalReason(e.target.value);
                if (modalReasonError && e.target.value.trim()) setModalReasonError('');
              }}
            />
          </div>
        </Dialog>
      )}

      {dialogMode === 'reject' && (
        <Dialog
          title={`Từ chối bảng thanh toán ${statement.code}`}
          className="pay-dialog--figma"
          hideCloseButton
          tone="danger"
          width={560}
          initialFocus="first"
          onClose={() => {
            if (!busy) setDialogMode(null);
          }}
          actions={
            <>
              <Button variant="secondary" disabled={busy} onClick={() => setDialogMode(null)}>
                Hủy
              </Button>
              <Button variant="danger" disabled={busy} onClick={handleModalConfirm}>
                {busy ? 'Đang xử lý…' : 'Xác nhận từ chối'}
              </Button>
            </>
          }
        >
          <div className="pay-dialog-body">
            <p className="pay-dialog-summary">
              Cảnh báo (APR-04): Bảng chuyển sang Bị từ chối (Rejected) sẽ kết thúc xử lý và KHÔNG ĐƯỢC trình lại. Nếu vẫn cần thu phí, Kế toán phải lập bảng mới (SYS-PAY-01).
            </p>
            {apiError && (
              <Alert tone="danger" title="Không thể từ chối bảng thanh toán">
                {apiError}
              </Alert>
            )}
            <TextAreaField
              label="Lý do từ chối"
              required
              rows={3}
              maxLength={2000}
              placeholder="Nhập lý do từ chối bảng thanh toán…"
              value={modalReason}
              error={modalReasonError}
              disabled={busy}
              onChange={(e) => {
                setModalReason(e.target.value);
                if (modalReasonError && e.target.value.trim()) setModalReasonError('');
              }}
            />
          </div>
        </Dialog>
      )}
    </>
  );
}

function formatStepTitle(step: PaymentApprovalStepView) {
  const dept = paymentStepDepartment(step);
  return dept === 'KTOAN'
    ? `${step.name || 'Duyệt kế toán'} (Phòng Kế toán)`
    : `${step.name || 'Ký duyệt'} (Ban Giám đốc)`;
}
