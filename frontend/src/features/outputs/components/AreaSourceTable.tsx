import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import type { AreaSource } from '../types/output';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function AreaSourceTable({ rows, busy, download, action }: {
  rows: AreaSource[]; busy?: boolean;
  download: (source: AreaSource) => void;
  action: (source: AreaSource) => React.ReactNode;
}) {
  return <div className="out-table-wrap"><table className="out-table">
    <thead><tr>
      <th scope="col">Mã dòng nguồn</th><th scope="col">Khách hàng / Hợp đồng</th>
      <th scope="col">Dịch vụ / Khu vực</th><th scope="col">Sản lượng</th><th scope="col">Kỳ / Thời điểm thực hiện</th>
      <th scope="col">Bàn giao</th><th scope="col">Thao tác</th>
    </tr></thead>
    <tbody>{rows.map(source => <tr key={source.id}>
      <th scope="row">{source.reference}<small>Phiên bản {source.revision}</small></th>
      <td>{source.customer}<small>{source.contractCode}</small></td>
      <td>{source.service}<small>{source.areaCode} · {source.areaName}</small></td>
      <td>{outputQuantity(source.quantity, source.unit)}</td>
      <td>{formatPeriod(source.billingPeriod)}<small>{outputDate(source.performedAt)}</small></td>
      <td>{source.confirmedBy}<small>{outputDate(source.confirmedAt)}</small>
        <Button variant="ghost" disabled={busy} onClick={() => download(source)}>Tải chứng từ đã ký</Button>
      </td>
      <td>
        {source.locked && <small>Kỳ đã khóa</small>}
        {source.outputId && <Link to={ROUTES.outputDetail(source.outputId)}>Xem dòng OUT</Link>}
        {action(source)}
      </td>
    </tr>)}</tbody>
  </table></div>;
}
