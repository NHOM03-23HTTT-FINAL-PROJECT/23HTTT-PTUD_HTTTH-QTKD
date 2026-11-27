import { SelectField } from '@/components/form/SelectField';
import type { Choice, OutputOptions } from '../types/output';
import type { OutputFields } from '../utils/outputForm';

export function ChoiceField({ label, value, choices, onChange, all = 'Chọn', required }: {
  label: string; value: string; choices: Choice[]; onChange: (id: string) => void; all?: string; required?: boolean;
}) {
  return <SelectField label={label} value={value} options={choices.map(item => ({ value: item.id, label: item.label }))}
    placeholder={all} required={required} nativeRequired={required} onChange={onChange} />;
}

export function LineFields({ fields, change, options, fixedArea = false }: {
  fields: OutputFields; change: (next: Partial<OutputFields>) => void; options?: OutputOptions; fixedArea?: boolean;
}) {
  return <div className="out-line-fields">
    <ChoiceField label="Loại dịch vụ" value={fields.serviceId} choices={options?.services ?? []} required
      onChange={serviceId => change({ serviceId, unit: options?.services.find(item => item.id === serviceId)?.unit ?? '' })} />
    <label>Số lượng *<input type="number" min="0" max="999999999999999.9999" step="0.0001" required value={fields.quantity} onChange={e => change({ quantity: e.target.value })} /></label>
    <label>Đơn vị tính *<input required maxLength={50} value={fields.unit} onChange={e => change({ unit: e.target.value })} /></label>
    <label>Thời điểm thực hiện *<input type="datetime-local" step="1" required value={fields.performedAt} onChange={e => change({ performedAt: e.target.value })} /></label>
    {!fixedArea && <ChoiceField label="Khu vực" value={fields.areaId} choices={options?.areas ?? []} all="Không gắn khu vực" onChange={areaId => change({ areaId })} />}
  </div>;
}
