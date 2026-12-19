import type { TableSort } from '@/components/data-table/DataTable';
import { openPrimaryRowLink } from '@/components/data-table/rowNavigation';
import { Icon } from '@/components/icon/Icon';
import { Link } from 'react-router-dom';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { OutputLine } from '../types/output';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';
import { LineBadge, PeriodBadge } from './OutputStatus';

export function OutputTable({ lines, showAdjustment = false, lookup = false, compactLocked = false, lineLink, sort, onSort }: {
  sort?: TableSort; onSort?: (next: TableSort) => void;
  lines: OutputLine[]; showAdjustment?: boolean; lookup?: boolean; compactLocked?: boolean; lineLink?: (line: OutputLine) => string;
}) {
  function header(key: string, label: string, className?: string) {
    return <th className={className} aria-sort={sort?.key === key ? sort.descending ? "descending" : "ascending" : undefined}>
      {onSort ? <button type="button" className="data-table__sort" onClick={() => onSort({ key, descending: sort?.key === key && !sort.descending })}>
        {label}<Icon name="chevron" size={14} className={sort?.key === key && !sort.descending ? "data-table__sort--ascending" : undefined} />
      </button> : label}
    </th>;
  }
  if (compactLocked) return <div className="out-table-wrap"><table className="out-table out-table--locked">
    <thead><tr>{header('code', 'Mã sản lượng')}{header('contract', 'Hợp đồng')}{header('customer', 'Khách hàng')}
      {header('service', 'Dịch vụ')}{header('area', 'Khu vực')}{header('quantity', 'Sản lượng')}<th>Chứng từ</th></tr></thead>
    <tbody>{lines.map(line => {
      const detail = lineLink?.(line) ?? ROUTES.outputDetail(line.id);
      return <tr key={line.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
        <td><Link to={detail}>{line.code ?? 'Dữ liệu cũ'}</Link></td>
        <td title={line.contractCode}>{line.contractCode}</td>
        <td title={line.customer}>{line.customer}</td>
        <td title={line.service}>{line.service}</td>
        <td title={line.areaName ?? undefined}>{line.areaName ?? '—'}</td>
        <td>{outputQuantity(line.quantity, line.unit)}</td>
        <td>{line.files.length ? <Link to={detail + '#chung-tu'} title={line.files.map(file => file.name).join('\n')}>
          {line.files.length} tệp
        </Link> : '—'}</td>
      </tr>;
    })}</tbody>
  </table></div>;
  if (lookup) return <div className="out-table-wrap"><table className="out-table out-table--lookup">
    <thead><tr>{header("code", "Mã sản lượng")}{header("contract", "Hợp đồng")}{header("customer", "Khách hàng")}
      {header("service", "Dịch vụ")}{header("area", "Khu vực")}{header("quantity", "Sản lượng", "out-number")}{header("source", "Nguồn")}
      {header("date", "Phát sinh")}{header("status", "Xác nhận")}{header("lock", "Khóa kỳ")}</tr></thead>
    <tbody>{lines.map(line => <tr key={line.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
      <td><Link className="out-record-code" to={lineLink?.(line) ?? ROUTES.outputDetail(line.id)}>{line.code ?? "Dữ liệu cũ"}</Link></td>
      <td className="out-contract-code">{line.contractCode}</td><td>{line.customer}</td>
      <td>{line.service}</td><td>{line.areaName ?? "—"}</td>
      <td className="out-number"><strong>{outputQuantity(line.quantity, line.unit)}</strong></td>
      <td>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : '—'}<small>{line.files.at(-1)?.name ?? line.sourceKey}</small></td>
      <td>{outputDate(line.performedAt)}</td><td><LineBadge status={line.status} /></td><td>{line.periodStatus === 'Adjusting'
        ? <PeriodBadge status={line.periodStatus} />
        : <StatusBadge label={line.periodStatus === 'Locked' ? 'Đã khóa' : 'Chưa khóa'} tone={line.periodStatus === 'Locked' ? 'neutral' : 'info'} />}</td>
    </tr>)}</tbody>
  </table></div>;
  return <div className="out-table-wrap"><table className="out-table">
    <thead><tr><th>Mã bản ghi</th><th>Dịch vụ / Khu vực</th><th className="out-number">Số lượng</th><th>Ngày phát sinh</th><th>Nguồn</th>{showAdjustment && <th>Điều chỉnh</th>}<th>Xác nhận</th><th>Trạng thái kỳ</th></tr></thead>
    <tbody>{lines.map(line => <tr key={line.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
      <td><Link className="out-record-code" to={lineLink?.(line) ?? ROUTES.outputDetail(line.id)}>{line.code ?? 'Dữ liệu cũ'}</Link><small>{formatPeriod(line.billingPeriod)}</small></td>
      <td>{line.service}<small>{line.areaName ?? '—'}</small></td>
      <td className="out-number"><strong>{outputQuantity(line.quantity, line.unit)}</strong></td>
      <td>{outputDate(line.performedAt)}</td>
      <td>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : '—'}<small>{line.sourceKey}</small></td>
      {showAdjustment && <td>{line.adjustments[0] ? <AdjustmentSummary change={line.adjustments[0]} /> : '—'}</td>}
      <td><LineBadge status={line.status} /></td>
      <td><PeriodBadge status={line.periodStatus} /></td>
    </tr>)}</tbody>
  </table></div>;
}

export function AdjustmentSummary({ change }: { change: OutputLine['adjustments'][number] }) {
  return <>{outputQuantity(change.previousQuantity, change.previousUnit)} → {outputQuantity(change.quantity, change.unit)}
    <small>v{change.version} · {change.changedBy}</small></>;
}
