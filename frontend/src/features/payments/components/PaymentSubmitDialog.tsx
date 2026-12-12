import { useEffect, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { newPaymentIdempotencyKey, paymentsApi } from '../api/paymentsApi';
import type { PaymentDetail, PaymentSubmitPreview } from '../types/payment';
import { formatMoney, paymentError } from '../utils/paymentFormat';

type PaymentSubmitDialogProps = {
  statement: PaymentDetail;
  onClose: () => void;
  onSubmitted: (updated: PaymentDetail, roundNo: number) => void;
};

/**
 * SYS-PAY-04 · Hộp thoại xác nhận trình duyệt bảng thanh toán (Frames 04.1, 04.2, 04.4).
 * Hiển thị tuyến cố định 2 bước (Duyệt kế toán -> Phê duyệt), chặn trình khi thiếu Kế toán trưởng hoạt động (E7.1)
 * hoặc vi phạm điều kiện nguồn/đối soát (E4).
 */
export function PaymentSubmitDialog({ statement, onClose, onSubmitted }: PaymentSubmitDialogProps) {
  const [preview, setPreview] = useState<PaymentSubmitPreview | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [note, setNote] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [idemKey] = useState(() => newPaymentIdempotencyKey());

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setLoadError('');
    paymentsApi
      .submitPreview(statement.code)
      .then((res) => {
        if (!cancelled) setPreview(res);
      })
      .catch((err) => {
        if (!cancelled) setLoadError(paymentError(err));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [statement.code]);

  async function handleConfirm() {
    if (!preview?.canSubmit || submitting) return;
    setSubmitting(true);
    setSubmitError('');
    try {
      const outcome = await paymentsApi.submit(statement.code, preview.version, note.trim() || null, idemKey);
      onSubmitted(outcome.statement, outcome.roundNo);
    } catch (failure) {
      setSubmitError(paymentError(failure));
    } finally {
      setSubmitting(false);
    }
  }

  const nextRoundNo = preview?.nextRoundNo ?? (statement.approval?.rounds.length ?? 0) + 1;
  const isResubmit = preview?.isResubmit ?? nextRoundNo > 1;
  const missingManager = preview?.blockers.some((b) => b.code === 'NO_ACCOUNTING_MANAGER') ?? false;
  const canConfirm = !!preview && preview.canSubmit && !loading && !submitting;

  const dialogTitle = isResubmit
    ? `Trình lại ${statement.code} · Lượt duyệt #${nextRoundNo}`
    : `Trình duyệt ${statement.code}`;

  return (
    <Dialog
      title={dialogTitle}
      className="pay-dialog--figma"
      hideCloseButton
      tone={missingManager ? 'danger' : 'info'}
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
              missingManager
                ? 'Chưa có người có quyền phân công bước đầu (E7.1)'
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
                ? `Tuyến cố định 2 bước · Lượt duyệt #${nextRoundNo} (tạo mới độc lập Lượt #${nextRoundNo - 1})`
                : missingManager
                  ? 'Tuyến cố định 2 bước · Duyệt kế toán → Phê duyệt'
                  : `Tuyến cố định 2 bước · Lượt duyệt #${nextRoundNo} (Duyệt kế toán → Phê duyệt)`}
            </p>
          </div>
          <ol className="pay-route-list">
            <li className="pay-route-item">
              <div className="pay-route-item__main">
                <span className="pay-route-item__index">1</span>
                <div>
                  <p className="pay-route-item__title">Duyệt kế toán (Phòng Kế toán)</p>
                  <p className="pay-route-item__sub">
                    {missingManager
                      ? 'Không tìm thấy Kế toán trưởng hoạt động'
                      : 'Chờ Kế toán trưởng phân công sau khi trình (SYS-PAY-16)'}
                  </p>
                </div>
              </div>
              <StatusBadge
                label={missingManager ? 'Thiếu người phân công' : 'Chờ phân công'}
                tone={missingManager ? 'danger' : 'warning'}
              />
            </li>
            <li className="pay-route-item">
              <div className="pay-route-item__main">
                <span className="pay-route-item__index">2</span>
                <div>
                  <p className="pay-route-item__title">Phê duyệt (Ban Giám đốc)</p>
                  <p className="pay-route-item__sub">
                    {missingManager ? 'Chờ phân công sau bước 1' : 'Chờ Giám đốc phân công sau khi bước 1 hoàn tất'}
                  </p>
                </div>
              </div>
              <StatusBadge label="Chưa đến lượt" tone="neutral" />
            </li>
          </ol>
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
