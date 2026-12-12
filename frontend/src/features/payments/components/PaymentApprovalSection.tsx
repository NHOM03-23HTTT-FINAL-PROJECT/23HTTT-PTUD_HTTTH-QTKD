import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatDateTime } from '@/utils/format';
import { newPaymentIdempotencyKey, paymentsApi } from '../api/paymentsApi';
import type { PaymentApprovalRoundView, PaymentApprovalStepView, PaymentDetail } from '../types/payment';
import { PAYMENT_DECISION_LABEL, PAYMENT_STEP_BADGE, paymentError } from '../utils/paymentFormat';
import { PaymentCard } from './PaymentParts';

type PaymentApprovalAlertsProps = {
  statement: PaymentDetail;
  readOnlyApproverView: boolean;
};

/**
 * Các banner thông báo ngữ cảnh phê duyệt trên trang chi tiết (Frames 04.3, 04.5, 04.6, 05.5, 05.6, 05.7, 05.9).
 */
export function PaymentApprovalAlerts({ statement, readOnlyApproverView }: PaymentApprovalAlertsProps) {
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
  const blockingChecks = approval?.submitBlockers.filter((blocker) => blocker.code !== 'NO_ACCOUNTING_MANAGER') ?? [];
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
        {finalStep?.decidedAt ? ` lúc ${formatDateTime(finalStep.decidedAt)}` : ''} · Lượt duyệt #{latestRound.no} hoàn tất. Hệ thống đã gửi thông báo nội bộ cho Nhân viên Kế toán lập bảng để chuyển sang Gửi ký điện tử (SYS-PAY-07).
      </Alert>
    );
  }

  if (statement.status === 'Submitted' && latestRound) {
    const step1 = latestRound.steps.find((s) => s.order === 1);
    const step2 = latestRound.steps.find((s) => s.order === 2);

    if (readOnlyApproverView) {
      return (
        <Alert tone="danger" title="Không thể xử lý bước duyệt này (E4.1 / E4.2 / E4.3 / E9.1)">
          {step1?.state !== 'Approved'
            ? `Bước 1 (${step1?.name ?? 'Duyệt kế toán'}${step1?.assigneeName ? ` – ${step1.assigneeName}` : ''}) chưa hoàn tất. Chỉ người được phân công ở bước hiện tại mới có quyền xử lý (APR-01 / APR-02).`
            : 'Bạn không phải người được phân công ở bước phê duyệt hiện tại (APR-01) nên chỉ xem ở chế độ chỉ đọc.'}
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

    // Frame 05.7: Step 1 approved, Step 2 waiting for Board assignment (A10)
    if (step1?.state === 'Approved' && step2?.state === 'WaitingAssignment') {
      return (
        <Alert tone="info" title="Đã duyệt bước Duyệt kế toán · Chờ phân công bước Phê duyệt (A10)">
          {step1.assigneeName ?? 'Người duyệt bước 1'} đã duyệt bước 1
          {step1.decidedAt ? ` lúc ${formatDateTime(step1.decidedAt)}` : ''}. Bước Phê duyệt đã chuyển sang Chờ phân công và thông báo Giám đốc chỉ định người duyệt (SYS-PAY-16); bảng giữ trạng thái Trình duyệt.
        </Alert>
      );
    }

    // Frame 04.3: Submitted and waiting for Step 1 assignment
    if (step1?.state === 'WaitingAssignment') {
      return (
        <Alert tone="success" title={`Đã trình duyệt ${statement.code}`}>
          Đã tạo Lượt duyệt #{latestRound.no} · bước Duyệt kế toán chuyển sang Chờ phân công và đã thông báo Kế toán trưởng (SYS-PAY-16). Số liệu bị khóa sửa trực tiếp.
        </Alert>
      );
    }

  }

  return null;
}

export function PaymentRouteCard({
  statement,
  readOnlyHint,
}: {
  statement: PaymentDetail;
  readOnlyHint?: boolean;
}) {
  const rounds = statement.approval?.rounds ?? [];
  const [selectedRoundId, setSelectedRoundId] = useState<string | null>(null);
  if (rounds.length === 0) return null;

  const round = rounds.find((r) => r.id === selectedRoundId) ?? rounds[0];
  const subtitle = computeRouteSubtitle(round, statement.approval?.currentStepOrder ?? null, readOnlyHint);

  return (
    <PaymentCard title="Tuyến duyệt" subtitle={subtitle}>
      {rounds.length > 1 && (
        <div className="pay-round-tabs" role="tablist" aria-label="Các lượt phê duyệt">
          {rounds.map((r) => {
            const active = r.id === round.id;
            return (
              <button
                key={r.id}
                type="button"
                role="tab"
                aria-selected={active}
                className={active ? 'pay-round-chip pay-round-chip--active' : 'pay-round-chip'}
                onClick={() => setSelectedRoundId(r.id)}
              >
                Lượt #{r.no}
              </button>
            );
          })}
        </div>
      )}

      <ol className="pay-route-list">
        {round.steps.map((step) => {
          const badge = PAYMENT_STEP_BADGE[step.state] ?? { label: step.state, tone: 'neutral' as const };
          return (
            <li key={step.id} className="pay-route-item">
              <div className="pay-route-item__main">
                <span className="pay-route-item__index">{step.order}</span>
                <div>
                  <p className="pay-route-item__title">{formatStepTitle(step)}</p>
                  <p className="pay-route-item__sub">{formatStepSubtitle(round, step)}</p>
                </div>
              </div>
              <StatusBadge label={badge.label} tone={badge.tone} />
            </li>
          );
        })}
      </ol>
    </PaymentCard>
  );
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
export function PaymentDecisionCard({ statement, onDecided, onReload }: PaymentDecisionCardProps) {
  const { showToast } = useToast();
  const approval = statement.approval;
  const [comment, setComment] = useState('');
  const [commentError, setCommentError] = useState('');
  const [busy, setBusy] = useState(false);
  const [apiError, setApiError] = useState('');
  const [stepChanged, setStepChanged] = useState(false);

  // Dialog mode: 'revision' (05.4) | 'reject' (05.8) | null
  const [dialogMode, setDialogMode] = useState<'revision' | 'reject' | null>(null);
  const [revisionDetail, setRevisionDetail] = useState('');
  const [revisionDetailError, setRevisionDetailError] = useState('');
  const [modalReason, setModalReason] = useState('');
  const [modalReasonError, setModalReasonError] = useState('');
  const [idemKey, setIdemKey] = useState(() => newPaymentIdempotencyKey());

  if (!approval?.canDecide || !approval.currentRoundId || !approval.currentStepId) {
    return null;
  }

  const stepOrder = approval.currentStepOrder ?? 1;
  const stepHeading =
    stepOrder === 1
      ? 'Quyết định bước 1 · Duyệt kế toán (Phòng Kế toán)'
      : 'Quyết định bước 2 · Phê duyệt (Ban Giám đốc)';

  async function submitDecision(action: 'approve' | 'revision' | 'reject', text: string, detail?: string) {
    if (busy || stepChanged || !approval?.currentRoundId || !approval.currentStepId) return;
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
        },
        idemKey,
      );
      setIdemKey(newPaymentIdempotencyKey());
      setDialogMode(null);
      onDecided(outcome.statement);

      if (outcome.result === 'step1-approved') {
        showToast({
          title: 'Đã duyệt bước Duyệt kế toán',
          description: `${statement.code} chuyển bước Phê duyệt sang chờ Giám đốc phân công.`,
        });
      } else if (outcome.result === 'approved') {
        showToast({
          title: 'Đã hoàn tất phê duyệt bảng thanh toán',
          description: `${statement.code} chuyển sang Đã duyệt và đã thông báo Kế toán gửi ký.`,
        });
      } else if (outcome.result === 'revision') {
        showToast({
          title: 'Đã gửi yêu cầu chỉnh sửa',
          description: `${statement.code} chuyển về Yêu cầu sửa và thông báo người lập bảng.`,
        });
      } else {
        showToast({
          title: 'Đã từ chối bảng thanh toán',
          description: `${statement.code} chuyển sang Bị từ chối và kết thúc luồng duyệt.`,
        });
      }
    } catch (failure) {
      setApiError(paymentError(failure));
      if (failure instanceof ApiError && [
        'VERSION_MISMATCH', 'STEP_ALREADY_PROCESSED', 'STEP_OUT_OF_ORDER', 'NOT_ASSIGNEE', 'PAYMENT_NOT_SUBMITTED',
      ].includes(failure.code)) {
        setStepChanged(true);
        setDialogMode(null);
      }
      setIdemKey(newPaymentIdempotencyKey());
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
            Yêu cầu chỉnh sửa
          </Button>
          <Button
            disabled={busy || !approval.canApprove}
            title={!approval.canApprove ? 'Không thể chọn Duyệt khi dữ liệu nguồn đã thay đổi hoặc có yêu cầu chờ duyệt' : undefined}
            onClick={handleApproveClick}
          >
            {busy && !dialogMode ? 'Đang xử lý…' : 'Duyệt'}
          </Button>
        </div>
      </PaymentCard>

      {dialogMode === 'revision' && (
        <Dialog
          title={`Yêu cầu chỉnh sửa ${statement.code}`}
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
                {busy ? 'Đang gửi…' : 'Gửi yêu cầu chỉnh sửa'}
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
  return step.order === 1 ? 'Duyệt kế toán (Phòng Kế toán)' : 'Phê duyệt (Ban Giám đốc)';
}

function formatStepSubtitle(round: PaymentApprovalRoundView, step: PaymentApprovalStepView) {
  if (step.state === 'Approved') {
    return `${step.assigneeName ?? 'Người duyệt'} · Đã duyệt${step.decidedAt ? ` ${formatDateTime(step.decidedAt)}` : ''}`;
  }
  if (step.state === 'RevisionRequested') {
    return `${step.assigneeName ?? 'Người duyệt'} · Yêu cầu chỉnh sửa${step.decidedAt ? ` ${formatDateTime(step.decidedAt)}` : ''}`;
  }
  if (step.state === 'Rejected') {
    return `${step.assigneeName ?? 'Người duyệt'} · Đã từ chối${step.decidedAt ? ` ${formatDateTime(step.decidedAt)}` : ''}`;
  }
  if (step.state === 'InProgress') {
    return `${step.assigneeName ?? 'Đã phân công'} (người được phân công · SYS-PAY-16)`;
  }
  if (step.state === 'WaitingAssignment') {
    return step.order === 1
      ? 'Chờ Kế toán trưởng phân công (SYS-PAY-16)'
      : 'Chờ Giám đốc phân công (SYS-PAY-16)';
  }
  if (step.state === 'Skipped') {
    return round.result === 'Rejected'
      ? 'Không thực hiện do bước trước đã từ chối'
      : 'Không thực hiện do lượt duyệt đã dừng';
  }
  return 'Chờ Giám đốc phân công sau bước 1';
}

function computeRouteSubtitle(
  round: PaymentApprovalRoundView,
  currentStepOrder?: number | null,
  readOnlyHint?: boolean,
) {
  if (round.result === 'Rejected') {
    return `Lượt duyệt #${round.no} · Đã kết thúc (Từ chối)`;
  }
  if (round.result === 'Completed') {
    return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} · Hoàn tất`;
  }
  if (round.result === 'RevisionRequested') {
    return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} · Đã dừng (Yêu cầu sửa)`;
  }
  if (readOnlyHint) {
    return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} (chế độ chỉ đọc)`;
  }
  const step1 = round.steps.find((s) => s.order === 1);
  const step2 = round.steps.find((s) => s.order === 2);
  if (step1?.state === 'Approved' && step2?.state === 'WaitingAssignment') {
    return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} · Đang ở bước 2/2`;
  }
  if (currentStepOrder === 1 && round.submissionNote) {
    return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} · Ghi chú trình: ${round.submissionNote}`;
  }
  return `Tuyến cố định 2 bước · Lượt duyệt #${round.no} (Duyệt kế toán → Phê duyệt)`;
}
