import { CheckboxFilter, ListFilters } from '@/components/data-table/ListFilters';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { useEffect, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { contractCustomersApi, type ContractCustomerItem, type ContractCustomerPage } from '../api/contractCustomersApi';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';

const SIZES = [10] as const;
type State = { kind: 'loading' } | { kind: 'ok'; data: ContractCustomerPage } | { kind: 'error' };

/** Khách hàng có hợp đồng trong phạm vi được xem; chọn một khách hàng để tra cứu hợp đồng và phụ lục. */
export function ContractCustomerListPage() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const keyword = params.get('q') ?? '';
  const page = Number(params.get('trang') ?? 1) || 1;
  const size = SIZES[0];
  const sort = params.get('sort') ?? '';
  const descending = params.get('descending') === 'true';
  const statusKey = params.getAll('statuses').join(',');
  const statuses = statusKey ? statusKey.split(',') : [];
  const [input, setInput] = useState(keyword);
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    contractCustomersApi.search(keyword, page, size, controller.signal, { statuses: statusKey ? statusKey.split(",") : [], sort, descending })
      .then((data) => setState({ kind: 'ok', data }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, [keyword, page, size, attempt, statusKey, sort, descending]);

  const go = (next: { q?: string; trang?: number; 'so-dong'?: number }) => {
    const target = new URLSearchParams(params);
    for (const [key, value] of Object.entries(next)) {
      if (!value || key === 'trang' && value === 1 || key === 'so-dong' && value === 20) target.delete(key);
      else target.set(key, String(value));
    }
    setParams(target);
  };

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span className="breadcrumb__current" aria-current="page">Tra cứu khách hàng</span></nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Tra cứu khách hàng</h1>
          <p>Khách hàng có hợp đồng trong phạm vi bạn được xem. Chọn một khách hàng để xem hợp đồng và phụ lục.</p>
        </div>
      </div>
      <ListFilters onSearch={event => { event.preventDefault(); go({ q: input.trim(), trang: 1 }); }} search={
        <input className="price-input" type="search" placeholder="Tìm theo mã khách hàng, tên hoặc mã số thuế…" aria-label="Tìm khách hàng"
          maxLength={200} value={input} onChange={event => setInput(event.target.value)} />
      }>
        <CheckboxFilter label="Trạng thái" value={statuses} options={Object.entries(CUSTOMER_STATUS_BADGE).map(([value, badge]) => ({ value, label: badge.label }))}
          onChange={values => { const target = new URLSearchParams(params); target.delete("trang"); target.delete("statuses"); values.forEach(value => target.append("statuses", value)); setParams(target); }} />
      </ListFilters>
      {state.kind === 'loading' && <p role="status">Đang tải danh sách khách hàng…</p>}
      {state.kind === 'error' && (
        <Alert tone="danger" title="Không tải được danh sách khách hàng">
          Vui lòng thử lại. <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
        </Alert>
      )}
      {state.kind === 'ok' && (
        <section className="price-card">
          {state.data.items.length === 0 ? (
            <p className="price-empty">{keyword ? 'Không có khách hàng phù hợp từ khóa tìm kiếm.' : 'Chưa có khách hàng nào có hợp đồng trong phạm vi của bạn.'}</p>
          ) : (
            <>
              <DataTable columns={columns} rows={state.data.items} rowKey={row => row.code} onRowClick={row => navigate(ROUTES.contractCustomerDetail(row.code))}
                sort={sort ? { key: sort, descending } : undefined} sortableKeys={columns.map(column => column.key)} onSort={next => {
                  const target = new URLSearchParams(params); target.delete("trang"); target.set("sort", next.key);
                  target.set("descending", String(next.descending)); setParams(target);
                }} />
              <Pagination page={state.data.page} total={state.data.total} size={state.data.size} sizes={SIZES} unit="khách hàng"
                onPageChange={(p) => go({ trang: p })} onSizeChange={(s) => go({ 'so-dong': s, trang: 1 })} />
            </>
          )}
        </section>
      )}
    </>
  );
}
  const columns: Column<ContractCustomerItem>[] = [
    { key: "code", header: "Mã khách hàng", render: row => <Link to={ROUTES.contractCustomerDetail(row.code)}>{row.code}</Link> },
    { key: "name", header: "Tên khách hàng", render: row => row.name },
    { key: "tax", header: "Mã số thuế", render: row => row.taxCode },
    { key: "contracts", header: "Số hợp đồng", render: row => row.contracts },
    { key: "status", header: "Trạng thái", render: row => <StatusBadge {...CUSTOMER_STATUS_BADGE[row.status]} /> },
  ];
