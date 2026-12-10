import { Link } from 'react-router-dom';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { OutputLine } from '../types/output';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';
import { LineBadge, PeriodBadge } from './OutputStatus';

export function OutputTable({ lines, showAdjustment = false, lookup = false, lineLink }: {
  lines: OutputLine[]; showAdjustment?: boolean; lookup?: boolean; lineLink?: (line: OutputLine) => string;
}) {
  if (lookup) return <div className="out-table-wrap"><table className="out-table out-table--lookup">
    <thead><tr><th>Mã / Phát sinh</th><th>Hợp đồng / Khách hàng</th><th>Dịch vụ / Khu vực</th><th>Sản lượng</th><th>Nguồn</th><th>Xác nhận / Khóa kỳ</th><th>Thao tác</th></tr></thead>
    <tbody>{lines.map(line => <tr key={line.id}>
      <td><span className="out-record-code" title={line.code ?? undefined}>{line.code ?? 'Dữ liệu cũ'}</span><small>{outputDate(line.performedAt)}</small></td>
      <td>{line.contractCode}<small>{line.customer}</small></td>
      <td>{line.service}<small>{[line.areaCode, line.areaName].filter(Boolean).join(' · ') || '—'}</small></td>
      <td><strong>{outputQuantity(line.quantity, line.unit)}</strong></td>
      <td>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : '—'}<small>{line.files.at(-1)?.name ?? line.sourceKey}</small></td>
      <td><div className="out-table-badges"><LineBadge status={line.status} />{line.periodStatus === 'Adjusting'
        ? <PeriodBadge status={line.periodStatus} />
        : <StatusBadge label={line.periodStatus === 'Locked' ? 'Đã khóa' : 'Chưa khóa'} tone={line.periodStatus === 'Locked' ? 'neutral' : 'info'} />}</div></td>
      <td><Link to={lineLink?.(line) ?? ROUTES.outputDetail(line.id)} aria-label={`Xem chi tiết ${line.code ?? 'bản ghi'}`}>Xem chi tiết</Link></td>
    </tr>)}</tbody>
  </table></div>;
  return <div className="out-table-wrap"><table className="out-table">
    <thead><tr><th>Mã bản ghi / Kỳ</th><th>Dịch vụ / Khu vực</th><th>Số lượng</th><th>Ngày phát sinh</th><th>Nguồn</th>{showAdjustment && <th>Điều chỉnh</th>}<th>Xác nhận</th><th>Kỳ</th><th>Thao tác</th></tr></thead>
    <tbody>{lines.map(line => <tr key={line.id}>
      <td>{line.code ?? 'Dữ liệu cũ'}<small>{formatPeriod(line.billingPeriod)}</small></td>
      <td>{line.service}<small>{line.areaName ?? '—'}</small></td>
      <td><strong>{outputQuantity(line.quantity, line.unit)}</strong></td>
      <td>{outputDate(line.performedAt)}</td>
      <td>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : '—'}<small>{line.sourceKey}</small></td>
      {showAdjustment && <td>{line.adjustments[0] ? <AdjustmentSummary change={line.adjustments[0]} /> : '—'}</td>}
      <td><LineBadge status={line.status} /></td>
      <td><PeriodBadge status={line.periodStatus} /></td>
      <td><Link to={lineLink?.(line) ?? ROUTES.outputDetail(line.id)} aria-label={`Xem ${line.code ?? 'bản ghi'}`}>Xem</Link></td>
    </tr>)}</tbody>
  </table></div>;
}

export function AdjustmentSummary({ change }: { change: OutputLine['adjustments'][number] }) {
  return <>{outputQuantity(change.previousQuantity, change.previousUnit)} → {outputQuantity(change.quantity, change.unit)}
    <small>v{change.version} · {change.changedBy}</small></>;
}
