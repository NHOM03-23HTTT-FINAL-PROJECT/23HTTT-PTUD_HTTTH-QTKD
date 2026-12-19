import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { LIST_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { CheckboxFilter, ListFilters, SearchBox, FilterResults } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useEffect, useState } from 'react';
import { Link, useSearchParams, useNavigate } from 'react-router-dom';
import { StatisticTabs } from '@/components/data-table/RecordViews';
import { useAuth } from '@/app/providers/AuthProvider';
import { Alert } from '@/components/feedback/Alert';
import { Button, ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { salesDashboardApi } from '@/features/dashboard/api/salesDashboardApi';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import { approvalApi } from '@/features/contracts/api/approvalApi';
import type { ConfirmationState, PriceListSummary } from '../types/priceList';
import { CONFIRMATION_BADGE, PRICE_LIST_STATUS_BADGE, priceListErrorMessage, statusLabel } from '../utils/priceListPresentation';
import './PriceList.css';

type State = { kind: 'loading' } | { kind: 'ok'; items: PriceListSummary[]; myCodes: Set<string>; assignCodes: Set<string> } | { kind: 'error'; error: unknown };


const MY_TASKS = 'cho-toi-xu-ly';
const MY_ASSIGNMENTS = 'cho-phan-cong';

const STATUS_LABELS = [...new Set(Object.values(PRICE_LIST_STATUS_BADGE).map((b) => b.label))];
const CONFIRMATION_LABELS: Record<ConfirmationState, string> = {
  NotSent: 'Chưa gửi',
  Pending: 'Chờ phản hồi',
  Agreed: 'Đồng ý',
  Disagreed: 'Từ chối',
  NeedsResend: 'Cần gửi lại',
};
const CONFIRMATION_OPTIONS = Object.entries(CONFIRMATION_LABELS).map(([value, label]) => ({ value, label }));

const normalize = (v: string) => v.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').toLowerCase();

/** Nhân viên lấy theo hàng đợi ở trang làm việc để khớp số trên thẻ; người duyệt lấy theo việc chờ duyệt. */
async function loadMyCodes(isSalesStaff: boolean, canApprove: boolean, signal: AbortSignal): Promise<{ mine: string[]; assign: string[] }> {
  if (isSalesStaff) {
    const { tasks } = await salesDashboardApi.get(signal);
    return { mine: tasks.filter((t) => t.recordType === 'PriceList').map((t) => t.code), assign: [] };
  }
  if (!canApprove) return { mine: [], assign: [] };
  const inboxes = await Promise.all((['sales', 'board'] as const).map((step) => approvalApi.inbox(step, false, signal).catch(() => [])));
  return { mine: inboxes.flat().filter((d) => d.documentType === 'price').map((d) => d.code ?? d.id), assign: [] };
}

/** Danh sách bảng giá theo khách hàng và hợp đồng; chọn một bảng giá để xem chi tiết. */
export function PriceListListPage() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [search, setSearch] = useState('');
  const [refresh, setRefresh] = useState(0);
  const [sort, setSort] = useState<TableSort>();
  const [requestedPage, setPage] = useState(1);
  const [params, setParams] = useSearchParams();
  const canApprove = user?.permissions.has('approvals.approve') ?? false;
  const isSalesStaff = user?.primaryRole.code === 'NV_KD';
  const myTasksLabel = isSalesStaff ? 'Cần tôi xử lý' : canApprove ? 'Chờ tôi duyệt' : null;
  const canAssign = user?.primaryRole.code === 'TGD';
  const statuses = params.getAll('trang-thai');
  const confirmations = params.getAll('xac-nhan');
  const startDate = params.get('ngay-bat-dau') ?? '';
  const endDate = params.get('ngay-ket-thuc') ?? '';
  const readOnly = !user?.permissions.has('contracts.view');

  function updateFilter(key: string, values: string[]) {
    setPage(1);
    const next = new URLSearchParams(params);
    next.delete(key);
    values.forEach(value => next.append(key, value));
    setParams(next);
  }

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([priceListsApi.list(controller.signal), loadMyCodes(isSalesStaff, canApprove, controller.signal)])
      .then(([items, codes]) => {
        if (!controller.signal.aborted) setState({ kind: 'ok', items, myCodes: new Set(codes.mine), assignCodes: new Set(codes.assign) });
      })
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', error }); });
    return () => controller.abort();
  }, [isSalesStaff, canApprove, refresh]);

  const q = normalize(search.trim());
  const rows = state.kind === 'ok' ? state.items.filter(item => (!statuses.length || statuses.some(status => status === MY_TASKS ? state.myCodes.has(item.code)
    : status === MY_ASSIGNMENTS ? state.assignCodes.has(item.code) : statusLabel(item.status) === status))
    && (readOnly || !confirmations.length || confirmations.includes(item.confirmation))
    && (!startDate || item.effectiveFrom.slice(0, 10) === startDate)
    && (!endDate || item.effectiveTo.slice(0, 10) === endDate)
    && (!q || [item.code, item.customerCode, item.customerName, item.contractCode].some(value => normalize(value).includes(q)))) : [];
  const columns: Column<PriceListSummary>[] = [
    { key: 'code', header: 'Mã bảng giá', render: row => <Link to={ROUTES.priceListDetail(row.code)}>{row.code}</Link> },
    { key: 'customer', header: 'Khách hàng', render: row => row.customerName },
    { key: 'contract', header: 'Hợp đồng', render: row => row.contractCode },
    { key: 'start', header: 'Bắt đầu', render: row => formatDate(row.effectiveFrom) },
    { key: 'end', header: 'Kết thúc', render: row => formatDate(row.effectiveTo) },
    { key: 'status', header: 'Trạng thái', render: row => <StatusBadge {...(PRICE_LIST_STATUS_BADGE[row.status] ?? { label: row.status })} /> },
    ...(!readOnly ? [{ key: 'confirmation', header: 'Xác nhận KH', render: (row: PriceListSummary) => (
      <StatusBadge label={CONFIRMATION_LABELS[row.confirmation]} tone={row.status === 'Cancelled' ? 'neutral' : CONFIRMATION_BADGE[row.confirmation].tone} />
    ) }] : []),
  ];
  const sorted = sortRows(rows, sort, {
    code: row => row.code, customer: row => row.customerName, contract: row => row.contractCode,
    start: row => row.effectiveFrom, end: row => row.effectiveTo,
    status: row => statusLabel(row.status), confirmation: row => CONFIRMATION_LABELS[row.confirmation],
  });
  const page = Math.min(requestedPage, Math.max(1, Math.ceil(sorted.length / LIST_PAGE_SIZE)));
  const pageRows = sorted.slice((page - 1) * LIST_PAGE_SIZE, page * LIST_PAGE_SIZE);
  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Danh sách bảng giá</h1>
        </div>
        <div className="page-header__actions">
          <Button className="btn--icon" variant="ghost" disabled={state.kind === 'loading'} aria-label="Làm mới" title="Làm mới"
            onClick={() => { setState({ kind: 'loading' }); setRefresh(value => value + 1); }}><Icon name="refresh" size={16} /></Button>
          {user?.permissions.has('prices.view') && <ButtonLink to={ROUTES.priceLookup} variant="secondary">Tra cứu đơn giá</ButtonLink>}
          {user?.permissions.has('contracts.create') && <ButtonLink to={ROUTES.priceListCreate}>Lập bảng giá</ButtonLink>}
        </div>
      </div>
      {!readOnly && state.kind === 'ok' && <StatisticTabs label="Trạng thái bảng giá"
        selected={statuses.length === 1 ? statuses[0] : statuses.length ? undefined : ''}
        items={[{ value: '', label: 'Tất cả', count: state.items.length }, ...['Draft', 'Submitted', 'Effective']
          .map(status => ({ value: statusLabel(status), label: statusLabel(status), count: state.items.filter(row => statusLabel(row.status) === statusLabel(status)).length }))]}
        onSelect={value => updateFilter('trang-thai', value ? [value] : [])} />}
      <ListFilters search={
          <SearchBox placeholder="Tìm bảng giá, khách hàng, hợp đồng…" aria-label="Tìm bảng giá" value={search}
            onChange={event => { setSearch(event.target.value); setPage(1); }} />
      }>
        {!readOnly && <CheckboxFilter label="Trạng thái" value={statuses} options={[
          ...STATUS_LABELS.map(label => ({ value: label, label })),
          ...(myTasksLabel ? [{ value: MY_TASKS, label: myTasksLabel }] : []),
          ...(canAssign ? [{ value: MY_ASSIGNMENTS, label: "Chờ tôi phân công" }] : []),
        ]} onChange={values => updateFilter('trang-thai', values)} />}
        {!readOnly && <CheckboxFilter label="Xác nhận KH" value={confirmations} options={CONFIRMATION_OPTIONS}
          onChange={values => updateFilter('xac-nhan', values)} />}
        <label className="list-date">
          Ngày bắt đầu
          <input type="date" value={startDate}
            onChange={event => updateFilter('ngay-bat-dau', event.target.value ? [event.target.value] : [])} />
        </label>
        <label className="list-date">
          Ngày kết thúc
          <input type="date" value={endDate}
            onChange={event => updateFilter('ngay-ket-thuc', event.target.value ? [event.target.value] : [])} />
        </label>
      </ListFilters>
      <FilterResults busy={state.kind === 'loading'} total={state.kind === 'ok' ? sorted.length : undefined}
        onClearAll={() => { setSearch(''); setPage(1); const next = new URLSearchParams(params); ['trang-thai', 'xac-nhan', 'ngay-bat-dau', 'ngay-ket-thuc'].forEach(key => next.delete(key)); setParams(next); }} chips={[
          ...(search.trim() ? [{ key: 'search', label: `Từ khóa: "${search.trim()}"`, clear: () => { setSearch(''); setPage(1); } }] : []),
          ...statuses.map(value => ({ key: `status:${value}`, label: `Trạng thái: ${value === MY_TASKS ? myTasksLabel : value === MY_ASSIGNMENTS ? 'Chờ tôi phân công' : value}`,
            clear: () => updateFilter('trang-thai', statuses.filter(item => item !== value)) })),
          ...confirmations.map(value => ({ key: `confirm:${value}`, label: `Xác nhận KH: ${CONFIRMATION_OPTIONS.find(option => option.value === value)?.label ?? value}`,
            clear: () => updateFilter('xac-nhan', confirmations.filter(item => item !== value)) })),
          ...(startDate ? [{ key: 'start', label: `Ngày bắt đầu: ${formatDate(startDate)}`, clear: () => updateFilter('ngay-bat-dau', []) }] : []),
          ...(endDate ? [{ key: 'end', label: `Ngày kết thúc: ${formatDate(endDate)}`, clear: () => updateFilter('ngay-ket-thuc', []) }] : []),
        ]}>
        {state.kind === 'loading' && <p role="status">Đang tải danh sách bảng giá…</p>}
        {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách bảng giá">{priceListErrorMessage(state.error)}</Alert>}
        {state.kind === 'ok' && <>
          <div className={readOnly ? 'price-list-results price-list-results--read-only' : 'price-list-results'}>
            <DataTable columns={columns} rows={pageRows}
              rowKey={row => row.code} paginate={false} sort={sort} onSort={next => { setSort(next); setPage(1); }}
              sortableKeys={columns.map(column => column.key)} onRowClick={row => navigate(ROUTES.priceListDetail(row.code))}
              emptyText={state.items.length ? "Không có bảng giá phù hợp bộ lọc." : "Chưa có bảng giá."} />
          </div>
        </>}
      </FilterResults>
      {state.kind === 'ok' && sorted.length > 0 && <Pagination page={page} size={LIST_PAGE_SIZE} total={sorted.length} arrows unit="bảng giá" onPageChange={setPage} />}
    </>
  );
}
