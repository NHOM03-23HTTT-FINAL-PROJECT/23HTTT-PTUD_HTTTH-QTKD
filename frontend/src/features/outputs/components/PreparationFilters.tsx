import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { CheckboxFilter, ListFilters, SingleChoiceFilter } from '@/components/data-table/ListFilters';
import { Icon } from '@/components/icon/Icon';
import type { PreparedPeriod } from '../types/output';
import { formatPeriod } from '../utils/outputFormat';
import { conditions, includesDrafts, normalize, preparationParams, readPreparation, reasons, statuses,
  type PreparationFilters as Filters } from '../utils/outputPreparation';
import { Notice } from './OutputLayout';

type Props = { periods: PreparedPeriod[]; applied: Filters; apply: (filters: Filters) => void };

export function PreparationFilters({ periods, applied, apply }: Props) {
  const [draft, setDraft] = useState(applied);
  const [notice, setNotice] = useState('');
  const invalid = !!draft.from && !!draft.to && draft.from > draft.to;
  const changed = preparationParams(draft).toString() !== preparationParams(applied).toString();
  const customers = new Map(periods.map(p => [p.customerId, p.customer]));
  const contracts = new Map(periods.map(p => [p.contractId, p]));
  const options = [...contracts.values()].filter(p => !draft.customers.length || draft.customers.includes(p.customerId));
  const byLabel = (a: { label: string }, b: { label: string }) => a.label.localeCompare(b.label, 'vi', { numeric: true });

  function change(patch: Partial<Filters>) {
    const next = normalize({ ...draft, ...patch });
    if (patch.customers) {
      next.contracts = draft.contracts.filter(id => !next.customers.length || next.customers.includes(contracts.get(id)?.customerId ?? ''));
      if (next.contracts.length < draft.contracts.length) setNotice('Đã bỏ hợp đồng không thuộc khách hàng vừa chọn. ');
    }
    setDraft(next);
  }
  function submit(next: Filters) {
    setNotice('');
    setDraft(next);
    apply(next);
  }

  const chips: { label: string; patch: Partial<Filters> }[] = [];
  for (const field of ['contracts', 'customers', 'reasons'] as const) {
    for (const id of applied[field]) {
      const label = field === 'contracts' ? contracts.get(id)?.contractCode ?? 'Hợp đồng đã chọn'
        : field === 'customers' ? customers.get(id) ?? 'Khách hàng đã chọn' : reasons.find(r => r.value === id)!.label;
      chips.push({ label, patch: { [field]: applied[field].filter(value => value !== id) } });
    }
  }
  if (applied.from) chips.push({ label: 'Từ ' + formatPeriod(applied.from), patch: { from: '' } });
  if (applied.to) chips.push({ label: 'Đến ' + formatPeriod(applied.to), patch: { to: '' } });
  if (applied.status !== 'all') chips.push({ label: statuses.find(x => x.value === applied.status)!.label, patch: { status: 'all' } });
  if (applied.condition) chips.push({ label: conditions.find(x => x.value === applied.condition)!.label, patch: { condition: '', reasons: [] } });

  return <>
    <ListFilters showSearchLabel disabled={invalid} onSearch={event => {
      event.preventDefault();
      if (!invalid) submit(draft);
    }} search={<>
      <CheckboxFilter label="Hợp đồng" searchPlaceholder="Tìm mã hợp đồng" value={draft.contracts}
        options={options.map(p => ({ value: p.contractId, label: p.contractCode })).sort(byLabel)}
        onChange={contracts => change({ contracts })} />
      <CheckboxFilter label="Khách hàng" searchPlaceholder="Tìm tên khách hàng" value={draft.customers}
        options={[...customers].map(([value, label]) => ({ value, label })).sort(byLabel)}
        onChange={customers => change({ customers })} />
      <label>Từ kỳ<input type="month" value={draft.from} max={draft.to || '9999-12'}
        onChange={e => change({ from: e.target.value })} /></label>
      <label>Đến kỳ<input type="month" value={draft.to} min={draft.from || '0001-01'} max="9999-12"
        onChange={e => change({ to: e.target.value })} /></label>
    </>}>
      <SingleChoiceFilter label="Trạng thái kỳ" options={statuses} value={draft.status} onChange={status => change({ status })} />
      {includesDrafts(draft.status) ? <>
        <SingleChoiceFilter label="Điều kiện trình" options={conditions} value={draft.condition}
          onChange={condition => change({ condition, reasons: condition === 'blocked' ? draft.reasons : [] })} />
        <CheckboxFilter label="Lý do bị chặn" options={reasons} value={draft.reasons} onChange={reasons => change({ reasons })} />
      </> : <>
        <Button disabled variant="secondary">Điều kiện trình</Button>
        <Button disabled variant="secondary">Lý do bị chặn</Button>
      </>}
      <Button variant="secondary" onClick={() => submit(readPreparation(new URLSearchParams()))}>Đặt lại</Button>
    </ListFilters>
    {invalid && <Notice tone="danger">Từ kỳ phải trước hoặc bằng Đến kỳ.</Notice>}
    {!invalid && (changed || notice) && <Notice>{notice}Bấm Tìm kiếm để áp dụng bộ lọc.</Notice>}
    {chips.length > 0 && <div className="out-chips">Đang áp dụng
      {chips.map(({ label, patch }, index) => <span key={index} className="out-chip">{label}
        <button type="button" aria-label={`Bỏ điều kiện ${label}`} onClick={() => submit({ ...applied, ...patch })}>
          <Icon name="x" size={12} />
        </button>
      </span>)}
    </div>}
  </>;
}
