import { useEffect, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { contractCustomersApi, type ContractCustomerPage } from '../api/contractCustomersApi';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';

const SIZES = [10, 20, 50] as const;
type State = { kind: 'loading' } | { kind: 'ok'; data: ContractCustomerPage } | { kind: 'error' };

/** Khách hàng có hợp đồng trong phạm vi được xem; chọn một khách hàng để tra cứu hợp đồng và phụ lục. */
export function ContractCustomerListPage() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const keyword = params.get('q') ?? '';
  const page = Number(params.get('trang') ?? 1) || 1;
  const size = Number(params.get('so-dong') ?? 20) || 20;
  const [input, setInput] = useState(keyword);
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    contractCustomersApi.search(keyword, page, size, controller.signal)
      .then((data) => setState({ kind: 'ok', data }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, [keyword, page, size, attempt]);

  const go = (next: { q?: string; trang?: number; 'so-dong'?: number }) => {
    const merged = { q: keyword, trang: page, 'so-dong': size, ...next };
    setParams(Object.fromEntries(Object.entries(merged).filter(([k, v]) => v && !(k === 'trang' && v === 1) && !(k === 'so-dong' && v === 20)).map(([k, v]) => [k, String(v)])), { replace: true });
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
      <form className="price-filter" role="search" onSubmit={(e) => { e.preventDefault(); go({ q: input.trim(), trang: 1 }); }}>
        <input className="price-input" type="search" placeholder="Tìm theo mã khách hàng, tên hoặc mã số thuế…" aria-label="Tìm khách hàng"
          maxLength={200} value={input} onChange={(e) => setInput(e.target.value)} />
        <Button type="submit" variant="secondary">Tìm kiếm</Button>
      </form>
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
              <div className="price-table-wrap">
                <table className="price-table price-table--clickable">
                  <thead><tr><th>Mã khách hàng</th><th>Tên khách hàng</th><th>Mã số thuế</th><th>Số hợp đồng</th><th>Trạng thái</th></tr></thead>
                  <tbody>
                    {state.data.items.map((c) => {
                      const badge = CUSTOMER_STATUS_BADGE[c.status];
                      return (
                        <tr key={c.code} onClick={() => navigate(ROUTES.contractCustomerDetail(c.code))}>
                          <td><Link to={ROUTES.contractCustomerDetail(c.code)} onClick={(e) => e.stopPropagation()}><strong>{c.code}</strong></Link></td>
                          <td>{c.name}</td>
                          <td>{c.taxCode}</td>
                          <td>{c.contracts}</td>
                          <td><StatusBadge label={badge.label} tone={badge.tone} /></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
              <Pagination page={state.data.page} total={state.data.total} size={state.data.size} sizes={SIZES} unit="khách hàng"
                onPageChange={(p) => go({ trang: p })} onSizeChange={(s) => go({ 'so-dong': s, trang: 1 })} />
            </>
          )}
        </section>
      )}
    </>
  );
}
