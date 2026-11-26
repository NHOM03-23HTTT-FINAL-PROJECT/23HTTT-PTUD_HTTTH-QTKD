import { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Alert } from '@/components/feedback/Alert';
import { ButtonLink } from '@/components/button/Button';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListSummary } from '../types/priceList';
import { confirmationBadge, PRICE_LIST_STATUS_BADGE, priceListErrorMessage, statusLabel } from '../utils/priceListPresentation';
import './PriceList.css';

type State = { kind: 'loading' } | { kind: 'ok'; items: PriceListSummary[] } | { kind: 'error'; error: unknown };

type CustomerGroup = { code: string; name: string; contracts: { code: string; lists: PriceListSummary[] }[] };

const STATUS_LABELS = [...new Set(Object.values(PRICE_LIST_STATUS_BADGE).map((b) => b.label))];

const normalize = (v: string) => v.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').toLowerCase();

/** Gom bảng giá theo khách hàng, rồi theo hợp đồng của khách hàng đó. */
function group(items: PriceListSummary[]): CustomerGroup[] {
  const customers = new Map<string, CustomerGroup>();
  for (const item of items) {
    const customer = customers.get(item.customerCode) ?? { code: item.customerCode, name: item.customerName, contracts: [] };
    customers.set(item.customerCode, customer);
    const contract = customer.contracts.find((c) => c.code === item.contractCode) ?? { code: item.contractCode, lists: [] };
    if (!customer.contracts.includes(contract)) customer.contracts.push(contract);
    contract.lists.push(item);
  }
  return [...customers.values()].sort((a, b) => a.name.localeCompare(b.name, 'vi'));
}

/** Danh sách bảng giá theo khách hàng và hợp đồng; chọn một bảng giá để xem chi tiết. */
export function PriceListListPage() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');

  useEffect(() => {
    const controller = new AbortController();
    priceListsApi.list(controller.signal)
      .then((items) => setState({ kind: 'ok', items }))
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', error }); });
    return () => controller.abort();
  }, []);

  const groups = useMemo(() => {
    if (state.kind !== 'ok') return [];
    const q = normalize(search.trim());
    return group(state.items.filter((i) => (!status || statusLabel(i.status) === status)
      && (!q || [i.code, i.customerCode, i.customerName, i.contractCode].some((v) => normalize(v).includes(q)))));
  }, [state, search, status]);

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span className="breadcrumb__current" aria-current="page">Bảng giá</span></nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Danh sách bảng giá</h1>
          <p>Bảng giá theo từng khách hàng và hợp đồng. Chọn một bảng giá để xem chi tiết.</p>
        </div>
        {user?.permissions.has('contracts.create') && <div className="page-header__actions"><ButtonLink to={ROUTES.priceListCreate}>Lập bảng giá</ButtonLink></div>}
      </div>
      <div className="price-filter">
        <input className="price-input" type="search" placeholder="Tìm mã bảng giá, khách hàng, hợp đồng…" aria-label="Tìm bảng giá" value={search} onChange={(e) => setSearch(e.target.value)} />
        <select className="price-input" aria-label="Lọc theo trạng thái" value={status} onChange={(e) => setStatus(e.target.value)}>
          <option value="">Tất cả trạng thái</option>
          {STATUS_LABELS.map((label) => <option key={label} value={label}>{label}</option>)}
        </select>
      </div>
      {state.kind === 'loading' && <p role="status">Đang tải danh sách bảng giá…</p>}
      {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách bảng giá">{priceListErrorMessage(state.error)}</Alert>}
      {state.kind === 'ok' && groups.length === 0 && <p className="price-empty">{state.items.length === 0 ? 'Chưa có bảng giá nào.' : 'Không có bảng giá phù hợp bộ lọc.'}</p>}
      {groups.map((customer) => (
        <section key={customer.code} className="price-card price-group">
          <h2>{customer.name} <small>{customer.code}</small></h2>
          {customer.contracts.map((contract) => (
            <div key={contract.code} className="price-group__contract">
              <h3>Hợp đồng {contract.code}</h3>
              <div className="price-table-wrap">
                <table className="price-table price-table--clickable price-table--list">
                  <colgroup><col className="c-code" /><col className="c-ver" /><col className="c-period" /><col className="c-lines" /><col className="c-status" /><col className="c-confirm" /><col className="c-by" /></colgroup>
                  <thead><tr><th>Mã bảng giá</th><th>Phiên bản</th><th>Thời gian hiệu lực</th><th>Số dòng giá</th><th>Trạng thái</th><th>Xác nhận khách hàng</th><th>Người lập</th></tr></thead>
                  <tbody>
                    {contract.lists.map((l) => {
                      const badge = PRICE_LIST_STATUS_BADGE[l.status] ?? { label: l.status, tone: 'neutral' as const };
                      const confirmation = confirmationBadge(l.confirmation, l.status);
                      const open = () => navigate(ROUTES.priceListDetail(l.code));
                      return (
                        <tr key={l.code} onClick={open}>
                          <td><Link to={ROUTES.priceListDetail(l.code)} onClick={(e) => e.stopPropagation()}><strong>{l.code}</strong></Link></td>
                          <td>{l.versionNo}</td>
                          <td>{formatDate(l.effectiveFrom)} – {formatDate(l.effectiveTo)}</td>
                          <td>{l.lineCount}</td>
                          <td><StatusBadge label={badge.label} tone={badge.tone} /></td>
                          <td><StatusBadge label={confirmation.label} tone={confirmation.tone} /></td>
                          <td>{l.createdBy}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          ))}
        </section>
      ))}
    </>
  );
}
