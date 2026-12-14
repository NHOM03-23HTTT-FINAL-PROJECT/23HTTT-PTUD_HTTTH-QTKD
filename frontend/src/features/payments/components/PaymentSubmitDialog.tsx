import { useCallback, useEffect, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { newPaymentIdempotencyKey, paymentsApi } from '../api/paymentsApi';
import type { PaymentDetail, PaymentSubmitPreview, PaymentSubmitRouteStep } from '../types/payment';
import { formatMoney, paymentError, SUBMIT_ROUTE_BLOCKER_CODES } from '../utils/paymentFormat';

type PaymentSubmitDialogProps = {
  statement: PaymentDetail;
  onClose: () => void;
  onSubmitted: (updated: PaymentDetail, roundNo: number) => void;
};

/**
 * SYS-PAY-04 · Hộp thoại xác nhận trình duyệt bảng thanh toán (Frames 04.1, 04.2, 04.4).
 * Hiển thị tuyến duyệt theo vai trò người lập và giá trị hợp đồng (1, 2 hoặc 3 bước:
 * < 2 tỷ Phó Giám đốc ký duyệt; >= 2 tỷ Phó Giám đốc duyệt trước rồi lên Tổng Giám đốc ký duyệt);
 * chặn trình khi thiếu nhân sự hợp lệ (E7.1) hoặc vi phạm điều kiện nguồn/đối soát (E4).
 */
export function PaymentSubmitDialog({ statement, onClose, onSubmitted }: PaymentSubmitDialogProps) {
  const [preview, setPreview] = useState<PaymentSubmitPreview | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [note, setNote] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [idemKey, setIdemKey] = useState(() => newPaymentIdempotencyKey());

  const loadPreview = useCallback(async () => {
    setLoading(true);
    setLoadError('');
    try {
      const res = await paymentsApi.submitPreview(statement.code);
      setPreview(res);
    } catch (err) {
      setPreview(null);
      setLoadError(paymentError(err));
    } finally {
      setLoading(false);
    }
  }, [statement.code]);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setLoadError('');
    paymentsApi
      .submitPreview(statement.code)
      .then((res) => {
        if (active) setPreview(res);
      })
      .catch((err) => {
        if (active) setLoadError(paymentError(err));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [statement.code]);

  async function handleConfirm() {
    if (!preview?.canSubmit || loading || loadError || submitting) return;
    setSubmitting(true);
    setSubmitError('');
    try {
      const outcome = await paymentsApi.submit(
        statement.code,
        preview.version,
        note.trim() || null,
        idemKey,
        {
          expectedRouteKey: preview.routeKey ?? null,
          expectedTargetBoardRole: preview.targetBoardRole ?? null,
        },
      );
      onSubmitted(outcome.statement, outcome.roundNo);
    } catch (failure) {
      setSubmitError(paymentError(failure));
      if (failure instanceof ApiError && (failure.code === 'ROUTE_CHANGED' || failure.code === 'VERSION_MISMATCH')) {
        setIdemKey(newPaymentIdempotencyKey());
        void loadPreview();
      }
    } finally {
      setSubmitting(false);
    }
  }

  const nextRoundNo = preview?.nextRoundNo ?? (statement.approval?.rounds.length ?? 0) + 1;
  const isResubmit = preview?.isResubmit ?? nextRoundNo > 1;
  const routeSteps: PaymentSubmitRouteStep[] = preview?.steps ?? [];
  const stepCount = routeSteps.length > 0
    ? routeSteps.length
    : preview?.routeType === 'one-step'
      ? 1
      : preview?.routeType === 'three-step'
        ? 3
        : 2;
  const missingFirstStepActor = preview?.blockers.some((b) => SUBMIT_ROUTE_BLOCKER_CODES.has(b.code)) ?? false;
  const canConfirm = !!preview && preview.canSubmit && !loading && !loadError && !submitting;

  const dialogTitle = isResubmit
    ? `Trình lại ${statement.code} · Lượt duyệt #${nextRoundNo}`
    : `Trình duyệt ${statement.code}`;

  const routeSummaryText = routeSteps.length > 0
    ? routeSteps.map((s) => s.name).join(' → ')
    : stepCount === 1
      ? 'Ký duyệt (Phó Giám đốc)'
      : stepCount === 3
        ? 'Duyệt kế toán → Duyệt Phó Giám đốc → Ký duyệt (Tổng Giám đốc)'
        : 'Duyệt kế toán → Ký duyệt (Phó Giám đốc)';
  const stepCountText = `Tuyến ${stepCount} bước`;
  const contractValueText = typeof preview?.contractValue === 'number'
    ? ` · Giá trị HĐ: ${formatMoney(preview.contractValue)} ₫`
    : '';

  return (
    <Dialog
      title={dialogTitle}
      className="pay-dialog--figma"
      hideCloseButton
      tone={missingFirstStepActor ? 'danger' : 'info'}
      width={640}
      initialFocus="first"
      onClose={() => {
        if (!submitting) onClose();
      }}
      actions={
        <>
          <Button variant="secondary" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button disabled={!canConfirm} onClick={handleConfirm}>
            {submitting ? 'Đang trình…' : 'Xác nhận trình'}
          </Button>
        </>
      }
    >
      <div className="pay-dialog-body">
        <p className="pay-dialog-summary">
          {isResubmit
            ? `Trình lại sau chỉnh sửa (SYS-PAY-14) & đối soát lại (SYS-PAY-02/03). Lượt duyệt #${nextRoundNo - 1} (Yêu cầu sửa) được giữ nguyên lịch sử.`
            : `Bảng ${statement.code} · Khách hàng: ${statement.customerName} · Hợp đồng: ${statement.contractCode} · Kỳ ${formatPeriod(statement.billingPeriod)} · ${statement.lines.length} dòng dịch vụ · Tổng tiền: ${formatMoney(statement.totalAmount)} ₫. Số liệu bị khóa sửa sau khi trình.`}
        </p>

        {loading && <p role="status">Đang kiểm tra điều kiện trình duyệt…</p>}

        {loadError && (
          <Alert tone="danger" title="Không kiểm tra được điều kiện trình duyệt">
            {loadError}
          </Alert>
        )}

        {submitError && (
          <Alert tone="danger" title="Không thể trình duyệt bảng thanh toán">
            {submitError}
          </Alert>
        )}

        {preview && preview.blockers.length > 0 && (
          <Alert
            tone="danger"
            title={
              missingFirstStepActor
                ? 'Chưa có người xử lý hợp lệ cho bước đầu (E7.1)'
                : 'Chưa đủ điều kiện trình duyệt bảng thanh toán'
            }
          >
            {preview.blockers.map((b) => b.message).join(' ')}
          </Alert>
        )}

        <section className="pay-dialog-card" aria-label="Tuyến duyệt áp dụng cho lần trình này">
          <div className="pay-dialog-card__header">
            <h3>Tuyến duyệt áp dụng cho lần trình này</h3>
            <p>
              {isResubmit
                ? `${stepCountText} (${routeSummaryText})${contractValueText} · Lượt duyệt #${nextRoundNo} (tạo mới độc lập Lượt #${nextRoundNo - 1})`
                : missingFirstStepActor
                  ? `${stepCountText} · ${routeSummaryText}${contractValueText}`
                  : `${stepCountText} · Lượt duyệt #${nextRoundNo} (${routeSummaryText})${contractValueText}`}
            </p>
          </div>
          {routeSteps.length > 0 && (
            <ol className="pay-route-list">
              {routeSteps.map((step, idx) => {
                const isFirst = idx === 0;
                const deptLabel = step.department === 'KTOAN' ? 'Phòng Kế toán' : 'Ban Giám đốc';
                const stepDescription =
                  step.mode === 'AssignByManager'
                    ? step.ready
                      ? `Chờ Kế toán trưởng${step.recipientName ? ` (${step.recipientName})` : ''} phân công hoặc tự nhận sau khi trình (SYS-PAY-16)`
                      : !preview?.accountingManagerName
                        ? 'Không tìm thấy Kế toán trưởng hoạt động'
                        : 'Chưa có nhân sự Phòng Kế toán đủ điều kiện duyệt'
                    : isFirst
                      ? step.ready
                        ? `Chuyển thẳng ngay khi trình tới ${step.targetRoleLabel}${step.recipientName ? ` – ${step.recipientName}` : ''}`
                        : `Chưa có ${step.targetRoleLabel} đang hoạt động và đủ quyền`
                      : `Chuyển thẳng tới ${step.targetRoleLabel}${step.recipientName ? ` – ${step.recipientName}` : ''} sau khi bước ${step.order - 1} được duyệt`;

                const badge =
                  isFirst && !step.ready
                    ? { label: 'Thiếu người xử lý', tone: 'danger' as const }
                    : isFirst && step.mode === 'AssignByManager'
                      ? { label: 'Chờ phân công', tone: 'warning' as const }
                      : isFirst
                        ? { label: step.requiresSignature ? 'Ký duyệt cuối' : 'Chuyển thẳng', tone: 'info' as const }
                        : step.requiresSignature
                          ? { label: 'Ký duyệt cuối', tone: 'neutral' as const }
                          : { label: 'Chưa đến lượt', tone: 'neutral' as const };

                return (
                  <li key={step.order} className="pay-route-item">
                    <div className="pay-route-item__main">
                      <span className="pay-route-item__index">{step.order}</span>
                      <div>
                        <p className="pay-route-item__title">{step.name} ({deptLabel})</p>
                        <p className="pay-route-item__sub">{stepDescription}</p>
                      </div>
                    </div>
                    <StatusBadge label={badge.label} tone={badge.tone} />
                  </li>
                );
              })}
            </ol>
          )}
        </section>

        <TextAreaField
          label={isResubmit ? `Ghi chú trình lại (Lượt #${nextRoundNo})` : 'Ghi chú trình'}
          rows={3}
          maxLength={2000}
          placeholder="Nhập ghi chú đối soát hoặc thuyết minh số liệu gửi người duyệt (không bắt buộc)…"
          value={note}
          disabled={submitting}
          onChange={(e) => setNote(e.target.value)}
        />
      </div>
    </Dialog>
  );
}
