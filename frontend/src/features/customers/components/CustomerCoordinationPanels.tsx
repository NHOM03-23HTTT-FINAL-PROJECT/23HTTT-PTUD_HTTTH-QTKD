import { useEffect, useRef, useState } from 'react';
import { Alert } from '@/components/feedback/Alert';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { Button } from '@/components/button/Button';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import { COORDINATION_DEPARTMENTS, customerCoordinationApi, type CustomerCoordination } from '../api/customerCoordinationApi';

const department = (code: string) => COORDINATION_DEPARTMENTS[code] ?? code;

/** Hộp yêu cầu phối hợp về khách hàng của phòng ban người dùng; trả lời ngay tại đây. */
export function CustomerCoordinationInbox() {
  const [items, setItems] = useState<CustomerCoordination[]>();
  const [replies, setReplies] = useState<Record<string, string>>({});
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [loadError, setLoadError] = useState('');
  const [reload, setReload] = useState(0);
  const inFlight = useRef(false);
  useAutoRefresh(() => setReload(n => n + 1));
  useEffect(() => {
    let active = true;
    customerCoordinationApi.inbox().then(v => { if (active) { setItems(v); setLoadError(''); } })
      .catch(() => { if (active) setLoadError('Không thể tải yêu cầu phối hợp về khách hàng. Hệ thống sẽ tự thử lại.'); });
    return () => { active = false; };
  }, [reload]);
  async function reply(item: CustomerCoordination) {
    const text = replies[item.id]?.trim();
    if (inFlight.current || !text) return;
    inFlight.current = true; setBusy(true);
    try {
      const saved = await customerCoordinationApi.reply(item.id, text);
      setItems(v => v?.map(i => i.id === saved.id ? saved : i)); setError('');
    } catch (e) {
      setError(e instanceof ApiError && e.status === 409 ? 'Yêu cầu này đã được phòng bạn phản hồi. Danh sách đã được làm mới.' : 'Chưa ghi nhận được phản hồi. Hãy thử lại.');
      setReload(n => n + 1);
    } finally { inFlight.current = false; setBusy(false); }
  }
  return <section className="customer-card">
    <div className="customer-card__heading"><h2>Khách hàng tạm ngưng cần phòng bạn phối hợp</h2>
      <p>Xử lý phần việc được giao rồi phản hồi để Trưởng phòng Kinh doanh theo dõi và xem xét kích hoạt lại.</p></div>
    {(error || loadError) && <Alert tone="danger" title="Chưa hoàn tất">{error || loadError}</Alert>}
    {items && !items.length && <p>Chưa có yêu cầu phối hợp nào về khách hàng.</p>}
    {items?.map(item => <article className="directory-person" key={item.id}><div>
      <strong>{item.customerCode} · {item.customerName}</strong>{' '}
      <StatusBadge label={item.reply ? 'Đã phản hồi' : 'Chờ phản hồi'} tone={item.reply ? 'success' : 'warning'} />
      <p>{item.content}</p>
      <p>Gửi bởi {item.requestedBy} · {formatDateTime(item.requestedAt)}</p>
      {item.reply
        ? <p>Phản hồi: {item.reply} · {item.repliedBy}{item.repliedAt && ' · ' + formatDateTime(item.repliedAt)}</p>
        : <><TextAreaField label="Kết quả xử lý / xác nhận" required maxLength={4000} value={replies[item.id] ?? ''} disabled={busy}
            placeholder="Ví dụ: Đã đối chiếu và thu đủ công nợ theo biên bản ngày …"
            onChange={e => setReplies(v => ({ ...v, [item.id]: e.target.value }))} />
          <Button disabled={busy || !replies[item.id]?.trim()} onClick={() => void reply(item)}>Gửi phản hồi</Button></>}
    </div></article>)}
  </section>;
}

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
