import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentStatusBadge } from '../components/PaymentParts';
import type { PendingPaymentRevision } from '../types/payment';
import { SOURCES } from './PaymentRevisionPage';

type State = { kind: 'loading' } | { kind: 'ok'; items: PendingPaymentRevision[] } | { kind: 'error' };

/** Yêu cầu chỉnh sửa bảng thanh toán chờ Giám đốc duyệt, cũ nhất trước. */
export function PaymentRevisionRequestsPage() {
  const navigate = useNavigate();
  const [state, setState] = useState<State>({ kind: 'loading' });

  useEffect(() => {
    const controller = new AbortController();
    paymentsApi.pendingRevisions(controller.signal)
      .then((items) => setState({ kind: 'ok', items }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, []);

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Yêu cầu chỉnh sửa chờ duyệt</h1>
          <p>Yêu cầu chỉnh sửa bảng thanh toán đã trình duyệt do Phòng Kế toán gửi, chờ Giám đốc quyết định.</p>
        </div>
      </div>
      <section className="price-card">
        {state.kind === 'loading' && <p role="status">Đang tải yêu cầu chỉnh sửa…</p>}
        {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách">Vui lòng tải lại trang.</Alert>}
        {state.kind === 'ok' && state.items.length === 0 && <p className="price-empty">Không có yêu cầu chỉnh sửa nào đang chờ duyệt.</p>}
        {state.kind === 'ok' && state.items.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table price-table--clickable">
              <thead><tr><th>Bảng thanh toán</th><th>Khách hàng</th><th>Kỳ</th><th>Trạng thái bảng</th><th>Người yêu cầu</th><th>Gửi lúc</th></tr></thead>
              <tbody>
                {state.items.map((r) => (
                  <tr key={r.requestId} onClick={() => navigate(ROUTES.paymentRevisionReview(r.code))}>
                    <td>
                      <Link to={ROUTES.paymentRevisionReview(r.code)} onClick={(e) => e.stopPropagation()}><strong>{r.code}</strong></Link>
                      <div className="price-table__sub">{SOURCES.find((s) => s.value === r.source)?.label ?? r.source} · {r.reason}</div>
                    </td>
                    <td>{r.customerName}<div className="price-table__sub">{r.contractCode}</div></td>
                    <td>{formatPeriod(r.billingPeriod)}</td>
                    <td><PaymentStatusBadge status={r.status} /></td>
                    <td>{r.requestedBy}</td>
                    <td>{formatDateTime(r.requestedAt)}</td>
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
