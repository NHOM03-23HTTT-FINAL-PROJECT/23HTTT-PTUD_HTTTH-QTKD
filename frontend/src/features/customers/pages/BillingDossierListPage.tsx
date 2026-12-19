import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { ListFilters, SearchBox, FilterResults } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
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
  const [attempt, setAttempt] = useState(0);
  const refresh = () => setAttempt(value => value + 1);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    billingDossierApi.customers(controller.signal)
      .then((items) => { if (!controller.signal.aborted) setState({ kind: 'ok', items }); })
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, [attempt]);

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
        </div>
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={state.kind === 'loading'} onClick={refresh}><Icon name="refresh" size={16} /></Button>
      </div>
      <ListFilters onSearch={event => { event.preventDefault(); setKeyword(draft.trim().toLocaleLowerCase("vi")); }} search={
        <SearchBox aria-label="Tìm khách hàng tạm ngưng" placeholder="Tìm theo mã hoặc tên khách hàng" value={draft} onChange={event => setDraft(event.target.value)} />
      } />
      <FilterResults busy={state.kind === 'loading'} total={state.kind === 'ok' ? rows.length : undefined}
        chips={keyword ? [{ key: 'keyword', label: `Từ khóa: "${draft.trim()}"`, clear: () => { setDraft(''); setKeyword(''); } }] : []}>
        {state.kind === 'loading' && <p role="status">Đang tải khách hàng…</p>}
        {state.kind === 'error' && <InlineLoadError message="Không tải được danh sách khách hàng." onRetry={refresh} />}
        {state.kind === "ok" && <DataTable key={keyword} openRowLink pageSize={10} columns={columns} rowKey={row => row.code} sortableKeys={["code", "name", "date", "reason"]}
          sort={sort} onSort={setSort} rows={sortRows(rows, sort, { code: row => row.code, name: row => row.name, date: row => row.suspendedAt, reason: row => row.reason })}
          emptyText={keyword ? "Không có khách hàng phù hợp." : "Không có khách hàng nào đang tạm ngưng."} />}
      </FilterResults>
    </>
  );
}
