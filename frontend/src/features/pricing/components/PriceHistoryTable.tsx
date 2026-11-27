import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceHistoryRow } from '../types/priceList';
import { CHANNEL_LABEL } from '../utils/priceListPresentation';

const EVENT = {
  Send: (r: PriceHistoryRow) => ({ label: `Gửi · ${CHANNEL_LABEL[r.channel ?? 'Email']}`, tone: 'info' as const }),
  Agreed: (r: PriceHistoryRow) => ({ label: r.outdated ? 'Đồng ý · hết giá trị' : 'Đồng ý', tone: r.outdated ? ('neutral' as const) : ('success' as const) }),
  Disagreed: () => ({ label: 'Không đồng ý', tone: 'danger' as const }),
};

/** "Lịch sử gửi & phản hồi khách hàng": mỗi lần gửi/phản hồi lưu riêng, không ghi đè lần trước. */
export function PriceHistoryTable({ code, rows }: { code: string; rows: PriceHistoryRow[] }) {
  return (
    <section className="price-card">
      <h2>Lịch sử gửi &amp; phản hồi khách hàng</h2>
      <p className="price-card__hint">Mỗi lần gửi và phản hồi được lưu lại kèm nội dung bảng giá tại thời điểm đó; không ghi đè lần trước.</p>
      {rows.length === 0 ? <p className="price-empty">Chưa gửi bảng giá cho khách hàng.</p> : (
        <div className="price-table-wrap">
          <table className="price-table">
            <thead><tr><th>Lần</th><th>Sự kiện</th><th>Thời điểm</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
            <tbody>
              {rows.map((r) => {
                const event = EVENT[r.kind](r);
                return (
                  <tr key={r.id}>
                    <td>{r.round || '—'}</td>
                    <td><StatusBadge label={event.label} tone={event.tone} /></td>
                    <td>{formatDateTime(r.at)}</td>
                    <td>{r.by}{r.kind !== 'Send' ? ' (ghi nhận)' : ''}</td>
                    <td>
                      {r.kind === 'Send' ? r.detail : (
                        <>
                          <button type="button" className="price-link" onClick={() => void priceListsApi.downloadResponseDocument(code, r.id, r.documentName ?? 'tai-lieu')}>{r.documentName}</button>
                          {r.detail && <div className="price-table__sub">{r.detail}</div>}
                        </>
                      )}
                      <div className="price-table__sub">Nội dung bản {r.version}{r.outdated ? ' · đã được chỉnh sửa sau đó' : ''}</div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
