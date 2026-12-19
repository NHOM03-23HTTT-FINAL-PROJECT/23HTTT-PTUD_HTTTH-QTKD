import { CheckboxFilter, ListFilters, SearchBox, FilterResults } from '@/components/data-table/ListFilters';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { Pagination } from '@/components/data-table/Pagination';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import './PaymentCancellation.css';
import { formatDate, formatMoney } from '@/utils/format';
import {
  PAYMENT_STATUS_LABEL, PAYMENT_STATUS_TONE, paymentCancellationApi, type PaymentStatementItem, type PaymentStatementPage, type PaymentStatementQuery,
} from '../api/paymentCancellationApi';

type State = { kind: 'loading' } | { kind: 'ok'; data: PaymentStatementPage } | { kind: 'error'; message: string };

const EMPTY: PaymentStatementQuery = { q: '', status: '', period: '', page: 1, size: 10 };

/** Danh sách bảng thanh toán để Kế toán chọn bảng cần đề nghị hủy. */
export function PaymentCancellationListPage({ embedded = false }: { embedded?: boolean }) {
  const navigate = useNavigate();
  const [query, setQuery] = useState(EMPTY);
  const [draft, setDraft] = useState(EMPTY);
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    paymentCancellationApi.search(query, controller.signal)
      .then((data) => { if (!controller.signal.aborted) setState({ kind: 'ok', data }); })
      .catch((error) => {
        if (controller.signal.aborted) return;
        const code = (error as { code?: string })?.code;
        setState({ kind: 'error', message: code === 'INVALID_QUERY' ? 'Điều kiện lọc không hợp lệ.' : 'Không tải được danh sách. Vui lòng thử lại.' });
      });
    return () => controller.abort();
  }, [query, attempt]);

  return (
    <div className="pay-page">
      {!embedded && <div className="page-header">
        <div className="page-header__title">
          <h1>Đề nghị hủy</h1>
        </div>
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={state.kind === 'loading'} onClick={() => setAttempt(n => n + 1)}><Icon name="refresh" size={16} /></Button>
      </div>}
        <ListFilters onSearch={event => { event.preventDefault(); setQuery({ ...draft, sort: query.sort, descending: query.descending, page: 1, size: query.size }); }} search={
          <SearchBox aria-label="Hợp đồng hoặc khách hàng" placeholder="Mã hợp đồng hoặc tên khách hàng" maxLength={200} value={draft.q}
            onChange={event => setDraft(old => ({ ...old, q: event.target.value }))} />
        }>
          <label className="list-date">Kỳ tính phí <input type="month" value={draft.period} onChange={event => setDraft(old => ({ ...old, period: event.target.value }))} /></label>
          <CheckboxFilter label="Trạng thái" value={draft.statuses ?? []} options={Object.entries(PAYMENT_STATUS_LABEL).map(([value, label]) => ({ value, label }))}
            onChange={statuses => setDraft(old => ({ ...old, statuses }))} />
        </ListFilters>
      <FilterResults busy={state.kind === 'loading'} total={state.kind === 'ok' ? state.data.total : undefined}
        onClearAll={() => { setDraft(EMPTY); setQuery(EMPTY); }} chips={[
          ...(query.q ? [{ key: 'q', label: `Từ khóa: "${query.q}"`, clear: () => { setDraft(old => ({ ...old, q: '' })); setQuery(old => ({ ...old, q: '', page: 1 })); } }] : []),
          ...(query.period ? [{ key: 'period', label: `Kỳ tính phí: ${formatPeriod(query.period)}`, clear: () => { setDraft(old => ({ ...old, period: '' })); setQuery(old => ({ ...old, period: '', page: 1 })); } }] : []),
          ...(query.statuses ?? []).map(value => ({ key: `status:${value}`, label: `Trạng thái: ${PAYMENT_STATUS_LABEL[value] ?? value}`, clear: () => {
            const statuses = (query.statuses ?? []).filter(item => item !== value);
            setDraft(old => ({ ...old, statuses })); setQuery(old => ({ ...old, statuses, page: 1 }));
          } })),
        ]}>
        {state.kind === 'loading' && <p role="status">Đang tải bảng thanh toán…</p>}
        {state.kind === 'error' && (
          <InlineLoadError message={state.message} onRetry={() => setAttempt(value => value + 1)} />
        )}
        {state.kind === 'ok' && state.data.items.length === 0 && (
          <p className="price-empty">Không có bảng thanh toán phù hợp.</p>
        )}
        {state.kind === 'ok' && state.data.items.length > 0 && (
          <>
            <DataTable paginate={false} columns={columns} rows={state.data.items} rowKey={row => row.id} onRowClick={row => navigate(ROUTES.paymentCancellationDetail(row.id))}
              sortableKeys={['contract', 'customer', 'period', 'total', 'date', 'status']} sort={query.sort ? { key: query.sort, descending: !!query.descending } : undefined}
              onSort={sort => setQuery(old => ({ ...old, page: 1, sort: sort.key, descending: sort.descending }))} />
          </>
        )}
      </FilterResults>
      {state.kind === 'ok' && state.data.total > 0 && (
        <Pagination page={state.data.page} total={state.data.total} size={state.data.size} arrows unit="bảng thanh toán"
          onPageChange={page => setQuery(current => ({ ...current, page }))} />
        )}
    </div>
  );
}
  const columns: Column<PaymentStatementItem>[] = [
    { key: 'code', header: 'Mã bảng', width: 130, render: row => <Link to={ROUTES.paymentCancellationDetail(row.id)}>{row.code}</Link> },
    { key: 'customer', header: 'Khách hàng', render: row => row.customerName },
    { key: 'contract', header: 'Hợp đồng', render: row => row.contractCode },
    { key: 'period', header: 'Kỳ', width: 90, render: row => formatPeriod(row.billingPeriod) },
    { key: 'total', header: 'Tổng tiền', align: 'end', render: row => formatMoney(row.totalAmount) },
    { key: 'date', header: 'Ngày lập', render: row => formatDate(row.createdAt) },
    { key: 'status', header: 'Trạng thái', render: row => <>
      <StatusBadge label={PAYMENT_STATUS_LABEL[row.status] ?? row.status} tone={PAYMENT_STATUS_TONE[row.status] ?? 'neutral'} />
    </> },
    { key: 'cancellation', header: 'Đề nghị hủy', render: row => row.pendingCancellation ? <StatusBadge label="Chờ duyệt" tone="warning" /> : '—' },
  ];
