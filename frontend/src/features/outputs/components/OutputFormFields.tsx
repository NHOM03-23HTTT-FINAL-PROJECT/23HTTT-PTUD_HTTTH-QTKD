import { SelectField } from '@/components/form/SelectField';
import { ChangedTag } from '@/components/form/InputField';
import { Icon } from '@/components/icon/Icon';
import { useEffect, useId, type ReactNode } from 'react';
import type { Choice, OutputOptions } from '../types/output';
import type { OutputFields } from '../utils/outputForm';
import { useOutputInput } from '../hooks/useOutputInput';
import { outputMessage } from '../utils/outputErrors';
import { Notice, RequestState } from './OutputLayout';

export function ChoiceField({ label, value, choices, onChange, all = 'Chọn', required, disabled, changed }: {
  label: string; value: string; choices: Choice[]; onChange: (id: string) => void; all?: string; required?: boolean; disabled?: boolean; changed?: boolean;
}) {
  return <SelectField label={label} value={value} options={choices.map(item => ({ value: item.id, label: item.label }))}
    placeholder={all} required={required} nativeRequired={required} onChange={onChange} disabled={disabled} changed={changed} />;
}

export function LineFields({ fields, change, options, fixedArea = false, disabled = false, previous, actions }: {
  fields: OutputFields; change: (next: Partial<OutputFields>) => void; options?: OutputOptions; fixedArea?: boolean; disabled?: boolean; previous?: OutputFields; actions?: ReactNode;
}) {
  const unitList = useId();
  const service = options?.services.find(item => item.id === fields.serviceId);
  const time = <label key="time"><span>{fixedArea ? 'Thời điểm thực hiện' : 'Thời điểm phát sinh (UTC+7)'}<span className="field__required"> *</span></span><input type="datetime-local" step="1" required min="1900-01-01T00:00" max="9998-12-31T23:59:59" value={fields.performedAt} onChange={e => change({ performedAt: e.target.value })} /></label>;
  const serviceField = <ChoiceField key="service" label="Loại dịch vụ" value={fields.serviceId} choices={options?.services ?? []} required
      disabled={disabled} changed={!!previous && previous.serviceId !== fields.serviceId}
      onChange={serviceId => change({ serviceId, unit: options?.services.find(item => item.id === serviceId)?.unit ?? '' })} />;
  const area = <ChoiceField key="area" label="Khu vực" value={fields.areaId} choices={options?.areas ?? []} required={!!service?.requiresArea}
      disabled={disabled || !fields.serviceId} changed={!!previous && previous.areaId !== fields.areaId}
      all={service?.requiresArea ? 'Chọn khu vực' : 'Không gắn khu vực'} onChange={areaId => change({ areaId })} />;
  const quantity = <label key="quantity"><span>Số lượng<span className="field__required"> *</span> {previous && previous.quantity !== fields.quantity && <ChangedTag />}</span><input type="number" className={previous && previous.quantity !== fields.quantity ? 'out-input--changed' : ''} min="0" max="999999999999999.9999" step="0.0001" required value={fields.quantity} onChange={e => change({ quantity: e.target.value })} /></label>;
  const unit = <label key="unit"><span>Đơn vị tính<span className="field__required"> *</span></span><input required list={unitList} maxLength={50} value={fields.unit} onChange={e => change({ unit: e.target.value })} /><datalist id={unitList}>{service?.unit && <option value={service.unit} />}</datalist></label>;
  return <div className={`out-line-fields${actions ? ' out-line-fields--actions' : ''}${fixedArea ? ' out-line-fields--fixed-area' : ''}`}>
    {fixedArea ? [serviceField, quantity, unit, time] : [time, serviceField, area, quantity, unit]}
    {actions && <div className="out-line-action">{actions}</div>}
  </div>;
}

export function DependentLineFields({ contractId, fields, change, lineId, originalPerformedAt, previous, onReady, actions }: {
  contractId: string; fields: OutputFields; change: (patch: Partial<OutputFields>) => void; lineId?: string;
  originalPerformedAt?: string | null; previous?: OutputFields; onReady: (ready: boolean) => void; actions?: ReactNode;
}) {
  const input = useOutputInput(contractId, fields, change, lineId, originalPerformedAt);
  useEffect(() => { onReady(input.ready); }, [input.ready, onReady]);
  return <>
    <p className="out-scope-hint"><Icon name="clock" size={16} />Theo hợp đồng, phụ lục có hiệu lực và phân công · Giờ Việt Nam (UTC+7).</p>
    <RequestState error={input.error} retry={input.retry} />
    {input.options?.error && <Notice tone="warning">{outputMessage(input.options.error)}</Notice>}
    {input.notice && <Notice>{input.notice}</Notice>}
    <LineFields fields={fields} change={change} options={input.displayOptions}
      previous={previous} actions={actions} disabled={!contractId || !fields.performedAt || input.pending || !!input.error || !!input.options?.error} />
    {input.pending && contractId && fields.performedAt && <small role="status">Đang cập nhật dịch vụ và khu vực phù hợp…</small>}
    {!input.pending && fields.performedAt && input.options && !input.options.error && input.options.services.length === 0 &&
      <Notice tone="warning">Không có dịch vụ và khu vực phù hợp với hợp đồng tại thời điểm phát sinh trong phạm vi được phân công.</Notice>}
  </>;
}
