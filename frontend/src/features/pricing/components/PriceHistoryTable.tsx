import { ContractSection } from '@/features/contracts/components/ContractFormParts';
import { CHANNEL_LABEL } from '@/components/customer-confirmation/customerConfirmation';
import { Icon } from '@/components/icon/Icon';
import { formatDate, formatTime } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceHistoryRow } from '../types/priceList';

export function PriceHistoryTable({ code, rows }: { code: string; rows: PriceHistoryRow[] }) {
  const events = [...rows].sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
  return <ContractSection title="Lịch sử gửi &amp; phản hồi" summary={events.length ? events.length + " hoạt động" : "Chưa gửi bảng giá cho khách hàng."}>
    {events.length === 0 ? <p className="price-empty">Chưa gửi bảng giá cho khách hàng.</p> : <>
      <div className="contract-history__head" aria-hidden="true"><span>Thời gian</span><span>Hoạt động</span><span>Người thực hiện</span></div>
      <ol className="contract-history">
        {events.map(event => {
          const sent = event.kind === 'Send';
          const agreed = event.kind === 'Agreed';
          return <li key={event.id}>
            <span className="contract-history__node"><Icon name={sent ? 'arrow-right' : agreed ? 'check' : 'x-circle'} size={14} /></span>
            <time className="contract-history__time" dateTime={event.at}><strong>{formatTime(event.at)}</strong><span>{formatDate(event.at)}</span></time>
            <div className="contract-history__content">
              <strong>{sent ? 'Gửi bảng giá' : agreed ? 'Khách hàng xác nhận' : 'Khách hàng phản hồi'}</strong>
              {event.round > 0 && <p>Lần gửi {event.round}</p>}
              {event.channel && <p>{CHANNEL_LABEL[event.channel]}</p>}
              {!sent && event.detail && <p>{event.detail}</p>}
              {event.outdated && <p>Nội dung đã thay đổi sau sự kiện này.</p>}
              {event.documentName && <button type="button" className="price-link price-history__file" onClick={() => void priceListsApi.downloadResponseDocument(code, event.id, event.documentName ?? 'tai-lieu')}>{event.documentName}</button>}
            </div>
            <div className="contract-history__meta"><Icon name="user" size={14} /><span>{event.by || '—'}</span></div>
          </li>;
        })}
      </ol>
    </>}
  </ContractSection>;
}
