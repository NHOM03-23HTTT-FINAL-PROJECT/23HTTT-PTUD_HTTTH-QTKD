import { useId, useRef, useState, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import type { Customer } from '@/features/customers/types/customer';
import type { ContractDraftForm } from '../hooks/useContractDraftForm';
import { useContractStepScroll } from '../hooks/useContractStepScroll';
import type { ContractServiceItem } from '../types/contract';
import { formatContractValueInput } from '../utils/contractValidation';

export function ContractStepGroup({ className, children }: { className: string; children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null);
  useContractStepScroll(ref);
  return <div className={className} ref={ref}>{children}</div>;
}

export function ContractSection({
  title,
  description,
  step,
  summary,
  actions,
  children,
}: {
  title: string;
  description?: string;
  step?: number;
  summary?: ReactNode;
  actions?: ReactNode;
  children: ReactNode;
}) {
  const heading = useRef<HTMLHeadingElement>(null);
  const headingId = useId();
  const contentId = useId();
  const [collapsed, setCollapsed] = useState(false);
  return (
    <section className={`contract-section contract-section--panel${step !== undefined ? ' contract-section--step' : ''}`} aria-labelledby={headingId}>
      {step !== undefined && (
        <button className="contract-section__jump" type="button" aria-label={`Đến bước ${step}: ${title}`}
          onClick={() => {
            setCollapsed(false);
            heading.current?.focus({ preventScroll: true });
            heading.current?.closest('section')?.scrollIntoView({ block: 'start' });
          }}
        >{step}</button>
      )}
      <div className="contract-section__heading">
        <div className="contract-section__title-row">
          <h2 id={headingId} ref={heading} tabIndex={step !== undefined ? -1 : undefined}>{title}</h2>
          {actions && <div className="contract-section__header-actions">{actions}</div>}
          {summary != null && (
            <button type="button" className="contract-section__toggle" aria-expanded={!collapsed} aria-controls={contentId}
              aria-label={`${collapsed ? 'Mở rộng' : 'Thu gọn'} ${title}`} onClick={() => setCollapsed(value => !value)}>
              <Icon name="chevron" size={16} />
            </button>
          )}
        </div>
        {description && <p>{description}</p>}
      </div>
      {summary == null ? children : (
        <>
          {collapsed && <p className="contract-section__summary">{summary}</p>}
          <div id={contentId} hidden={collapsed} className="contract-section__content">{children}</div>
        </>
      )}
    </section>
  );
}

function SourceCard({
  checked,
  title,
  onClick,
}: {
  checked: boolean;
  title: string;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      role="radio"
      aria-checked={checked}
      className={checked ? 'contract-source-card contract-source-card--selected' : 'contract-source-card'}
      onClick={onClick}
    >
      <span className="contract-radio" />
      <span>{title}</span>
    </button>
  );
}

function CustomerPicker({
  customers,
  value,
  error,
  disabled,
  onChange,
}: {
  customers: Customer[];
  value: string;
  error?: string;
  disabled?: boolean;
  onChange: (value: string) => void;
}) {
  const [keyword, setKeyword] = useState('');
  const [open, setOpen] = useState(false);
  const selected = customers.find((customer) => customer.code === value);
  const normalized = keyword.toLocaleLowerCase('vi');
  const filtered = customers
    .filter((customer) =>
      `${customer.code} ${customer.name} ${customer.taxCode}`.toLocaleLowerCase('vi').includes(normalized),
    )
    .slice(0, 8);
  return (
    <div className="field contract-customer-picker">
      <label className="field__label" htmlFor="contract-customer">
        Khách hàng<span className="field__required">*</span>
      </label>
      <div className={error ? 'field__box field__box--error' : 'field__box'}>
        <Icon name="search" className="field__icon" />
        <input
          id="contract-customer"
          className="field__input"
          value={open ? keyword : selected ? `${selected.code} · ${selected.name}` : keyword}
          disabled={disabled}
          aria-invalid={error ? true : undefined}
          placeholder="Tìm theo mã, tên hoặc mã số thuế"
          onFocus={() => {
            setKeyword('');
            setOpen(true);
          }}
          onChange={(event) => {
            setKeyword(event.target.value);
            setOpen(true);
          }}
        />
      </div>
      {open && (
        <div className="contract-customer-options">
          {filtered.length ? (
            filtered.map((customer) => (
              <button
                type="button"
                key={customer.code}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => {
                  onChange(customer.code);
                  setOpen(false);
                  setKeyword('');
                }}
              >
                <span>
                  <strong>{customer.name}</strong>
                  <small>
                    {customer.code} · MST {customer.taxCode}
                  </small>
                </span>
                <StatusBadge label="Hoạt động" tone="success" />
              </button>
            ))
          ) : (
            <p>Không tìm thấy khách hàng đang Hoạt động.</p>
          )}
        </div>
      )}
      {error && <p className="field__error">{error}</p>}
    </div>
  );
}

