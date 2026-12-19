import { useState } from 'react';
import { DateInput } from '@/components/form/DateInput';
import { Button } from '@/components/button/Button';
import { CheckboxFilter, ListFilters, SingleChoiceFilter } from '@/components/data-table/ListFilters';
import { Icon } from '@/components/icon/Icon';
import type { Choice, OutputOptions } from '../types/output';
import { formatPeriod } from '../utils/outputFormat';
import { conditions, includesDrafts, normalize, preparationParams, readPreparation, reasons, statuses,
  type PreparationFilters as Filters } from '../utils/outputPreparation';
import { Notice } from './OutputLayout';

type Props = {
  contracts: OutputOptions['contracts'];
  customers: Choice[];
  applied: Filters;
  apply: (filters: Filters) => void;
  mode?: 'staff' | 'manager';
};

export function PreparationFilters({ contracts: contractList, customers: customerList, applied, apply, mode = 'staff' }: Props) {
  const defaultStatus = mode === 'manager' ? 'Confirmed' : 'Draft';
  const [draft, setDraft] = useState(applied);
  const [notice, setNotice] = useState('');
  const invalid = !!draft.from && !!draft.to && draft.from > draft.to;
  const changed = preparationParams(draft, 1, defaultStatus).toString() !== preparationParams(applied, 1, defaultStatus).toString();
  const customers = new Map(customerList.map(c => [c.id, c.label]));
  const contracts = new Map(contractList.map(c => [c.id, c]));
  const options = contractList.filter(c => !draft.customers.length || draft.customers.includes(c.customerId));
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
      const label = field === 'contracts' ? contracts.get(id)?.code ?? 'Hợp đồng đã chọn'
        : field === 'customers' ? customers.get(id) ?? 'Khách hàng đã chọn' : reasons.find(r => r.value === id)!.label;
      chips.push({ label, patch: { [field]: applied[field].filter(value => value !== id) } });
    }
  }
  if (applied.from) chips.push({ label: 'Từ ' + formatPeriod(applied.from), patch: { from: '' } });
  if (applied.to) chips.push({ label: 'Đến ' + formatPeriod(applied.to), patch: { to: '' } });
  if (applied.status !== 'all') chips.push({ label: statuses.find(x => x.value === applied.status)!.label, patch: { status: 'all' } });
  if (applied.condition) chips.push({ label: conditions.find(x => x.value === applied.condition)!.label, patch: { condition: '', reasons: [] } });

  return <>
    <ListFilters primarySearch disabled={invalid} onSearch={event => {
      event.preventDefault();
      if (!invalid) submit(draft);
    }} search={<>
      <CheckboxFilter label="Hợp đồng" searchPlaceholder="Tìm mã HĐ hoặc tên khách hàng" value={draft.contracts}
        options={options.map(c => ({ value: c.id, label: c.code, searchText: `${c.code} ${c.customer}` })).sort(byLabel)}
        onChange={contracts => change({ contracts })} />
      <CheckboxFilter label="Khách hàng" searchPlaceholder="Tìm tên khách hàng" value={draft.customers}
        options={[...customers].map(([value, label]) => ({ value, label })).sort(byLabel)}
        onChange={customers => change({ customers })} />
      <label>Từ kỳ<DateInput type="month" value={draft.from} max={draft.to || '9999-12'}
        onChange={e => change({ from: e.target.value })} /></label>
      <label>Đến kỳ<DateInput type="month" value={draft.to} min={draft.from || '0001-01'} max="9999-12"
        onChange={e => change({ to: e.target.value })} /></label>
    </>}>
      <SingleChoiceFilter label="Trạng thái kỳ" options={statuses} value={draft.status} onChange={status => change({ status })} />
      {mode === 'staff' && (includesDrafts(draft.status) ? <>
        <SingleChoiceFilter label="Điều kiện trình" options={conditions} value={draft.condition}
          onChange={condition => change({ condition, reasons: condition === 'blocked' ? draft.reasons : [] })} />
        <CheckboxFilter label="Lý do bị chặn" options={reasons} value={draft.reasons} onChange={reasons => change({ reasons })} />
      </> : <>
        <Button disabled variant="secondary">Điều kiện trình</Button>
        <Button disabled variant="secondary">Lý do bị chặn</Button>
      </>)}
      <Button variant="ghost" onClick={() => submit(readPreparation(new URLSearchParams(), defaultStatus))}>Đặt lại</Button>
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
