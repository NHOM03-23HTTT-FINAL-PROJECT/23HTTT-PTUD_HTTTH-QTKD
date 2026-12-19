import { DateInput } from '@/components/form/DateInput';
import { CheckboxFilter, FilterDisclosure, ListFilters, SingleChoiceFilter } from '@/components/data-table/ListFilters';
import { groupRecords } from '@/components/data-table/RecordViews';
import { LIST_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { OutputTable } from '../components/OutputTable';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputFilters } from '../types/output';
import { EMPTY_FILTERS, filterParams, readFilters, reconcileFilters } from '../utils/outputFilters';
import { formatPeriod, outputQuantity } from '../utils/outputFormat';

export function OutputListPage() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const applied = readFilters(params);
  const page = Math.min(100000, Math.max(1, Math.floor(Number(params.get('page')) || 1)));
  const [draft, setDraft] = useState(() => readFilters(params));
  const [notice, setNotice] = useState('');
  const [groupBy, setGroupBy] = useState<'none' | 'contract' | 'customer' | 'period'>('none');
  const [labels, setLabels] = useState<Record<string, string>>({});
  const draftKey = filterParams(draft).toString();
  const optionsParams = filterParams({ ...draft, code: '' });
  const validDates = !draft.from || !draft.to || draft.from <= draft.to;
  const options = useOutputRequest(signal => validDates
    ? outputsApi.filterOptions(optionsParams, signal) : Promise.resolve(undefined), optionsParams.toString());
  const sort = params.get("sort");
  const descending = params.get("descending") === "true";
  function listParams(filters: OutputFilters, page?: number) {
    const next = filterParams(filters, page);
    if (sort) { next.set("sort", sort); next.set("descending", String(descending)); }
    return next;
  }
  const query = listParams(applied, page);
  const data = useOutputRequest(signal => outputsApi.list(query, signal), query.toString());
  const choices = options.result ?? options.previousResult;
  const contracts = choices?.contracts ?? [];
  useEffect(() => { setDraft(readFilters(params)); setNotice(''); }, [params]);
  useEffect(() => {
    if (!options.result) return;
    const choices = options.result;
    setLabels(old => ({ ...old, ...Object.fromEntries([
      ...choices.customers, ...choices.services, ...choices.areas,
      ...choices.contracts.map(x => ({ id: x.id, label: x.code })),
    ].map(x => [x.id, x.label])) }));
    const next = reconcileFilters(draft, choices);
    if (filterParams(next).toString() !== draftKey) {
      setDraft(next);
      setNotice('Đã bỏ lựa chọn không còn phù hợp với khách hàng, hợp đồng hoặc khoảng ngày. Bấm Tìm kiếm để áp dụng.');
    }
    // A fresh options response belongs to draftKey; changed inputs invalidate it immediately.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [options.result]);
  function change(field: keyof OutputFilters, value: string) {
    setDraft(old => {
      const next = { ...old, [field]: value };
      if (field === 'customerId') next.contractId = '';
      return next;
    });
    setNotice('');
  }
  function apply(next: OutputFilters) {
    setDraft(next); setNotice('');
    const nextParams = listParams(next);
    if (nextParams.toString() === params.toString()) data.retry();
    else setParams(nextParams);
  }
  const changed = draftKey !== filterParams(applied).toString();
  const canCreate = user?.permissions.has('outputs.create');
  const accountant = user?.departmentInfo.workspace === 'ke-toan';
  const chips: { label: string; fields: (keyof OutputFilters)[] }[] = [];
  for (const [field, fallback] of [['customerId', 'Khách hàng đã chọn'], ['contractId', 'Hợp đồng đã chọn'], ['serviceId', 'Dịch vụ đã chọn'], ['areaId', 'Khu vực đã chọn']] as const)
    if (applied[field]) chips.push({ label: applied[field].split(',').map(id => labels[id] ?? fallback).join(', '), fields: [field] });
  if (applied.from || applied.to) chips.push({ label: `${applied.from ? applied.from.split('-').reverse().join('/') : 'Từ đầu'} – ${applied.to ? applied.to.split('-').reverse().join('/') : 'Đến nay'}`, fields: ['from', 'to'] });
  if (applied.status) chips.push({ label: applied.status.includes(',') ? 'Cả hai trạng thái khóa' : applied.status === 'Locked' ? 'Đã khóa' : 'Chưa khóa', fields: ['status'] });
  if (applied.code) chips.push({ label: applied.code, fields: ['code'] });
  const shown = data.result;
  const unitTotals = groupRecords((shown?.items ?? []).filter(row => row.unit), row => row.unit ?? '')
    .map(group => ({ unit: group.key, total: group.items.reduce((sum, row) => sum + row.quantity, 0) }));
  const first = shown?.items[0];
  const locked = shown && first?.lockedRevision && shown.total === shown.items.length && shown.items.every(x => x.periodStatus === 'Locked' && x.periodId === first.periodId);
  return <div className="out-page out-page--lookup">
    <OutputHeader title={accountant ? 'Sản lượng đã khóa' : 'Tra cứu sản lượng'} trail={accountant ? undefined : null}
      actions={<>{canCreate && <><ButtonLink to={ROUTES.outputSources} variant="secondary">Tiếp nhận dữ liệu khu vực</ButtonLink>
        <ButtonLink to={ROUTES.outputCreate}>Ghi nhận sản lượng</ButtonLink></>}
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={data.pending} onClick={data.retry}><Icon name="refresh" size={16} /></Button>
      </>} />
      <RequestState error={options.error} retry={options.retry} />
      <ListFilters disabled={!validDates || options.pending || !!options.error} onSearch={event => { event.preventDefault(); if (validDates && options.result && !options.pending) apply({ ...draft, code: draft.code.trim() }); }} search={
        <label className="out-search"><Icon name="search" size={16} />
          <input type="search" aria-label="Mã sản lượng" placeholder="Tìm mã sản lượng" value={draft.code} maxLength={40} onChange={event => change("code", event.target.value)} /></label>
      }>
          <CheckboxFilter label="Khách hàng" options={(choices?.customers ?? []).map(item => ({ value: item.id, label: item.label }))} value={draft.customerId.split(",").filter(Boolean)} onChange={ids => change("customerId", ids.join(","))} />
          <CheckboxFilter label="Hợp đồng" options={contracts.map(item => ({ value: item.id, label: item.code }))} value={draft.contractId.split(",").filter(Boolean)} onChange={ids => change("contractId", ids.join(","))} />
          <CheckboxFilter label="Dịch vụ" options={(choices?.services ?? []).map(item => ({ value: item.id, label: item.label }))} value={draft.serviceId.split(",").filter(Boolean)} onChange={ids => change("serviceId", ids.join(","))} />
          <CheckboxFilter label="Khu vực" options={(choices?.areas ?? []).map(item => ({ value: item.id, label: item.label }))} value={draft.areaId.split(",").filter(Boolean)} onChange={ids => change("areaId", ids.join(","))} />
          {!accountant && <CheckboxFilter label="Khóa kỳ" options={(choices?.statuses ?? []).map(value => ({ value, label: value === "Locked" ? "Đã khóa" : "Chưa khóa" }))}
            value={draft.status.split(",").filter(Boolean)} onChange={values => change("status", values.join(","))} />}
        <FilterDisclosure summary={draft.from || draft.to ? `Thời gian (${[draft.from, draft.to].filter(Boolean).length})` : 'Thời gian'}><div className="out-date-filters" tabIndex={-1}>
          <label className="out-date-filter">Từ ngày<DateInput type="date" min="1900-01-01" max={draft.to || "9998-12-31"} value={draft.from} onChange={event => change("from", event.target.value)} /></label>
          <label className="out-date-filter">Đến ngày<DateInput type="date" min={draft.from || "1900-01-01"} max="9998-12-31" value={draft.to} onChange={event => change("to", event.target.value)} /></label>
        </div></FilterDisclosure>
        {accountant && <SingleChoiceFilter label="Nhóm theo" value={groupBy} onChange={setGroupBy} options={[
          { value: 'none', label: 'Dạng bảng' }, { value: 'contract', label: 'Nhóm theo hợp đồng' },
          { value: 'customer', label: 'Nhóm theo khách hàng' }, { value: 'period', label: 'Nhóm theo kỳ' },
        ]} />}
        <Button variant="ghost" onClick={() => apply({ ...EMPTY_FILTERS })}>Xóa bộ lọc</Button>
      </ListFilters>
    {!validDates && <Notice tone="danger">Từ ngày phải nhỏ hơn hoặc bằng Đến ngày.</Notice>}
    {(notice || changed) && <Notice>{notice || 'Bạn đã thay đổi bộ lọc. Bấm Tìm kiếm để áp dụng.'}</Notice>}
    <RequestState {...data} />
    {!data.pending && !data.error && shown && <Panel title={`${shown.total} bản ghi`}>
      {chips.length > 0 && <div className="out-chips"><span>Đang áp dụng:</span>{chips.map(chip => <span className="out-chip" key={chip.fields.join('-')}>
        {chip.label}<button type="button" aria-label={`Bỏ điều kiện ${chip.label}`} onClick={() => {
          const next = { ...applied }; chip.fields.forEach(field => { next[field] = ''; });
          if (chip.fields.includes('customerId')) next.contractId = '';
          apply(next);
        }}><Icon name="x" size={12} /></button></span>)}</div>}
      {accountant && unitTotals.length > 0 && <p className="out-muted">Sản lượng trên trang này · {unitTotals.map(item => outputQuantity(item.total, item.unit)).join(' · ')}</p>}
      {shown.items.length ? (groupBy === 'none' || !accountant ? [{ key: '', items: shown.items }]
        : groupRecords(shown.items, row => groupBy === 'contract' ? row.contractCode : groupBy === 'customer' ? row.customer : formatPeriod(row.billingPeriod))).map(group => {
        const table = <OutputTable lines={group.items} lookup compactLocked={accountant} sort={{ key: sort ?? "date", descending: sort ? descending : true }} onSort={next => {
        const target = filterParams(applied);
        target.set("sort", next.key);
        target.set("descending", String(next.descending));
        setParams(target);
      }} />;
        return group.key ? <details key={group.key} className="record-group" open><summary>{group.key}<small>{group.items.length} bản ghi trên trang</small></summary>{table}</details>
          : <div key={group.key}>{table}</div>;
      }) : <div className="out-empty"><Icon name="search" size={28} /><strong>Không có bản ghi phù hợp với bộ lọc.</strong><p>Thử thay đổi điều kiện hoặc xóa bộ lọc để tra cứu lại.</p></div>}
      {shown.total > 0 && <Pagination page={page} total={shown.total} size={LIST_PAGE_SIZE} arrows unit="bản ghi"
        onPageChange={next => setParams(listParams(applied, next))} />}
      {locked && first && <p className="out-muted">Số liệu kỳ {formatPeriod(first.billingPeriod)} của {first.contractCode} đã chốt theo phiên bản v{first.lockedRevision}.</p>}
    </Panel>}
  </div>;
}
