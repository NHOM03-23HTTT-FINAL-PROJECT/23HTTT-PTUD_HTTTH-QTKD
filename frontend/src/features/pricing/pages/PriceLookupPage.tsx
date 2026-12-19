import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import type { Column } from '@/components/data-table/DataTable';
import { CheckboxFilter } from '@/components/data-table/ListFilters';
import { LIST_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useResource } from '@/hooks/useResource';
import { LookupResults, LookupSearch, MoreList, replaceAll, RequestState, WorkflowHeader, WorkflowTable, type LookupChip } from '@/components/workflow/WorkflowUi';
import { formatDate } from '@/utils/format';
import { priceLookupApi, type PriceLookupRow } from '../api/priceLookupApi';
import { PRICE_LIST_STATUS_BADGE, priceLookupError, statusLabel } from '../utils/priceListPresentation';

const statuses = ['Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected', 'Approved', 'Effective', 'Expired', 'Superseded', 'Cancelled'];
const multiFilters = [['status', 'statuses', 'Trạng thái'], ['serviceId', 'serviceIds', 'Dịch vụ'], ['areaId', 'areaIds', 'Khu vực']] as const;

export const priceRange = (from: string | null, to: string | null) =>
  from && to ? (from === to ? formatDate(from) : `${formatDate(from)} – ${formatDate(to)}`) : '—';

const unique = (values: (string | null)[]) => [...new Set(values.filter((value): value is string => Boolean(value)))];
const historyLink = (code: string) => <Link className="lookup-code" to={ROUTES.priceListHistory(code)}>{code}</Link>;
export const priceVersionColumn: Column<PriceLookupRow> = { key: 'version', header: 'Phiên bản', width: 84, align: 'end', render: ({ version }) => version };
export const priceColumns: Column<PriceLookupRow>[] = [
  { key: 'code', header: 'Mã bảng giá', width: 160, render: ({ code }) => historyLink(code) },
  { key: 'customer', header: 'Khách hàng', width: 120, render: (row) => row.customer },
  { key: 'contract', header: 'Hợp đồng', width: 160, render: (row) => row.contract },
  { key: 'service', header: 'Dịch vụ', render: (row) => <MoreList items={unique(row.lines.map((line) => line.service))} /> },
  { key: 'area', header: 'Khu vực', render: (row) => <MoreList items={unique(row.lines.map((line) => line.area))} /> },
  { key: 'from', header: 'Từ ngày', width: 112, render: (row) => row.appliedFrom ? formatDate(row.appliedFrom) : '—' },
  { key: 'to', header: 'Đến ngày', width: 112, render: (row) => row.appliedTo ? formatDate(row.appliedTo) : '—' },
  { key: 'status', header: 'Trạng thái', width: 140, render: (row) => <StatusBadge label={statusLabel(row.status)} tone={PRICE_LIST_STATUS_BADGE[row.status]?.tone} /> },
];

