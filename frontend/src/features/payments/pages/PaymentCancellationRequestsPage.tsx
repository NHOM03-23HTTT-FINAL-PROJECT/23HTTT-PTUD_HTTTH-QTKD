import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { formatDateTime } from '@/utils/format';
import { PAYMENT_STATUS_LABEL, PAYMENT_STATUS_TONE, paymentCancellationApi, type PendingCancellation } from '../api/paymentCancellationApi';

type State = { kind: 'loading' } | { kind: 'ok'; items: PendingCancellation[] } | { kind: 'error' };

/** Danh sách đề nghị hủy bảng thanh toán chờ Ban Giám đốc quyết định, cũ nhất trước. */
export function PaymentCancellationRequestsPage() {
  const navigate = useNavigate();
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    paymentCancellationApi.pending(controller.signal)
      .then((items) => setState({ kind: 'ok', items }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, [attempt]);

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Đề nghị hủy chờ duyệt</h1>
          <p>Đề nghị hủy bảng thanh toán chưa phát hành do Phòng Kế toán gửi, chờ Ban Giám đốc quyết định.</p>
        </div>
      </div>
      <section className="price-card">
        {state.kind === 'loading' && <p role="status">Đang tải đề nghị hủy…</p>}
        {state.kind === 'error' && (
          <Alert tone="danger" title="Không tải được danh sách">
            Vui lòng thử lại. <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
          </Alert>
        )}
        {state.kind === 'ok' && state.items.length === 0 && <p className="price-empty">Không có đề nghị hủy nào đang chờ duyệt.</p>}
        {state.kind === 'ok' && state.items.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table price-table--clickable">
              <thead><tr><th>Bảng thanh toán</th><th>Khách hàng</th><th>Kỳ</th><th>Trạng thái</th><th>Người đề nghị</th><th>Gửi lúc</th></tr></thead>
              <tbody>
                {state.items.map(({ requestId, statement: s, requestedBy, requestedAt, reason }) => (
                  <tr key={requestId} onClick={() => navigate(ROUTES.paymentCancellationDetail(s.id))}>
                    <td>
                      <Link to={ROUTES.paymentCancellationDetail(s.id)} onClick={(e) => e.stopPropagation()}><strong>{s.contractCode}</strong></Link>
                      <div className="price-table__sub">{reason}</div>
                    </td>
                    <td>{s.customerName}</td>
                    <td>{s.billingPeriod}</td>
                    <td><StatusBadge label={PAYMENT_STATUS_LABEL[s.status] ?? s.status} tone={PAYMENT_STATUS_TONE[s.status] ?? 'neutral'} /></td>
                    <td>{requestedBy}</td>
                    <td>{formatDateTime(requestedAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  );
}
