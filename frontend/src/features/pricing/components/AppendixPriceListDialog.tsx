import { useEffect, useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { AppendixPriceOptions, PriceContractItem, PriceListDraft } from '../types/priceList';
import { EMPTY_PRICE_LIST_DRAFT, priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';
import { lineKey, PriceLineTable } from './PriceLineTable';

type Load = { kind: 'loading' } | { kind: 'ok'; data: AppendixPriceOptions } | { kind: 'error'; error: unknown };

const sameKey = (serviceId: string, areaId: string | null) => `${serviceId}|${areaId ?? ''}`;

/** Bảng giá mới gồm các dòng giá hiện có (trừ dịch vụ bị gỡ) và dòng giá của dịch vụ phụ lục bổ sung. */
function startingPoint(data: AppendixPriceOptions, sourceCode: string): { items: PriceContractItem[]; draft: PriceListDraft } {
  const source = data.sources.find(item => item.code === sourceCode);
  const removed = new Set(data.removals.map(item => sameKey(item.serviceId, item.areaId)));
  const carried = (source?.lines ?? []).filter(line => !removed.has(sameKey(line.serviceId, line.areaId)));
  const rows = [
    ...carried.map(line => ({ ...line, price: String(line.unitPrice), tax: String(line.taxRate) })),
    ...data.additions.map(line => ({ ...line, price: '', tax: '8' })),
  ];
  const items = rows.map(row => ({
    itemId: '', serviceId: row.serviceId, serviceCode: row.unit, serviceName: row.serviceName, defaultUnit: row.unit,
    requiresArea: row.areaId != null, areaId: row.areaId, areaCode: null, areaName: row.areaName, areaActive: true,
  }));
  return {
    items,
    draft: {
      effectiveFrom: data.appendix.effectiveFrom, effectiveTo: data.appendix.endDate,
      lines: rows.map(row => ({ key: lineKey(), serviceId: row.serviceId, areaId: row.areaId ?? '', unit: row.unit, unitPrice: row.price, taxRate: row.tax })),
    },
  };
}

export function AppendixPriceListDialog({ appendixCode, onClose, onCreated }: { appendixCode: string; onClose: () => void; onCreated: (code: string) => void }) {
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [sourceCode, setSourceCode] = useState('');
  const [items, setItems] = useState<PriceContractItem[]>([]);
  const [draft, setDraft] = useState<PriceListDraft>(EMPTY_PRICE_LIST_DRAFT);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<unknown>(null);
  const inFlight = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    priceListsApi.appendixOptions(appendixCode, controller.signal).then(data => {
      setLoad({ kind: 'ok', data });
      setSourceCode(data.sources[0]?.code ?? '');
    }).catch(error => { if (!controller.signal.aborted) setLoad({ kind: 'error', error }); });
    return () => controller.abort();
  }, [appendixCode]);

  useEffect(() => {
    if (load.kind !== 'ok') return;
    const next = startingPoint(load.data, sourceCode);
    setItems(next.items);
    setDraft(next.draft);
    setSaveError(null);
  }, [load, sourceCode]);

  async function save() {
    if (load.kind !== 'ok' || inFlight.current) return;
    inFlight.current = true; setSaving(true); setSaveError(null);
    try {
      const created = await priceListsApi.createForAppendix(appendixCode, sourceCode, draft);
      onCreated(created.code);
    } catch (error) {
      setSaveError(error); setSaving(false);
    } finally { inFlight.current = false; }
  }

  const data = load.kind === 'ok' ? load.data : null;
  const fieldErrors = priceListFieldErrors(saveError);
  const noSource = data != null && data.sources.length === 0;
  return <Dialog title="Thêm bảng giá cho phụ lục" role="dialog" className="price-create-dialog" width={1040}
    onClose={() => { if (!saving) onClose(); }}
    actions={<>
      <Button variant="secondary" disabled={saving} onClick={onClose}>Hủy</Button>
      <Button disabled={!data || noSource || !draft.lines.length || saving} onClick={() => void save()}>{saving ? 'Đang lưu…' : 'Lưu dự thảo'}</Button>
    </>}>
    <div className="price-layout price-layout--embedded"><div className="price-main">
      {load.kind === 'loading' && <p role="status">Đang tải thông tin phụ lục…</p>}
      {load.kind === 'error' && <Alert tone="danger" title="Chưa lập được bảng giá cho phụ lục">{priceListErrorMessage(load.error)}</Alert>}
      {noSource && <Alert tone="warning" title="Hợp đồng chưa có bảng giá đã duyệt">Bảng giá của phụ lục được lập từ bảng giá đã duyệt hoặc đang áp dụng của hợp đồng gốc.</Alert>}
      {saveError != null && <Alert tone="danger" title="Chưa lưu được bảng giá">{priceListErrorMessage(saveError)}</Alert>}
      {data && !noSource && <>
        <dl className="price-read price-read--two">
          <div><dt>Phụ lục</dt><dd>{data.appendix.code} · {data.appendix.title}</dd></div>
          <div><dt>Hợp đồng</dt><dd>{data.contract.code} · {data.contract.title}</dd></div>
        </dl>
        <p className="price-section__hint">
          Bảng giá mới thay bảng giá gốc từ ngày phụ lục có hiệu lực ({formatDate(data.appendix.effectiveFrom)}); bảng giá gốc áp dụng đến hết ngày trước đó.
          Gồm các dòng giá hiện có và dòng giá của dịch vụ phụ lục bổ sung.
        </p>
        <div className="price-dates">
          <label className="field">
            <span className="field__label">Bảng giá gốc</span>
            <select className="price-input" aria-label="Bảng giá gốc" value={sourceCode} disabled={saving} onChange={event => setSourceCode(event.target.value)}>
              {data.sources.map(source => <option key={source.code} value={source.code}>
                {source.code} · phiên bản {source.versionNo} · {formatDate(source.effectiveFrom)} – {formatDate(source.effectiveTo)}
              </option>)}
            </select>
          </label>
        </div>
        <div className="price-dates">
          <InputField type="date" label="Ngày bắt đầu" required value={draft.effectiveFrom} error={fieldErrors.effectiveFrom}
            onChange={event => setDraft({ ...draft, effectiveFrom: event.target.value })} />
          <InputField type="date" label="Ngày kết thúc" required value={draft.effectiveTo} error={fieldErrors.effectiveTo}
            onChange={event => setDraft({ ...draft, effectiveTo: event.target.value })} />
        </div>
        {fieldErrors.lines && <Alert tone="danger" title="Phạm vi dòng giá chưa đúng">{fieldErrors.lines}</Alert>}
        <PriceLineTable fixedScope items={items} lines={draft.lines} errors={fieldErrors} onChange={lines => setDraft({ ...draft, lines })} />
      </>}
    </div></div>
  </Dialog>;
}