export function PriceLookupPage() {
  const { user } = useAuth();
  const canOpenPriceLists = user != null && user.primaryRole.code !== 'TP_KTOAN';
  const [params, setParams] = useSearchParams();
  const search = params.get('search') ?? '';
  const [open, setOpen] = useState<boolean>();
  const from = params.get('from') ?? '';
  const to = params.get('to') ?? '';
  const rawPage = Number(params.get('page'));
  const page = Number.isInteger(rawPage) && rawPage > 0 && rawPage <= 100000 ? rawPage : 1;
  const options = useResource(priceLookupApi.options, '', priceLookupError);
  const choices = {
    status: statuses.map((value) => ({ value, label: statusLabel(value) })),
    serviceId: options.result?.services.map((item) => ({ value: item.id, label: item.name })) ?? [],
    areaId: options.result?.areas.map((item) => ({ value: item.id, label: item.name })) ?? [],
  };
  const invalidRange = Boolean(from && to && from > to);

  const q = new URLSearchParams();
  if (search) q.set('search', search);
  if (from) q.set('from', from);
  if (to && !invalidRange) q.set('to', to);
  for (const [param, apiParam] of multiFilters) params.getAll(param).forEach((value) => q.append(apiParam, value));
  q.set('page', String(page));
  q.set('pageSize', String(LIST_PAGE_SIZE));
  const request = useResource((signal) => priceLookupApi.list(q.toString(), signal), q.toString(), priceLookupError);

  function change(edit: (state: URLSearchParams) => void) {
    const state = new URLSearchParams(params);
    edit(state);
    state.delete('page');
    setParams(state, { replace: true });
  }

  const chips: LookupChip[] = [
    ...(search ? [{ key: 'search', label: `Từ khóa: ${search}`, clear: () => change((state) => state.delete('search')) }] : []),
    ...(from ? [{ key: 'from', label: `Từ ngày: ${formatDate(from)}`, clear: () => change((state) => state.delete('from')) }] : []),
    ...(to ? [{ key: 'to', label: `Đến ngày: ${formatDate(to)}`, clear: () => change((state) => state.delete('to')) }] : []),
    ...multiFilters.flatMap(([param, , label]) => params.getAll(param).map((value) => ({
      key: `${param}:${value}`,
      label: `${label}: ${choices[param].find((option) => option.value === value)?.label ?? 'Đã chọn'}`,
      clear: () => change((state) => replaceAll(state, param, state.getAll(param).filter((item) => item !== value))),
    }))),
  ];
  const filterCount = chips.filter((chip) => !['search', 'from', 'to'].includes(chip.key)).length;
  const showFilters = open ?? filterCount > 0;
  const list = request.result;

  return <div className="sprint-page">
    <WorkflowHeader parent={canOpenPriceLists ? ROUTES.priceLists : undefined} section="Quản lý bảng giá" title="Bảng giá" />
    <section className="lookup-panel">
      <LookupSearch value={search} placeholder="Tìm theo mã bảng giá, mã hợp đồng, mã hoặc tên khách hàng"
        onSearch={(value) => change((state) => { if (value) state.set('search', value); else state.delete('search'); })}
        filters={{ count: filterCount, open: showFilters, toggle: () => setOpen(!showFilters), id: 'price-lookup-filters' }}
        canClear={chips.length > 0} onClearAll={() => setParams(new URLSearchParams(), { replace: true })}>
        <label className="lookup-filters__date lookup-search__filter">Từ ngày<input type="date" value={from} max={to || undefined}
          onChange={(event) => change((state) => { if (event.target.value) state.set('from', event.target.value); else state.delete('from'); })} /></label>
        <label className="lookup-filters__date lookup-search__filter">Đến ngày<input type="date" value={to} min={from || undefined}
          onChange={(event) => change((state) => { if (event.target.value) state.set('to', event.target.value); else state.delete('to'); })} /></label>
      </LookupSearch>
      <div className="lookup-filters" id="price-lookup-filters" hidden={!showFilters}>
        {multiFilters.map(([param, , label]) => <CheckboxFilter key={param} label={label} options={choices[param]} value={params.getAll(param)}
          searchPlaceholder={param === 'status' ? undefined : `Tìm ${label.toLowerCase()}`}
          onChange={(values) => change((state) => replaceAll(state, param, values))} />)}
      </div>
      {options.error && <RequestState {...options} />}
      {invalidRange && <Alert tone="warning" title="Kiểm tra khoảng ngày">Ngày kết thúc phải từ ngày bắt đầu trở đi.</Alert>}
    </section>
    <LookupResults chips={chips} total={list?.total}>
      <RequestState {...request} />
      {list && <WorkflowTable label="Kết quả tra cứu" paginate={false} columns={priceColumns} rows={list.items} rowKey={(row) => row.id} emptyText="Không có bảng giá phù hợp." />}
    </LookupResults>
    {list && list.total > 0 && <Pagination page={page} size={list.pageSize} total={list.total} unit="bảng giá" arrows
      onPageChange={(next) => { const state = new URLSearchParams(params); state.set('page', String(next)); setParams(state); }} />}
  </div>;
}
