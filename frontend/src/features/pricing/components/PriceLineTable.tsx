import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { MoneyInput } from './MoneyInput';
import type { PriceContractItem, PriceLineDraft } from '../types/priceList';

type Props = {
  items: PriceContractItem[];
  lines: PriceLineDraft[];
  errors: Record<string, string>;
  onChange: (lines: PriceLineDraft[]) => void;
  /** Giữ nguyên tập dịch vụ: không thêm hay bỏ dòng giá. */
  fixedScope?: boolean;
};

let counter = 0;
export const lineKey = () => `line-${Date.now()}-${++counter}`;

/** Dòng giá của một dịch vụ thuộc hợp đồng; số tiền để trống để nhân viên nhập. */
export function newLine(item: PriceContractItem | undefined): PriceLineDraft {
  const unit = item?.defaultUnit ?? '';
  return { key: lineKey(), serviceId: item?.serviceId ?? '', areaId: item?.areaId ?? '', unit, unitPrice: '', taxRate: '8' };
}

/** Bảng "Dòng giá" (frame 01.3/01.10): chọn dịch vụ, đơn vị, đơn giá, thuế suất; dòng lỗi đánh dấu đỏ. */
export function PriceLineTable({ items, lines, errors, onChange, fixedScope = false }: Props) {
  const services = [...new Map(items.map((i) => [i.serviceId, i])).values()];
  const withArea = lines.some((line) => line.areaId);
  const patch = (index: number, change: Partial<PriceLineDraft>) => onChange(lines.map((line, i) => (i === index ? { ...line, ...change } : line)));
  const pickService = (index: number, serviceId: string) => {
    patch(index, { serviceId, areaId: '', unit: newLine(items.find((i) => i.serviceId === serviceId)).unit });
  };

  return (
    <div>
      {!fixedScope && <div className="price-line-actions"><Button variant="secondary" onClick={() => onChange([...lines, newLine(undefined)])} aria-label="Thêm dòng giá">Thêm</Button></div>}
      <div className="price-table-wrap">
        <table className="price-table price-table--lines">
          <colgroup><col className="c-stt" /><col />{withArea && <col className="c-area" />}<col className="c-unit" /><col className="c-price" /><col className="c-tax" /><col className="c-x" /></colgroup>
          <thead>
            <tr><th>STT</th><th>Loại dịch vụ</th>{withArea && <th>Khu vực thực hiện</th>}<th>Đơn vị tính</th><th>Đơn giá (₫)</th><th>Thuế suất</th><th /></tr>
          </thead>
          <tbody>
            {lines.map((line, index) => {
              const item = items.find((i) => i.serviceId === line.serviceId);
              const error = errors[`lines[${index}]`];
              return (
                <tr key={line.key} className={error ? 'price-table__row--danger' : undefined}>
                  <td>{index + 1}</td>
                  <td>
                    {item ? (
                      <>
                        <strong>{item.serviceName}</strong>
                        <div className={error ? 'price-table__sub price-table__sub--error' : 'price-table__sub'}>
                          {error ?? `${item.serviceCode} · ${item.requiresArea ? 'Gắn mặt bằng' : 'Không gắn mặt bằng'}`}
                        </div>
                      </>
                    ) : (
                      <>
                        <select className="price-input price-input--error" aria-label="Loại dịch vụ" value="" onChange={(e) => pickService(index, e.target.value)}>
                          <option value="">Chọn loại dịch vụ</option>
                          {services.map((s) => <option key={s.serviceId} value={s.serviceId}>{s.serviceCode} · {s.serviceName}</option>)}
                        </select>
                        {error && <div className="price-table__sub price-table__sub--error">{error}</div>}
                      </>
                    )}
                  </td>
                  {withArea && <td>{items.find((i) => i.serviceId === line.serviceId && i.areaId === line.areaId)?.areaName || '—'}</td>}
                  <td>{line.unit || '—'}</td>
                  <td><MoneyInput label="Đơn giá" value={line.unitPrice} invalid={Boolean(error) && !Number(line.unitPrice)} onChange={(unitPrice) => patch(index, { unitPrice })} /></td>
                  <td>
                    <div className="tax-input">
                      <input className="price-input" inputMode="decimal" aria-label="Thuế suất" value={line.taxRate} onChange={(e) => patch(index, { taxRate: e.target.value.replace(/[^\d.]/g, '') })} />
                      <span aria-hidden>%</span>
                    </div>
                  </td>
                  <td>
                    {!fixedScope && <button type="button" className="price-remove" aria-label="Bỏ dòng giá" onClick={() => onChange(lines.filter((_, i) => i !== index))}><Icon name="x" /></button>}
                  </td>
                </tr>
              );
            })}
            {lines.length === 0 && <tr><td colSpan={withArea ? 7 : 6} className="price-empty">{fixedScope ? 'Hợp đồng chưa có dịch vụ để lập bảng giá.' : 'Chưa có dòng giá.'}</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  );
}
