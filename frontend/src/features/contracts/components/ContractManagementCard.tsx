import type { ReactNode } from 'react';

export function ContractManagementCard({ description, fields }:
  { description?: string; fields: readonly (readonly [label: string, value: ReactNode])[] }) {
  return (
    <section className="contract-management">
      <h2 className="side-card__title">Thông tin quản lý</h2>
        {description && <p className="side-card__subtitle">{description}</p>}
        <dl className="contract-management-fields">
          {fields.map(([label, value]) => (
            <div className="side-card__item" key={label}>
              <dt className="side-card__label">{label}</dt>
              <dd className="side-card__value">{value}</dd>
            </div>
          ))}
        </dl>
    </section>
  );
}
