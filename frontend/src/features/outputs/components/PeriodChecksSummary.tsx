import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import type { PeriodDetail } from '../types/output';
import { outputQuantity } from '../utils/outputFormat';
import { Notice, Panel } from './OutputLayout';
import { LockBlockers } from './OutputUnlockParts';

type Props = {
  detail: PeriodDetail;
  canViewSources?: boolean;
  canReconcileArea?: boolean;
  onSelectGroup?: (index: number) => void;
  compact?: boolean;
  blockersId?: string;
};

export function PeriodChecksSummary({ detail, canViewSources, canReconcileArea, onSelectGroup, compact, blockersId }: Props) {
  const { period, lines, groups, blockers, warnings } = detail;
  const blockerIds = new Set(blockers);
  const blockedLines = lines.filter(line => blockerIds.has(line.id));
  const unreceivedSourceCount = blockers.length - blockedLines.length;
  const blockerDetails = detail.blockerDetails ?? [];
  const hasMultipleGroups = Boolean(onSelectGroup) && groups.length > 1;
  const summaryTable = groups.length ? (
    <div className="out-table-wrap">
      <table className="out-table">
        <thead>
          <tr>
            <th>Loại dịch vụ</th>
            <th>Khu vực</th>
            <th>Số bản ghi</th>
            <th>Số lượng</th>
            <th>Đơn vị tính</th>
            {hasMultipleGroups && <th>Thao tác</th>}
          </tr>
        </thead>
        <tbody>
          {groups.map((item, index) => (
            <tr key={`${item.serviceId}:${item.areaId}:${item.areaName}:${item.unit}`}>
              <td>{item.service}</td>
              <td>{item.areaName ?? '—'}</td>
              <td>{item.count}</td>
              <td>{outputQuantity(item.quantity, null)}</td>
              <td>{item.unit}</td>
              {hasMultipleGroups && (
                <td>
                  <Button variant="ghost" onClick={() => onSelectGroup!(index)}>Xem chi tiết</Button>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  ) : <p>Chưa có dòng đủ dữ liệu để tổng hợp.</p>;

  return (
    <>
      {period.status !== 'Locked' && (blockers.length > 0 || blockerDetails.length > 0) && (
        <div className="out-stack" id={blockersId}>
          {unreceivedSourceCount > 0 && (
            <Notice tone="danger">
              Còn {unreceivedSourceCount} nguồn ARE chờ tiếp nhận trước khi trình hoặc khóa kỳ.
              {canViewSources && <> <Link to={ROUTES.outputSources}>Xem nguồn bàn giao</Link></>}
            </Notice>
          )}
          <LockBlockers blockers={blockerDetails} lines={lines} />
          {blockedLines.length > 0 && !blockerDetails.length && (
            <Notice tone="danger">
              Còn {blockedLines.length} dòng chưa đủ điều kiện khóa kỳ.
              <ul className="out-lock-issues">
                {blockedLines.map(line => {
                  const waitingForArea = line.areaSourceId && line.status === 'Confirmed' && line.files.length > 0;
                  return (
                    <li key={line.id}>
                      <Link to={ROUTES.outputDetail(line.id)}>{line.code ?? line.service}</Link>
                      {' · '}{waitingForArea ? 'Chờ tiếp nhận bản xác nhận lại từ khu vực' : line.status === 'Confirmed' ? 'Thiếu chứng từ' : 'Chưa xác nhận'}
                      {waitingForArea && canReconcileArea && (
                        <> · <Link to={`${ROUTES.outputSources}?source=${line.areaSourceId}`}>Xem phiên bản đã bàn giao</Link></>
                      )}
                    </li>
                  );
                })}
              </ul>
            </Notice>
          )}
        </div>
      )}
      {period.returnReason && <Notice tone="warning">Yêu cầu hoàn thiện: {period.returnReason}</Notice>}
      {warnings.length > 0 && (
        <Notice tone="warning">
          <strong>Thiếu bảng giá Effective</strong>
          <p>{warnings.join(', ')}. Sản lượng hợp lệ vẫn có thể được khóa.</p>
        </Notice>
      )}
      {lines.length === 0 && period.status === 'Draft' && (
        <Notice tone="warning">
          Kỳ này chưa phát sinh sản lượng. Vui lòng ghi nhận sản lượng trước khi gửi yêu cầu khóa kỳ.{' '}
          <Link to={ROUTES.outputCreate}>Ghi nhận sản lượng</Link>
        </Notice>
      )}
      {compact ? (
        <div className="out-dialog-summary">
          <h4>Tổng hợp sản lượng</h4>
          {summaryTable}
        </div>
      ) : (
        <Panel title={detail.snapshotVersionId ? 'Sản lượng trong bản đã chốt' : 'Sản lượng đủ điều kiện khóa'}>
          {summaryTable}
        </Panel>
      )}
    </>
  );
}
