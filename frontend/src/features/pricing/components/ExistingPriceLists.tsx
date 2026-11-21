import { Link } from 'react-router-dom';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDate } from '@/utils/format';
import type { ExistingPriceList } from '../types/priceList';
import { PRICE_LIST_STATUS_BADGE } from '../utils/priceListPresentation';

/** "Bảng giá cùng đối tượng": rà soát trước khi lập mới (bước 5). */
export type RowHighlight = { codes: string[]; tone: 'warning' | 'danger' };

export function ExistingPriceLists({ lists, highlight }: { lists: ExistingPriceList[]; highlight?: RowHighlight }) {
  return (
    <div className="price-existing">
      <h3>Bảng giá cùng đối tượng</h3>
      <p className="price-section__hint">
        Các bảng giá Dự thảo, Chờ duyệt, Yêu cầu chỉnh sửa, Bị từ chối, Đã duyệt hoặc Đang áp dụng của cùng khách hàng, hợp đồng và phạm vi – rà soát trước khi lập mới.
      </p>
      {lists.length === 0 ? (
        <p className="price-empty">Hợp đồng này chưa có bảng giá nào.</p>
      ) : (
        <table className="price-table">
          <thead>
            <tr><th>Mã bảng giá</th><th>Phạm vi áp dụng</th><th>Thời gian hiệu lực</th><th>Trạng thái</th></tr>
          </thead>
          <tbody>
            {lists.map((list) => {
              const badge = PRICE_LIST_STATUS_BADGE[list.status] ?? { label: list.status, tone: 'neutral' as const };
              return (
                <tr key={list.code} className={highlight?.codes.includes(list.code) ? `price-table__row--${highlight.tone}` : undefined}>
                  <td><Link to={`/bang-gia/${encodeURIComponent(list.code)}`}><strong>{list.code}</strong></Link><div className="price-table__sub">Phiên bản {list.versionNo}</div></td>
                  <td>{list.lineCount} loại dịch vụ</td>
                  <td>{formatDate(list.effectiveFrom)} – {formatDate(list.effectiveTo)}</td>
                  <td><StatusBadge label={badge.label} tone={badge.tone} /></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    </div>
  );
}