export function CustomerSnapshot({ customer, fallback }: { customer?: Customer; fallback?: string }) {
  if (!customer)
    return fallback ? <p>{fallback}</p> : null;
  return (
    <>
      <div className="contract-customer-group">
        <h3>Thông tin doanh nghiệp</h3>
        <dl className="contract-summary">
          <Summary label="Tên khách hàng" value={customer.name} />
          <Summary label="Mã số thuế" value={customer.taxCode || '—'} />
          <div className="contract-span-2"><dt>Địa chỉ</dt><dd>{customer.address || '—'}</dd></div>
        </dl>
      </div>
      <hr className="contract-divider" />
      <div className="contract-customer-group">
        <h3>Thông tin người đại diện</h3>
        <dl className="contract-summary">
          <Summary label="Người đại diện" value={customer.representative || '—'} />
          <Summary label="Người liên hệ" value={customer.contactName || '—'} />
          <Summary label="Chức vụ liên hệ" value={customer.contactTitle || '—'} />
          <Summary label="Điện thoại" value={customer.phone || '—'} />
          <Summary label="Email" value={customer.email ? <a href={`mailto:${customer.email}`}>{customer.email}</a> : '—'} />
        </dl>
      </div>
    </>
  );
}

function ServiceTable({
  items,
  serviceOptions,
  areaOptions,
  errors,
  quantityErrors,
  disabled,
  onChoose,
  onUpdate,
  onRemove,
}: {
  items: ContractServiceItem[];
  serviceOptions: Omit<ContractServiceItem, 'id' | 'areaCode'>[];
  areaOptions: { code: string; name: string }[];
  errors?: Record<string, string>;
  quantityErrors?: Record<string, string>;
  disabled?: boolean;
  onChoose: (id: string, code: string) => void;
  onUpdate: (id: string, patch: Partial<ContractServiceItem>) => void;
  onRemove: (id: string) => void;
}) {
  if (!items.length)
    return (
      <div className="contract-empty-services">
        <Icon name="list" />
        <p>Chưa có hạng mục dịch vụ.</p>
      </div>
    );
  return (
    <div className="contract-service-wrap">
      <table className="contract-service-table">
        <thead>
          <tr>
            <th>STT</th>
            <th>Hạng mục dịch vụ</th>
            <th>Gắn mặt bằng</th>
            <th>Khu vực thực hiện</th>
            <th>Số lượng ước tính</th>
            <th>
              <span className="visually-hidden">Thao tác</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {items.map((item, index) => (
            <tr key={item.id}>
              <td>{index + 1}</td>
              <td>
                <select
                  value={item.serviceCode}
                  disabled={disabled}
                  onChange={(event) => onChoose(item.id, event.target.value)}
                >
                  {serviceOptions.map((service) => (
                    <option key={service.serviceCode} value={service.serviceCode}>
                      {service.serviceName}
                    </option>
                  ))}
                </select>
                <small>
                  {item.serviceCode} · Đơn vị: {item.unit}
                </small>
              </td>
              <td>
                <label className="contract-switch">
                  <input
                    type="checkbox"
                    checked={item.requiresArea}
                    disabled
                    onChange={(event) =>
                      onUpdate(item.id, { requiresArea: event.target.checked, areaCode: '' })
                    }
                  />
                  <span>{item.requiresArea ? 'Có' : 'Không'}</span>
                </label>
              </td>
              <td>
                <select
                  value={item.areaCode}
                  disabled={disabled || !item.requiresArea}
                  aria-invalid={errors?.[item.id] ? true : undefined}
                  onChange={(event) => onUpdate(item.id, { areaCode: event.target.value })}
                >
                  <option value="">{item.requiresArea ? 'Chọn khu vực' : 'Không áp dụng'}</option>
                  {item.areaCode && !areaOptions.some((area) => area.code === item.areaCode) && (
                    <option value={item.areaCode}>{item.areaCode} · không còn Hoạt động</option>
                  )}
                  {areaOptions.map((area) => (
                    <option key={area.code} value={area.code}>
                      {area.code} · {area.name}
                    </option>
                  ))}
                </select>
                {errors?.[item.id] && <small className="field__error">{errors[item.id]}</small>}
              </td>
              <td className="contract-service-quantity">
                <input
                  type="text" inputMode="decimal"
                  aria-label={`Số lượng ước tính, hạng mục ${index + 1}`}
                  aria-invalid={!!quantityErrors?.[item.id]}
                  value={item.estimatedQuantity ?? ''}
                  placeholder="—"
                  disabled={disabled}
                  onChange={event => onUpdate(item.id, {
                    estimatedQuantity: event.currentTarget.value,
                  })}
                />
                {quantityErrors?.[item.id] && <small className="field__error">{quantityErrors[item.id]}</small>}
              </td>
              <td>
                <button
                  type="button"
                  className="contract-icon-button"
                  disabled={disabled}
                  aria-label={`Xóa ${item.serviceName}`}
                  onClick={() => onRemove(item.id)}
                >
                  <Icon name="x" size={16} />
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function Summary({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div>
      <dt>{label}</dt>
      <dd>{value}</dd>
    </div>
  );
}

/** Các nhóm trường của hồ sơ hợp đồng (01.2 / 03.1): khách hàng, mẫu, thông tin chung, phạm vi dịch vụ, nội dung. */
export function ContractFormFields({ form, disabled }: { form: ContractDraftForm; disabled?: boolean }) {
  if (form.optionsLoading) return <p role="status">Đang tải khách hàng, khu vực và dịch vụ…</p>;
  if (form.optionsError)
    return (
      <Alert
        tone="danger"
        title="Chưa tải được danh mục lập hợp đồng"
        action={
          <button type="button" onClick={form.reloadOptions}>
            Thử lại
          </button>
        }
      >
        Kiểm tra kết nối với backend. Nội dung đang nhập được giữ nguyên.
      </Alert>
    );
  const { options, values, errors, setField } = form;
  const selectedCustomer = options.customers.find((customer) => customer.code === values.customerCode);
  const selectedTemplate = options.templates.find((template) => template.code === values.templateCode);
  return (
    <>
      <ContractSection step={1} title="Khách hàng" description="Chỉ chọn khách hàng đang ở trạng thái Hoạt động.">
        <CustomerPicker
          customers={options.customers}
          value={values.customerCode}
          error={errors.customerCode}
          disabled={disabled}
          onChange={(code) => setField('customerCode', code)}
        />
        {selectedCustomer && <>
          <hr className="contract-divider" />
          <CustomerSnapshot customer={selectedCustomer} />
        </>}
      </ContractSection>

      <hr className="contract-divider" />
      <ContractSection
        step={2}
        title="Mẫu hợp đồng"
        description="Chọn mẫu có sẵn hoặc tự soạn."
      >
        <div className="contract-source-cards" role="radiogroup" aria-label="Cách lập hợp đồng">
          <SourceCard
            checked={values.sourceMode === 'template'}
            title="Dùng mẫu"
            onClick={() => form.changeSourceMode('template')}
          />
          <SourceCard
            checked={values.sourceMode === 'blank'}
            title="Tự soạn"
            onClick={() => form.changeSourceMode('blank')}
          />
        </div>
        {values.sourceMode === 'template' && (
          <div className="contract-grid">
            <SelectField
              label="Mẫu hợp đồng"
              required
              placeholder="Chọn mẫu hợp đồng"
              options={options.templates.map((item) => ({
                value: item.code,
                label: `${item.code} · ${item.name}`,
              }))}
              value={values.templateCode}
              error={errors.templateCode}
              disabled={disabled}
              onChange={form.chooseTemplate}
            />
            <InputField
              label="Phiên bản mẫu"
              value={selectedTemplate?.version ?? ''}
              placeholder="Tự hiển thị theo mẫu"
              disabled
              hint="Phiên bản đang có hiệu lực của mẫu đã chọn."
            />
          </div>
        )}
      </ContractSection>

      <hr className="contract-divider" />
      <ContractSection step={3} title="Thông tin chung">
        <InputField
          className="contract-span-2"
          label="Tên hợp đồng"
          required
          maxLength={500}
          value={values.title}
          error={errors.title}
          disabled={disabled}
          placeholder="Nhập tên hợp đồng"
          onChange={(event) => setField('title', event.target.value)}
        />
        <div className="contract-grid">
          <InputField
            label="Loại hợp đồng"
            required
            maxLength={100}
            list="contract-types"
            value={values.contractType}
            error={errors.contractType}
            disabled={disabled}
            placeholder="Chọn hoặc nhập loại hợp đồng"
            onChange={(event) => setField('contractType', event.target.value)}
          />
          <datalist id="contract-types">
            {options.contractTypes.map((type) => (
              <option key={type} value={type} />
            ))}
          </datalist>
          <div className="contract-date-grid">
            <InputField
              label="Bắt đầu hiệu lực"
              type="date"
              required
              value={values.effectiveFrom}
              max={values.effectiveTo || undefined}
              error={errors.effectiveFrom}
              disabled={disabled}
              onChange={(event) => setField('effectiveFrom', event.target.value)}
            />
            <InputField
              label="Kết thúc hiệu lực"
              type="date"
              required
              value={values.effectiveTo}
              min={values.effectiveFrom || undefined}
              error={errors.effectiveTo}
              disabled={disabled}
              onChange={(event) => setField('effectiveTo', event.target.value)}
            />
          </div>
          <InputField
            label="Giá trị hợp đồng"
            required
            inputMode="numeric"
            value={values.value}
            error={errors.value}
            disabled={disabled}
            placeholder="0"
            trailing={<span className="field__suffix">₫</span>}
            onChange={(event) => setField('value', formatContractValueInput(event.target.value))}
          />
          <InputField
            label="Điều khoản thanh toán"
            required
            maxLength={10000}
            value={values.paymentTerm}
            error={errors.paymentTerm}
            disabled={disabled}
            placeholder="VD: Chuyển khoản trong 30 ngày"
            onChange={(event) => setField('paymentTerm', event.target.value)}
          />
        </div>
      </ContractSection>

      <hr className="contract-divider" />
      <ContractSection
        step={4}
        title="Phạm vi dịch vụ & khu vực thực hiện"
        description="Hạng mục có gắn mặt bằng bắt buộc chọn khu vực đang Hoạt động."
        actions={<Button variant="secondary" disabled={disabled} onClick={form.addService}>Thêm</Button>}
      >
        <ServiceTable
          items={values.services}
          serviceOptions={options.services}
          areaOptions={options.areas}
          errors={errors.serviceAreas}
          quantityErrors={errors.serviceQuantities}
          disabled={disabled}
          onChoose={form.chooseService}
          onUpdate={form.updateService}
          onRemove={form.removeService}
        />
        {errors.services && <p className="field__error">{errors.services}</p>}
      </ContractSection>

      <hr className="contract-divider" />
      <ContractSection
        step={5}
        title="Nội dung hợp đồng"
        description={
          values.sourceMode === 'template'
            ? 'Nội dung được nạp từ mẫu và có thể điều chỉnh trong bản nháp.'
            : 'Nhập nội dung dự thảo theo thỏa thuận với khách hàng.'
        }
      >
        <div className={errors.content ? 'contract-editor contract-editor--error' : 'contract-editor'}>
          <div className="contract-editor__toolbar" aria-hidden="true">
            <strong>B</strong>
            <em>I</em>
            <span>Danh sách</span>
            <span>Căn lề</span>
          </div>
          <div className="contract-editor__body">
            {values.sourceMode === 'template' && (
              <nav className="contract-editor__clauses" aria-label="Điều khoản">
                <strong>Điều khoản</strong>
                <span>1. Phạm vi dịch vụ</span>
                <span>2. Giá trị & thanh toán</span>
                <span>3. Hiệu lực</span>
              </nav>
            )}
            <textarea
              aria-label="Nội dung hợp đồng"
              aria-invalid={errors.content ? true : undefined}
              maxLength={200000}
              value={values.content}
              disabled={disabled}
              placeholder="Nhập nội dung hợp đồng…"
              onChange={(event) => setField('content', event.target.value)}
            />
          </div>
        </div>
        {errors.content && <p className="field__error">{errors.content}</p>}
      </ContractSection>
    </>
  );
}
