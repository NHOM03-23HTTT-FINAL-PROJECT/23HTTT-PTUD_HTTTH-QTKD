import { Link } from 'react-router-dom';
import { ROUTES } from '@/constants/routes';
import type { OutputLine } from '../types/output';
import { outputMessage } from '../utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';
import { LineBadge, PeriodBadge } from './OutputStatus';

export function OutputTable({ lines, showAdjustment = false }: { lines: OutputLine[]; showAdjustment?: boolean }) {
  return <div className="out-table-wrap"><table className="out-table">
    <thead><tr><th>Mã bản ghi / Kỳ</th><th>Dịch vụ / Khu vực</th><th>Số lượng</th><th>Ngày phát sinh</th><th>Nguồn</th>{showAdjustment && <th>Điều chỉnh</th>}<th>Xác nhận</th><th>Kỳ</th><th>Thao tác</th></tr></thead>
    <tbody>{lines.map(line => <tr key={line.id}>
      <td>{line.code ?? 'Dữ liệu cũ'}<small>{formatPeriod(line.billingPeriod)}</small></td>
      <td>{line.service}<small>{line.areaName ?? '—'}</small></td>
      <td><strong>{outputQuantity(line.quantity, line.unit)}</strong></td>
      <td>{outputDate(line.performedAt)}</td>
      <td>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : '—'}<small>{line.sourceKey}</small></td>
      {showAdjustment && <td>{line.adjustments[0] ? <AdjustmentSummary change={line.adjustments[0]} /> : '—'}</td>}
      <td><LineBadge status={line.status} />{line.exceptionCode && <small>{outputMessage(line.exceptionCode)}</small>}</td>
      <td><PeriodBadge status={line.periodStatus} /></td>
      <td><Link to={ROUTES.outputDetail(line.id)} aria-label={`Xem ${line.code ?? 'bản ghi'}`}>Xem</Link></td>
    </tr>)}</tbody>
  </table></div>;
}

export function AdjustmentSummary({ change }: { change: OutputLine['adjustments'][number] }) {
  return <>{outputQuantity(change.previousQuantity, change.previousUnit)} → {outputQuantity(change.quantity, change.unit)}
    <small>v{change.version} · {change.changedBy}</small></>;
}
