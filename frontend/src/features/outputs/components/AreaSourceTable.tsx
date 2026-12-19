import { Link } from 'react-router-dom';
import { openPrimaryRowLink } from '@/components/data-table/rowNavigation';
import type { AreaSource } from '../types/output';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function AreaSourceTable({ rows }: { rows: AreaSource[] }) {
  return <div className="out-table-wrap"><table className="out-table">
    <thead><tr>
      <th scope="col">Mã dòng nguồn</th><th scope="col">Khách hàng / Hợp đồng</th>
      <th scope="col">Dịch vụ / Khu vực</th><th scope="col" className="out-number">Sản lượng</th><th scope="col">Kỳ / Thời điểm thực hiện</th>
      <th scope="col">Người bàn giao</th><th scope="col">Thời điểm bàn giao</th>
    </tr></thead>
    <tbody>{rows.map(source => <tr key={source.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
      <th scope="row"><Link to={{ search: new URLSearchParams({ source: source.id }).toString() }}>{source.reference}</Link><small>Phiên bản {source.revision}</small></th>
      <td>{source.customer}<small>{source.contractCode}</small></td>
      <td>{source.service}<small>{source.areaCode} · {source.areaName}</small></td>
      <td className="out-number">{outputQuantity(source.quantity, source.unit)}</td>
      <td>{formatPeriod(source.billingPeriod)}<small>{outputDate(source.performedAt)}</small></td>
      <td>{source.confirmedBy}</td><td>{outputDate(source.confirmedAt)}</td>
    </tr>)}</tbody>
  </table></div>;
}
