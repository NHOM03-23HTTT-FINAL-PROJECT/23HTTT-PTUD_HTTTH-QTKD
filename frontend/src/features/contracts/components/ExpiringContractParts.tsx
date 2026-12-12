import { useEffect, useState } from 'react';
import { customersApi } from '@/features/customers/api/customersApi';
import type { Customer } from '@/features/customers/types/customer';

export function CustomerContactCard({ customerCode }: { customerCode: string }) {
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [failed, setFailed] = useState(false);
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    let active = true;
    setFailed(false);
    customersApi
      .getCustomer(customerCode)
      .then((result) => active && setCustomer(result ?? null))
      .catch(() => active && setFailed(true));
    return () => {
      active = false;
    };
  }, [customerCode, retry]);

  if (!customer && !failed) return null;
  return (
    <section className="side-card">
      <h2 className="side-card__title">Liên hệ khách hàng</h2>
      {failed || !customer ? (
        <p className="side-card__subtitle">
          Chưa tải được thông tin liên hệ.{' '}
          <button type="button" className="contract-link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>
        </p>
      ) : (
        [
          ['Người liên hệ', [customer.contactName, customer.contactTitle].filter(Boolean).join(' · ')],
          ['Số điện thoại', customer.phone],
          ['Email', customer.email],
        ].map(([label, value]) => (
          <div key={label} className="side-card__item">
            <span className="side-card__label">{label}</span>
            <span className="side-card__value">{value || 'Chưa có'}</span>
          </div>
        ))
      )}
    </section>
  );
}
