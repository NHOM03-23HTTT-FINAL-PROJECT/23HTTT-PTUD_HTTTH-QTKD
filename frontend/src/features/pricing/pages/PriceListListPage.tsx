import { DateInput } from '@/components/form/DateInput';
import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { LIST_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { CheckboxFilter, ListFilters } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { groupRecords, QuickPreview, StatisticTabs } from '@/components/data-table/RecordViews';
import { SingleChoiceFilter } from '@/components/data-table/ListFilters';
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
import { approvalStepFor } from '@/features/contracts/utils/approvalReview';
import type { ApprovalStepKey } from '@/features/contracts/types/contract';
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
async function loadMyCodes(isSalesStaff: boolean, canApprove: boolean, step: ApprovalStepKey | undefined, signal: AbortSignal): Promise<{ mine: string[]; assign: string[] }> {
  if (isSalesStaff) {
    const { tasks } = await salesDashboardApi.get(signal);
    return { mine: tasks.filter((t) => t.recordType === 'PriceList').map((t) => t.code), assign: [] };
  }
  // Chỉ hỏi hộp duyệt đúng vai trò; hỏi bước khác luôn bị từ chối.
  if (!canApprove || (step !== 'sales' && step !== 'board')) return { mine: [], assign: [] };
  const inbox = await approvalApi.inbox(step, false, signal).catch(() => []);
  return { mine: inbox.filter((d) => d.documentType === 'price').map((d) => d.code ?? d.id), assign: [] };
}

/** Danh sách bảng giá theo khách hàng và hợp đồng; chọn một bảng giá để xem chi tiết. */
export function PriceListListPage() {
  const [selectedCode, setSelectedCode] = useState<string>();
  const [groupBy, setGroupBy] = useState<'none' | 'customer' | 'contract'>('none');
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
  const step = user ? approvalStepFor(user) : undefined;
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
    Promise.all([priceListsApi.list(controller.signal), loadMyCodes(isSalesStaff, canApprove, step, controller.signal)])
      .then(([items, codes]) => {
        if (!controller.signal.aborted) setState({ kind: 'ok', items, myCodes: new Set(codes.mine), assignCodes: new Set(codes.assign) });
      })
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', error }); });
    return () => controller.abort();
  }, [isSalesStaff, canApprove, step, refresh]);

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
  const selected = pageRows.find(row => row.code === selectedCode);
  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Danh sách bảng giá</h1>
        </div>
        <div className="page-header__actions">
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
          <input className="price-input" type="search" placeholder="Tìm bảng giá, khách hàng, hợp đồng…" aria-label="Tìm bảng giá" value={search}
            onChange={event => { setSearch(event.target.value); setPage(1); }} />
      }>
        {!readOnly && <CheckboxFilter label="Trạng thái" value={statuses} options={[
          ...STATUS_LABELS.map(label => ({ value: label, label })),
          ...(myTasksLabel ? [{ value: MY_TASKS, label: myTasksLabel }] : []),
          ...(canAssign ? [{ value: MY_ASSIGNMENTS, label: "Chờ tôi phân công" }] : []),
        ]} onChange={values => updateFilter('trang-thai', values)} />}
        {!readOnly && <CheckboxFilter label="Xác nhận KH" value={confirmations} options={CONFIRMATION_OPTIONS}
          onChange={values => updateFilter('xac-nhan', values)} />}
        <SingleChoiceFilter label="Nhóm theo" value={groupBy} onChange={setGroupBy} options={[
          { value: 'none', label: 'Dạng bảng' }, { value: 'customer', label: 'Nhóm theo khách hàng' }, { value: 'contract', label: 'Nhóm theo hợp đồng' },
        ]} />
        <label className="price-list-date-filter">
          Ngày bắt đầu
          <DateInput className="price-input" type="date" value={startDate}
            onChange={event => updateFilter('ngay-bat-dau', event.target.value ? [event.target.value] : [])} />
        </label>
        <label className="price-list-date-filter">
          Ngày kết thúc
          <DateInput className="price-input" type="date" value={endDate}
            onChange={event => updateFilter('ngay-ket-thuc', event.target.value ? [event.target.value] : [])} />
        </label>
        <Button className="btn--icon" variant="ghost" disabled={state.kind === 'loading'} aria-label="Làm mới" title="Làm mới"
          onClick={() => { setState({ kind: 'loading' }); setRefresh(value => value + 1); }}><Icon name="refresh" size={16} /></Button>
      </ListFilters>
      <section className="price-list-section" aria-label="Kết quả bảng giá">
        {state.kind === 'loading' && <p role="status">Đang tải danh sách bảng giá…</p>}
        {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách bảng giá">{priceListErrorMessage(state.error)}</Alert>}
        {state.kind === 'ok' && <>
          <div className="record-preview-layout"><div className={readOnly ? 'price-list-results price-list-results--read-only' : 'price-list-results'}>
            {(groupBy === 'none' || !pageRows.length ? [{ key: '', items: pageRows }]
              : groupRecords(pageRows, row => groupBy === 'customer' ? row.customerName : row.contractCode)).map(group => {
              const table = <DataTable columns={columns} rows={group.items}
              rowKey={row => row.code} paginate={false} sort={sort} onSort={next => { setSort(next); setPage(1); }}
              sortableKeys={columns.map(column => column.key)} onRowClick={row => setSelectedCode(row.code)}
              rowClassName={row => row.code === selected?.code ? 'record-row--selected' : undefined}
              emptyText={state.items.length ? "Không có bảng giá phù hợp bộ lọc." : "Chưa có bảng giá."} />
              return group.key ? <details key={group.key} className="record-group" open><summary>{group.key}<small>{group.items.length} bảng trên trang</small></summary>{table}</details>
                : <div key={group.key}>{table}</div>;
            })}
          </div>{selected && <QuickPreview title="Xem nhanh bảng giá" name={selected.customerName} code={selected.code}
            to={ROUTES.priceListDetail(selected.code)} onClose={() => setSelectedCode(undefined)}
            fields={[['Hợp đồng', selected.contractCode], ['Phiên bản', selected.versionNo], ['Bắt đầu', formatDate(selected.effectiveFrom)],
              ['Kết thúc', formatDate(selected.effectiveTo)], ['Trạng thái', statusLabel(selected.status)]]} />}</div>
          {sorted.length > 0 && <Pagination page={page} size={LIST_PAGE_SIZE} total={sorted.length} arrows unit="bảng giá" onPageChange={setPage} />}
        </>}
      </section>
    </>
  );
}
