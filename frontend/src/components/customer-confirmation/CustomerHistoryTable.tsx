import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { CHANNEL_LABEL, type ConfirmationHistoryRow } from './customerConfirmation';

type Props<T extends ConfirmationHistoryRow> = {
  rows: T[];
  title?: string;
  hint: string;
  emptyText: string;
  /** Dòng phụ dưới chi tiết, ví dụ phiên bản nội dung. */
  sub?: (row: T) => string | null;
  onDownload: (row: T) => void;
};

/** "Lịch sử gửi & phản hồi khách hàng": mỗi lần gửi/phản hồi lưu riêng, không ghi đè lần trước. */
export function CustomerHistoryTable<T extends ConfirmationHistoryRow>({ rows, title = 'Lịch sử gửi & phản hồi khách hàng', hint, emptyText, sub, onDownload }: Props<T>) {
  return (
    <section className="price-card">
      <h2>{title}</h2>
      <p className="price-card__hint">{hint}</p>
      {rows.length === 0 ? <p className="price-empty">{emptyText}</p> : (
        <div className="price-table-wrap">
          <table className="price-table">
            <thead><tr><th>Lần</th><th>Sự kiện</th><th>Thời điểm</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
            <tbody>
              {rows.map((r) => {
                const label = r.kind === 'Send' ? `Gửi · ${CHANNEL_LABEL[r.channel ?? 'Email']}` : r.kind === 'Agreed' ? (r.outdated ? 'Đồng ý · hết giá trị' : 'Đồng ý') : 'Không đồng ý';
                const tone = r.kind === 'Send' ? 'info' : r.kind === 'Agreed' ? (r.outdated ? 'neutral' : 'success') : 'danger';
                const note = sub?.(r);
                return (
                  <tr key={r.id}>
                    <td>{r.round || '—'}</td>
                    <td><StatusBadge label={label} tone={tone} /></td>
                    <td>{formatDateTime(r.at)}</td>
                    <td>{r.by}{r.kind !== 'Send' && !r.by.startsWith('Khách hàng') ? ' (ghi nhận)' : ''}</td>
                    <td>
                      {r.kind === 'Send' ? r.detail : (
                        <>
                          {r.documentName && <button type="button" className="price-link" onClick={() => onDownload(r)}>{r.documentName}</button>}
                          {r.detail && <div className="price-table__sub">{r.detail}</div>}
                        </>
                      )}
                      {note && <div className="price-table__sub">{note}</div>}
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
