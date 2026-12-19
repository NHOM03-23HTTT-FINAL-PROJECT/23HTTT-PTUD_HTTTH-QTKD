import { useEffect, useState } from 'react';
import { ChangedTag, InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { ContractSection, Summary } from './ContractFormParts';
import type { AppendixDraft, AppendixFormOptions } from '../types/appendix';
import { appendixExtensionBase, isAppendixDate, type AppendixErrors } from '../utils/appendixValidation';
import { ADJUSTMENT_LABELS, documentErrorMessage } from '../utils/documentPresentation';
import { buildAppendixServicePreview, getAppendixServiceChoices, type AppendixServiceBaseline } from '../utils/appendixServiceChoices';
import { appendicesApi } from '../api/appendicesApi';
import { formatDate, todayIso } from '@/utils/format';
import './AppendixForm.css';

export type AppendixServiceOptionsState = { at: string | null; loading: boolean; error: string | null; baseline: AppendixServiceBaseline | null };
export type AppendixFormFieldsProps = {
  draft: AppendixDraft; original?: AppendixDraft; options: AppendixFormOptions; errors: AppendixErrors; disabled?: boolean; editingCode?: string;
  setField: <K extends keyof AppendixDraft>(field: K, value: AppendixDraft[K]) => void;
  onServiceOptionsStateChange?: (state: AppendixServiceOptionsState) => void;
};
const nextDay = (iso: string) => new Date(Date.parse(`${iso}T00:00:00Z`) + 86400000).toISOString().slice(0, 10);

export function AppendixFormFields({ draft, original, options, errors, disabled, editingCode, setField, onServiceOptionsStateChange }: AppendixFormFieldsProps) {
  const changed = (key: keyof AppendixDraft) => !!original && JSON.stringify(draft[key]) !== JSON.stringify(original[key]);
  const has = (type: AppendixDraft['adjustmentTypes'][number]) => draft.adjustmentTypes.includes(type);
  const hasServices = has('services');
  const baselineAt = isAppendixDate(draft.effectiveFrom) ? draft.effectiveFrom : todayIso();
  const baselineKey = `${options.parent.code}:${baselineAt}`;
  const [baselineLoad, setBaselineLoad] = useState<{ key: string; loading: boolean; baseline: AppendixServiceBaseline | null; error: string | null }>({ key: '', loading: true, baseline: null, error: null });
  const [baselineRetry, setBaselineRetry] = useState(0);
  const baseline = baselineLoad.key === baselineKey ? baselineLoad.baseline : null;
  const baselineLoading = baselineLoad.key !== baselineKey || baselineLoad.loading;
  const baselineError = baselineLoad.key === baselineKey ? baselineLoad.error : null;
  const serviceContext = { effectiveFrom: baselineAt, applicableUntil: draft.applicableUntil, editingCode };
  useEffect(() => {
    if (!hasServices) return;
    const controller = new AbortController();
    setBaselineLoad({ key: baselineKey, loading: true, baseline: null, error: null });
    appendicesApi.effective(options.parent.code, controller.signal, baselineAt).then(result => {
      if (!controller.signal.aborted) setBaselineLoad({ key: baselineKey, loading: false, baseline: result.services, error: null });
    }).catch(error => {
      if (!controller.signal.aborted) setBaselineLoad({ key: baselineKey, loading: false, baseline: null, error: documentErrorMessage(error) });
    });
    return () => controller.abort();
  }, [hasServices, baselineKey, baselineAt, options.parent.code, baselineRetry]);
  useEffect(() => {
    onServiceOptionsStateChange?.({ at: baselineAt, loading: baselineLoading, error: baselineError, baseline });
  }, [onServiceOptionsStateChange, baselineAt, baselineLoading, baselineError, baseline]);
  function updateRow(index: number, patch: Partial<AppendixDraft['serviceChanges'][number]>) {
    setField('serviceChanges', draft.serviceChanges.map((row, i) => i === index ? { ...row, ...patch } : row));
  }
  function changeOperation(index: number, operation: 'add' | 'remove') {
    const row = draft.serviceChanges[index];
    const nextRows = draft.serviceChanges.map((item, i) => i === index ? { ...item, operation } : item);
    const choices = getAppendixServiceChoices(index, nextRows, baseline ?? [], options, serviceContext);
    const serviceValid = choices.services.some(item => item.value === row.serviceCode);
    const areaValid = row.areaCode === null ? choices.allowNoArea : choices.areas.some(item => item.value === row.areaCode);
    updateRow(index, { operation, ...(!serviceValid ? { serviceCode: '', areaCode: null } : !areaValid ? { areaCode: null } : {}) });
  }
  const parent = options.parent;
  const extensionBase = appendixExtensionBase(options, editingCode);
  return <>
    <ContractSection step={1} title="Hợp đồng gốc" summary={`${parent.code} · ${parent.title}`}>
      <dl className="contract-summary">
        <Summary label="Mã hợp đồng" value={parent.code} />
        <Summary label="Khách hàng" value={parent.customerName} />
        <Summary label="Tên hợp đồng" value={parent.title} />
        <Summary label="Thời gian hiệu lực" value={`${formatDate(parent.effectiveFrom)} – ${formatDate(parent.effectiveTo)}`} />
      </dl>
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection step={2} title="Thông tin phụ lục" description="Người tạo được ghi nhận là người phụ trách phụ lục.">
      <InputField label="Tên phụ lục" required maxLength={500} value={draft.title} error={errors.title} changed={changed('title')} disabled={disabled} placeholder="Nhập tên phụ lục" onChange={e => setField('title', e.target.value)} />
      <div className="contract-grid">
        <InputField label="Ngày bắt đầu hiệu lực" required type="date" min={parent.effectiveFrom} value={draft.effectiveFrom} error={errors.effectiveFrom} changed={changed('effectiveFrom')} disabled={disabled} onChange={e => setField('effectiveFrom', e.target.value)} />
        <InputField label="Ngày kết thúc áp dụng (nếu có)" type="date" min={draft.effectiveFrom || undefined} value={draft.applicableUntil ?? ''} error={errors.applicableUntil} changed={changed('applicableUntil')} disabled={disabled} onChange={e => setField('applicableUntil', e.target.value || null)} />
      </div>
      <TextAreaField label="Lý do lập phụ lục" required rows={3} maxLength={4000} value={draft.reason} error={errors.reason} changed={changed('reason')} disabled={disabled} placeholder="Nhập lý do lập phụ lục" onChange={e => setField('reason', e.target.value)} />
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection step={3} title="Loại điều chỉnh" description="Chọn một hoặc nhiều loại; các trường nhập liệu bên dưới thay đổi theo lựa chọn.">
      <div role="group" aria-label="Loại điều chỉnh" aria-describedby={errors.adjustmentTypes ? 'appendix-types-error' : undefined} className="appendix-type-grid">
        {options.adjustmentTypes.map(type => <label key={type.code} className={`appendix-type${has(type.code) ? ' appendix-type--selected' : ''}`}>
          <input type="checkbox" checked={has(type.code)} disabled={disabled} aria-invalid={!!errors.adjustmentTypes || undefined} onChange={e => setField('adjustmentTypes', e.target.checked ? [...draft.adjustmentTypes, type.code] : draft.adjustmentTypes.filter(t => t !== type.code))} />
          <span>{ADJUSTMENT_LABELS[type.code]}</span>
        </label>)}
      </div>
      {changed('adjustmentTypes') && <ChangedTag />}
      {errors.adjustmentTypes && <p id="appendix-types-error" className="field__error">{errors.adjustmentTypes}</p>}
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection step={4} title="Nội dung điều chỉnh" description="Chỉ hiển thị các nhóm tương ứng với loại điều chỉnh đã chọn.">
      {!draft.adjustmentTypes.length && <p className="field__hint">Chọn loại điều chỉnh để nhập nội dung phụ lục.</p>}
      {has('extension') && <div className="appendix-adjustment"><h3>Gia hạn hợp đồng</h3><div className="contract-grid">
        <SelectField label="Mốc kết thúc cần gia hạn" required value={draft.extensionBaseEndDate ?? ''} placeholder="Chọn mốc kết thúc cần gia hạn" options={[{ value: extensionBase.value, label: `${formatDate(extensionBase.value)}${extensionBase.reservationCode ? ` · sau ${extensionBase.reservationCode}` : ' · hiệu lực hiện hành'}` }]} error={errors.extensionBaseEndDate} changed={changed('extensionBaseEndDate')} disabled={disabled} onChange={value => setField('extensionBaseEndDate', value || null)} />
        <InputField label="Ngày kết thúc mới" type="date" required min={draft.extensionBaseEndDate ? nextDay(draft.extensionBaseEndDate) : undefined} value={draft.newContractEndDate ?? ''} error={errors.newContractEndDate} changed={changed('newContractEndDate')} disabled={disabled} onChange={e => setField('newContractEndDate', e.target.value || null)} />
      </div><p className="field__hint">Mốc gia hạn bao gồm chuỗi phụ lục đang giữ chỗ, kể cả Nháp. Hệ thống kiểm tra lại xung đột khi lưu.</p></div>}
      {has('services') && <div className="appendix-adjustment">
        <div className="contract-section__title-row">
          <h3>Điều chỉnh dịch vụ và khu vực {changed('serviceChanges') && <ChangedTag />}</h3>
          <Button variant="secondary" disabled={disabled || baselineLoading || !!baselineError || draft.serviceChanges.length >= 500}
            onClick={() => setField('serviceChanges', [...draft.serviceChanges, { serviceCode: '', areaCode: null, operation: 'add' }])}>Thêm</Button>
        </div>
        <p className="field__hint">Dịch vụ đang áp dụng tại ngày {formatDate(baselineAt)}. Chỉ loại bỏ cặp dịch vụ và khu vực có trong danh sách này. Trưởng phòng Khai thác gán khu vực cho dịch vụ bổ sung sau khi lưu.</p>
        {baselineLoading && <p role="status" className="field__hint">Đang tải dịch vụ và khu vực của hợp đồng…</p>}
        {baselineError && <Alert tone="danger" title="Chưa tải được dịch vụ đang áp dụng" action={<button type="button" className="alert__link" disabled={disabled} onClick={() => setBaselineRetry(value => value + 1)}>Tải lại</button>}>{baselineError} Nội dung đã nhập được giữ nguyên.</Alert>}
        {baseline && <div className="appendix-service-preview"><h4>Dịch vụ và khu vực trên hợp đồng</h4>
          {!baseline.length && <p className="field__hint">Hợp đồng chưa có dịch vụ đang áp dụng tại ngày này.</p>}
          <ul aria-label="Dịch vụ gốc và thay đổi dự kiến">{buildAppendixServicePreview(baseline, draft.serviceChanges, options).map((row, index) => <li key={`${row.serviceCode}:${row.areaCode ?? ''}:${row.operation}:${index}`} className={`appendix-service-preview__row appendix-service-preview__row--${row.operation}`}>
            <span className="appendix-service-preview__sign">{row.operation === 'remove' ? '− Loại bỏ' : row.operation === 'add' ? '+ Bổ sung' : 'Giữ nguyên'}</span><span><strong>{row.serviceName}</strong><small>{row.areaCode ? `${row.areaCode} · ${row.areaName || row.areaCode}` : row.operation === 'add' ? assignedArea(row, options) : 'Không gắn khu vực'}</small></span>
          </li>)}</ul>
        </div>}
        {draft.serviceChanges.map((row, index) => {
          const service = options.services.find(item => item.serviceCode === row.serviceCode);
          const choices = getAppendixServiceChoices(index, draft.serviceChanges, baseline ?? [], options, serviceContext);
          const serviceChoices = choices.services.some(item => item.value === row.serviceCode) || !row.serviceCode ? choices.services : [...choices.services, { value: row.serviceCode, label: `${baseline?.find(item => item.serviceCode === row.serviceCode)?.serviceName || service?.serviceName || row.serviceCode} · cần kiểm tra lại` }];
          const areaChoices = choices.areas.some(item => item.value === row.areaCode) || !row.areaCode ? choices.areas : [...choices.areas, { value: row.areaCode, label: `${row.areaCode} · cần kiểm tra lại` }];
          const rowDisabled = disabled || baselineLoading || !!baselineError;
          return <div className="appendix-service-row" key={index}>
            <SelectField label={`Thao tác ${index + 1}`} placeholder="Chọn thao tác" options={[{ value: 'add', label: 'Bổ sung' }, { value: 'remove', label: 'Loại bỏ' }]} value={row.operation} disabled={rowDisabled} onChange={operation => { if (operation) changeOperation(index, operation as 'add' | 'remove'); }} />
            <SelectField label={`Dịch vụ ${index + 1}`} required placeholder="Chọn dịch vụ" options={serviceChoices} value={row.serviceCode} disabled={rowDisabled} error={errors.serviceChanges && !row.serviceCode ? 'Chọn dịch vụ.' : undefined} onChange={serviceCode => updateRow(index, { serviceCode, areaCode: null })} />
            {row.operation === 'add' ? <ReadField label={`Khu vực thực hiện ${index + 1}`} value={assignedArea(row, options)} /> : <SelectField label={`Khu vực thực hiện ${index + 1}`} required={!choices.allowNoArea} placeholder={choices.allowNoArea ? 'Không chọn khu vực' : 'Chọn khu vực'} options={areaChoices} value={row.areaCode ?? ''} error={errors.serviceChanges && row.serviceCode && !choices.allowNoArea && !row.areaCode ? 'Chọn khu vực.' : undefined} disabled={rowDisabled || !row.serviceCode} onChange={areaCode => updateRow(index, { areaCode: areaCode || null })} />}
            <button type="button" className="contract-icon-button" disabled={disabled} aria-label={`Xóa thay đổi dịch vụ ${index + 1}`} onClick={() => setField('serviceChanges', draft.serviceChanges.filter((_, i) => i !== index))}><Icon name="x" size={16} /></button>
          </div>;
        })}
        {errors.serviceChanges && <p className="field__error" role="alert">{errors.serviceChanges}</p>}
      </div>}
      {has('terms') && <div className="appendix-adjustment"><h3>Điều chỉnh điều khoản</h3><div className="contract-grid">
        <TextAreaField label="Nội dung trước điều chỉnh (nếu có)" rows={5} maxLength={100000} value={draft.termsBefore ?? ''} disabled={disabled} error={errors.termsBefore} changed={changed('termsBefore')} onChange={e => setField('termsBefore', e.target.value)} />
        <TextAreaField label="Nội dung sau điều chỉnh" required rows={5} maxLength={100000} value={draft.termsAfter ?? ''} disabled={disabled} error={errors.termsAfter} changed={changed('termsAfter')} onChange={e => setField('termsAfter', e.target.value)} />
      </div></div>}
      {has('other') && <div className="appendix-adjustment"><h3>Điều chỉnh khác</h3>
        <InputField label="Tên nội dung điều chỉnh" required maxLength={500} value={draft.otherName ?? ''} disabled={disabled} error={errors.otherName} changed={changed('otherName')} onChange={e => setField('otherName', e.target.value)} />
        <div className="contract-grid">
          <TextAreaField label="Nội dung trước điều chỉnh (nếu có)" rows={5} maxLength={100000} value={draft.otherBefore ?? ''} disabled={disabled} error={errors.otherBefore} changed={changed('otherBefore')} onChange={e => setField('otherBefore', e.target.value)} />
          <TextAreaField label="Nội dung sau điều chỉnh" required rows={5} maxLength={100000} value={draft.otherAfter ?? ''} disabled={disabled} error={errors.otherAfter} changed={changed('otherAfter')} onChange={e => setField('otherAfter', e.target.value)} />
        </div>
      </div>}
    </ContractSection>
  </>;
}

/** Khu vực đã gán cho dịch vụ bổ sung, hoặc tình trạng chờ gán. */
function assignedArea(row: { serviceCode: string; areaCode: string | null }, options: AppendixFormOptions): string {
  if (row.areaCode) {
    const area = options.serviceAreas.find(item => item.serviceCode === row.serviceCode && item.areaCode === row.areaCode);
    return area ? `${area.areaCode} · ${area.areaName}` : row.areaCode;
  }
  const service = options.services.find(item => item.serviceCode === row.serviceCode);
  return !service ? '—' : service.requiresArea ? 'Chờ gán khu vực' : 'Không gắn khu vực';
}

function ReadField({ label, value }: { label: string; value: string }) {
  return <div className="field"><span className="field__label">{label}</span><div className="field__box field__box--disabled">{value}</div></div>;
}
