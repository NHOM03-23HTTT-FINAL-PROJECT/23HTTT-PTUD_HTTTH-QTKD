import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { ChoiceField } from '../components/OutputFormFields';
import { Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { OutputTable } from '../components/OutputTable';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputFilters } from '../types/output';
import { EMPTY_FILTERS, filterParams, readFilters, reconcileFilters } from '../utils/outputFilters';
import { formatPeriod } from '../utils/outputFormat';

export function OutputListPage() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const applied = readFilters(params);
  const page = Math.min(100000, Math.max(1, Math.floor(Number(params.get('page')) || 1)));
  const [draft, setDraft] = useState(() => readFilters(params));
  const [notice, setNotice] = useState('');
  const [labels, setLabels] = useState<Record<string, string>>({});
  const draftKey = filterParams(draft).toString();
  const optionsParams = filterParams({ ...draft, code: '' });
  const validDates = !draft.from || !draft.to || draft.from <= draft.to;
  const options = useOutputRequest(signal => validDates
    ? outputsApi.filterOptions(optionsParams, signal) : Promise.resolve(undefined), optionsParams.toString());
  const query = filterParams(applied, page);
  const data = useOutputRequest(signal => outputsApi.list(query, signal), query.toString());
  const choices = options.result ?? options.previousResult;
  const contracts = choices?.contracts ?? [];
  const disabledChoices = options.pending || !!options.error;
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
      setNotice('Đã bỏ lựa chọn không còn phù hợp với khách hàng, hợp đồng hoặc khoảng ngày. Bấm Tra cứu để áp dụng.');
    }
    // A fresh options response belongs to draftKey; changed inputs invalidate it immediately.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [options.result]);
  function change(field: keyof OutputFilters, value: string) {
    setDraft(old => {
      const next = { ...old, [field]: value };
      if (field === 'customerId' && contracts.find(x => x.id === old.contractId)?.customerId !== value) next.contractId = '';
      if (field === 'contractId' && value) next.customerId = contracts.find(x => x.id === value)?.customerId ?? old.customerId;
      return next;
    });
    setNotice('');
  }
  function apply(next: OutputFilters) {
    setDraft(next); setNotice('');
    const nextParams = filterParams(next);
    if (nextParams.toString() === params.toString()) data.retry();
    else setParams(nextParams);
  }
  const changed = draftKey !== filterParams(applied).toString();
  const canCreate = user?.permissions.has('outputs.create');
  const manager = user?.permissions.has('outputs.lock');
  const chips: { label: string; fields: (keyof OutputFilters)[] }[] = [];
  for (const [field, fallback] of [['customerId', 'Khách hàng đã chọn'], ['contractId', 'Hợp đồng đã chọn'], ['serviceId', 'Dịch vụ đã chọn'], ['areaId', 'Khu vực đã chọn']] as const)
    if (applied[field]) chips.push({ label: labels[applied[field]] ?? fallback, fields: [field] });
  if (applied.from || applied.to) chips.push({ label: `${applied.from ? applied.from.split('-').reverse().join('/') : 'Từ đầu'} – ${applied.to ? applied.to.split('-').reverse().join('/') : 'Đến nay'}`, fields: ['from', 'to'] });
  if (applied.status) chips.push({ label: applied.status === 'Locked' ? 'Đã khóa' : 'Chưa khóa', fields: ['status'] });
  if (applied.code) chips.push({ label: applied.code, fields: ['code'] });
  const shown = data.result;
  const first = shown?.items[0];
  const locked = shown && first?.lockedRevision && shown.total === shown.items.length && shown.items.every(x => x.periodStatus === 'Locked' && x.periodId === first.periodId);
  return <div className="out-page out-page--lookup">
    <OutputHeader title="Tra cứu sản lượng" subtitle={manager ? 'Sản lượng và chứng từ thuộc phạm vi phòng Khai thác quản lý.' : 'Sản lượng trong phạm vi được phân công.'}
      actions={canCreate && <><ButtonLink to={ROUTES.outputSources} variant="secondary">Tiếp nhận dữ liệu khu vực</ButtonLink>
        <ButtonLink to={ROUTES.outputCreate}>Ghi nhận sản lượng</ButtonLink></>} />
    <Panel title="Bộ lọc tra cứu">
      <p className="out-filter-description">Lựa chọn được cập nhật theo khách hàng, hợp đồng và khoảng ngày.</p>
      <RequestState error={options.error} retry={options.retry} />
      <form onSubmit={event => { event.preventDefault(); if (validDates && options.result && !options.pending) apply({ ...draft, code: draft.code.trim() }); }}>
        <div className="out-grid out-grid--three">
          <ChoiceField label="Khách hàng" value={draft.customerId} choices={choices?.customers ?? []} all="Tất cả khách hàng" disabled={disabledChoices} onChange={id => change('customerId', id)} />
          <ChoiceField label="Hợp đồng" value={draft.contractId} choices={contracts.map(x => ({ id: x.id, label: x.code }))} disabled={disabledChoices}
            all="Tất cả hợp đồng" onChange={id => change('contractId', id)} />
          <ChoiceField label="Dịch vụ" value={draft.serviceId} choices={choices?.services ?? []} disabled={disabledChoices} all="Tất cả dịch vụ" onChange={id => change('serviceId', id)} />
          <label>Mã sản lượng<input value={draft.code} maxLength={40} onChange={event => change('code', event.target.value)} /></label>
        </div>
        <div className="out-filter-secondary">
          <ChoiceField label="Khu vực" value={draft.areaId} choices={choices?.areas ?? []} disabled={disabledChoices} all="Tất cả khu vực" onChange={id => change('areaId', id)} />
          <label>Từ ngày<input type="date" min="1900-01-01" max={draft.to || '9998-12-31'} value={draft.from} onChange={e => change('from', e.target.value)} /></label>
          <label>Đến ngày<input type="date" min={draft.from || '1900-01-01'} max="9998-12-31" value={draft.to} onChange={e => change('to', e.target.value)} /></label>
          <ChoiceField label="Trạng thái khóa kỳ" value={draft.status} disabled={disabledChoices} choices={(choices?.statuses ?? []).map(id => ({ id, label: id === 'Locked' ? 'Đã khóa' : 'Chưa khóa' }))}
            all="Tất cả trạng thái" onChange={id => change('status', id)} />
        </div>
        <div className="out-filter-footer"><small>Ngày phát sinh theo giờ Việt Nam (UTC+7).</small><div className="out-actions">
          <Button variant="secondary" onClick={() => apply({ ...EMPTY_FILTERS })}>Xóa bộ lọc</Button><Button type="submit" disabled={!validDates || options.pending || !!options.error}>Tra cứu</Button>
        </div></div>
      </form>
    </Panel>
    {!validDates && <Notice tone="danger">Từ ngày phải nhỏ hơn hoặc bằng Đến ngày.</Notice>}
    {(notice || changed) && <Notice>{notice || 'Bạn đã thay đổi bộ lọc. Bấm Tra cứu để áp dụng.'}</Notice>}
    <RequestState {...data} />
    {!data.pending && !data.error && shown && <Panel title={<span className="out-result-heading">Kết quả tra cứu <StatusBadge label={`${shown.total} bản ghi`} tone="info" /></span>}>
      {chips.length > 0 && <div className="out-chips"><span>Đang áp dụng:</span>{chips.map(chip => <span className="out-chip" key={chip.fields.join('-')}>
        {chip.label}<button type="button" aria-label={`Bỏ điều kiện ${chip.label}`} onClick={() => {
          const next = { ...applied }; chip.fields.forEach(field => { next[field] = ''; });
          if (chip.fields.includes('customerId')) next.contractId = '';
          apply(next);
        }}><Icon name="x" size={12} /></button></span>)}</div>}
      {shown.items.length ? <OutputTable lines={shown.items} lookup /> : <div className="out-empty"><Icon name="search" size={28} /><strong>Không có bản ghi phù hợp với bộ lọc.</strong><p>Thử thay đổi điều kiện hoặc xóa bộ lọc để tra cứu lại.</p></div>}
      <div className="out-pagination"><span>Hiển thị {shown.total ? (page - 1) * 20 + 1 : 0}–{Math.min(page * 20, shown.total)} / {shown.total} bản ghi · 20 dòng/trang</span><div className="out-actions">
        <Button variant="secondary" disabled={page < 2} onClick={() => setParams(filterParams(applied, page - 1))}>Trang trước</Button>
        <span className="out-current-page" aria-current="page">{page}</span>
        <Button variant="secondary" disabled={page * 20 >= shown.total} onClick={() => setParams(filterParams(applied, page + 1))}>Trang sau</Button>
      </div></div>
      {locked && first && <p className="out-muted">Số liệu kỳ {formatPeriod(first.billingPeriod)} của {first.contractCode} đã chốt theo phiên bản v{first.lockedRevision}.</p>}
    </Panel>}
  </div>;
}
