import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { ListFilters } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { formatDateTime } from '@/utils/format';
import { billingDossierApi, type SuspendedCustomer } from '../api/billingDossierApi';

type State = { kind: 'loading' } | { kind: 'ok'; items: SuspendedCustomer[] } | { kind: 'error' };

/** Khách hàng đang tạm ngưng mà Phòng Kế toán cần hoàn thiện hồ sơ tính phí. */
export function BillingDossierListPage() {
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [draft, setDraft] = useState('');
  const [keyword, setKeyword] = useState('');
  const [sort, setSort] = useState<TableSort>();

  useEffect(() => {
    const controller = new AbortController();
    billingDossierApi.customers(controller.signal)
      .then((items) => setState({ kind: 'ok', items }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, []);

  const columns: Column<SuspendedCustomer>[] = [
    { key: "code", header: "Mã khách hàng", render: row => <Link to={ROUTES.billingDossier(row.code)}>{row.code}</Link> },
    { key: "name", header: "Khách hàng", render: row => row.name },
    { key: "date", header: "Tạm ngưng từ", render: row => row.suspendedAt ? formatDateTime(row.suspendedAt) : "—" },
    { key: "reason", header: "Lý do", render: row => row.reason ?? "—" },
  ];
  const rows = state.kind === "ok" ? state.items.filter(row => [row.code, row.name].some(value => value.toLocaleLowerCase("vi").includes(keyword))) : [];



  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Khách hàng tạm ngưng</h1>
          <p>Hoàn thiện hồ sơ tính phí cho phần việc đã thực hiện của khách hàng đang tạm ngưng.</p>
        </div>
      </div>
      <ListFilters onSearch={event => { event.preventDefault(); setKeyword(draft.trim().toLocaleLowerCase("vi")); }} search={
        <input className="price-input" type="search" aria-label="Tìm khách hàng tạm ngưng" placeholder="Tìm theo mã hoặc tên khách hàng" value={draft} onChange={event => setDraft(event.target.value)} />
      } />
      <section className="price-card">
        {state.kind === 'loading' && <p role="status">Đang tải khách hàng…</p>}
        {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách">Vui lòng tải lại trang.</Alert>}
        {state.kind === "ok" && <DataTable openRowLink columns={columns} rowKey={row => row.code} sortableKeys={["code", "name", "date", "reason"]}
          sort={sort} onSort={setSort} rows={sortRows(rows, sort, { code: row => row.code, name: row => row.name, date: row => row.suspendedAt, reason: row => row.reason })}
          emptyText={keyword ? "Không có khách hàng phù hợp." : "Không có khách hàng nào đang tạm ngưng."} />}
      </section>
    </>
  );
}
