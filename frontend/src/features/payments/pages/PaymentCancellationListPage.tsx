import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import './PaymentCancellation.css';
import { formatDate, formatMoney } from '@/utils/format';
import {
  PAYMENT_STATUS_LABEL, PAYMENT_STATUS_TONE, paymentCancellationApi, type PaymentStatementPage, type PaymentStatementQuery,
} from '../api/paymentCancellationApi';

const SIZES = [10, 20, 50] as const;

type State = { kind: 'loading' } | { kind: 'ok'; data: PaymentStatementPage } | { kind: 'error'; message: string };

const EMPTY: PaymentStatementQuery = { q: '', status: '', period: '', page: 1, size: 20 };

/** Danh sách bảng thanh toán để Kế toán chọn bảng cần đề nghị hủy. */
export function PaymentCancellationListPage() {
  const navigate = useNavigate();
  const [query, setQuery] = useState(EMPTY);
  const [draft, setDraft] = useState(EMPTY);
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    paymentCancellationApi.search(query, controller.signal)
      .then((data) => setState({ kind: 'ok', data }))
      .catch((error) => {
        if (controller.signal.aborted) return;
        const code = (error as { code?: string })?.code;
        setState({ kind: 'error', message: code === 'INVALID_QUERY' ? 'Điều kiện lọc không hợp lệ.' : 'Không tải được danh sách. Vui lòng thử lại.' });
      });
    return () => controller.abort();
  }, [query, attempt]);

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Đề nghị hủy bảng thanh toán</h1>
          <p>Chọn bảng thanh toán chưa phát hành cần hủy và gửi đề nghị để Ban Giám đốc quyết định.</p>
        </div>
      </div>
      <section className="price-card">
        <form className="price-filter payment-filter" role="search" onSubmit={(e) => { e.preventDefault(); setQuery({ ...draft, page: 1, size: query.size }); }}>
          <label>Hợp đồng hoặc khách hàng
            <input className="price-input" placeholder="Mã hợp đồng hoặc tên khách hàng" maxLength={200} value={draft.q}
              onChange={(e) => setDraft((d) => ({ ...d, q: e.target.value }))} />
          </label>
          <label>Kỳ tính phí<input className="price-input" type="month" value={draft.period} onChange={(e) => setDraft((d) => ({ ...d, period: e.target.value }))} /></label>
          <label>Trạng thái
            <select className="price-input" value={draft.status} onChange={(e) => setDraft((d) => ({ ...d, status: e.target.value }))}>
              <option value="">Tất cả</option>
              {Object.entries(PAYMENT_STATUS_LABEL).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>
          <div className="payment-filter__actions">
            <Button type="submit" variant="secondary">Lọc</Button>
            <Button variant="ghost" onClick={() => { setDraft(EMPTY); setQuery(EMPTY); }}>Đặt lại</Button>
          </div>
        </form>
        {state.kind === 'loading' && <p role="status">Đang tải bảng thanh toán…</p>}
        {state.kind === 'error' && (
          <Alert tone="danger" title="Không tải được bảng thanh toán">
            {state.message} <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
          </Alert>
        )}
        {state.kind === 'ok' && state.data.items.length === 0 && (
          <p className="price-empty">Không có bảng thanh toán phù hợp.</p>
        )}
        {state.kind === 'ok' && state.data.items.length > 0 && (
          <>
            <div className="price-table-wrap">
              <table className="price-table price-table--clickable">
                <thead><tr><th>Bảng thanh toán</th><th>Khách hàng</th><th>Tổng tiền</th><th>Ngày lập</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {state.data.items.map((s) => (
                    <tr key={s.id} onClick={() => navigate(ROUTES.paymentCancellationDetail(s.id))}>
                      <td>
                        <Link to={ROUTES.paymentCancellationDetail(s.id)} onClick={(e) => e.stopPropagation()}><strong>{s.contractCode}</strong></Link>
                        <div className="price-table__sub">Kỳ {s.billingPeriod}</div>
                      </td>
                      <td>{s.customerName}</td>
                      <td>{formatMoney(s.totalAmount)}</td>
                      <td>{formatDate(s.createdAt)}</td>
                      <td>
                        <StatusBadge label={PAYMENT_STATUS_LABEL[s.status] ?? s.status} tone={PAYMENT_STATUS_TONE[s.status] ?? 'neutral'} />
                        {s.pendingCancellation && <div className="price-table__sub">Đề nghị hủy chờ duyệt</div>}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={state.data.page} total={state.data.total} size={state.data.size} sizes={SIZES} unit="bảng thanh toán"
              onPageChange={(page) => setQuery((q) => ({ ...q, page }))} onSizeChange={(size) => setQuery((q) => ({ ...q, size, page: 1 }))} />
          </>
        )}
      </section>
    </>
  );
}
