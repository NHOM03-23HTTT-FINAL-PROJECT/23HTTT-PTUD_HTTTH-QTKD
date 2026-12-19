import type { ReactNode } from 'react';
import { ContractSection } from '@/features/contracts/components/ContractFormParts';
import '@/features/contracts/pages/Contracts.css';

type FormSectionProps = {
  title: string;
  description?: string;
  /** Lưới 2 cột (mặc định) hoặc một cột cho ô nhiều dòng. */
  layout?: 'grid' | 'stack';
  step?: number;
  children: ReactNode;
};

/** Một nhóm trên biểu mẫu khách hàng: tiêu đề, mô tả và các trường; có `step` thì hiển thị như một bước của biểu mẫu. */
export function FormSection({ title, description, layout = 'grid', step, children }: FormSectionProps) {
  const body = <div className={layout === 'grid' ? 'customer-form__grid' : 'customer-form__stack'}>{children}</div>;
  if (step !== undefined) return <ContractSection step={step} title={title} description={description}>{body}</ContractSection>;
  return (
    <section className="customer-form__section">
      <div className="customer-card__heading">
        <h2>{title}</h2>
        {description && <p>{description}</p>}
      </div>
      {body}
    </section>
  );
}
