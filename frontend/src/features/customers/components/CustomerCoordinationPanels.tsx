import { useEffect, useState } from 'react';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import { COORDINATION_DEPARTMENTS, customerCoordinationApi, type CustomerCoordination } from '../api/customerCoordinationApi';

const department = (code: string) => COORDINATION_DEPARTMENTS[code] ?? code;

/** Tình trạng phối hợp của lần tạm ngưng gần nhất, cho phía Kinh doanh trên hồ sơ khách hàng. */
export function CustomerCoordinationCard({ code, version }: { code: string; version: number }) {
  const [items, setItems] = useState<CustomerCoordination[]>([]);
  useEffect(() => {
    let active = true;
    customerCoordinationApi.forCustomer(code).then(v => { if (active) setItems(v); }).catch(() => undefined);
    return () => { active = false; };
  }, [code, version]);
  if (!items.length) return null;
  return <section className="side-card">
    <h2 className="side-card__title">Phối hợp phòng ban</h2>
    <p className="side-card__subtitle">Yêu cầu gửi khi tạm ngưng {formatDateTime(items[0].requestedAt)}</p>
    {items.map(i => <div className="side-card__item" key={i.id}>
      <span className="side-card__label">{department(i.department)}</span>
      <StatusBadge label={i.reply ? 'Đã phản hồi' : 'Chờ phản hồi'} tone={i.reply ? 'success' : 'warning'} />
      {i.reply && <span className="side-card__value">{i.reply} · {i.repliedBy}</span>}
    </div>)}
  </section>;
}
