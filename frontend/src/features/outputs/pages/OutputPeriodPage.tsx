import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { PeriodBadge } from '../components/OutputStatus';
import { OutputTable } from '../components/OutputTable';
import { LockBlockers, paymentStatus, S3Card, UnlockLines } from '../components/OutputUnlockParts';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { PeriodDetail } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function OutputPeriodPage() {
  const id = useParams().id ?? '';
  const query = useOutputRequest(() => outputsApi.period(id), id);
  return <div className="out-page">
    <RequestState {...query} />
    {!query.pending && !query.error && query.result && <PeriodWorkspace key={id} initial={query.result} reload={query.retry} />}
  </div>;
}

function PeriodWorkspace({ initial, reload }: { initial: PeriodDetail; reload: () => void }) {
  const { user } = useAuth();
  const [data, setData] = useState(initial);
  const [action, setAction] = useState<'return' | 'lock'>();
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [selectedGroup, setSelectedGroup] = useState<number>();
  const { period, lines, groups, blockers, warnings } = data;
  const blockerIds = new Set(blockers);
  const blockedLines = lines.filter(line => blockerIds.has(line.id));
  const unreceivedSourceCount = blockers.length - blockedLines.length;
  const hasMultipleGroups = groups.length > 1;
  const review = period.status === 'Confirmed';
  const manager = user?.permissions.has('outputs.lock');
  const canSubmit = user?.permissions.has('outputs.submit') && period.status === 'Draft';
  const canDecide = manager && review;
  async function transition(next: 'submit' | 'return' | 'lock') {
    setBusy(true); setError('');
    try {
      setData(await outputsApi.transition(period, next, next === 'return' ? reason.trim() : undefined));
      setAction(undefined); setReason('');
    } catch (failure) { setError(outputError(failure)); setAction(undefined); }
    finally { setBusy(false); }
  }
  const group = hasMultipleGroups && selectedGroup !== undefined ? groups[selectedGroup] : undefined;
  const displayed = group ? lines.filter(line => line.serviceId === group.serviceId && line.areaId === group.areaId && line.unit === group.unit) : lines;
  if (manager && period.status === 'Locked' && period.lockedRevision != null) return <LockedOutputPeriod detail={data} />;
  return <>
    <OutputHeader title={period.status === 'Locked' ? 'Kỳ sản lượng đã khóa' : period.status === 'Adjusting' ? 'Kỳ đang mở khóa đặc biệt' : manager ? 'Xem xét khóa kỳ' : 'Chuẩn bị khóa kỳ'}
      trail="Kỳ sản lượng" subtitle={`${period.contractCode} · Kỳ ${formatPeriod(period.billingPeriod)}`}
      actions={<><ButtonLink to={manager ? ROUTES.outputReviewQueue : ROUTES.outputPeriods} variant="secondary">Về danh sách</ButtonLink>
        <ButtonLink to={ROUTES.outputHistory(period.id)} variant="secondary">Lịch sử điều chỉnh và phiên bản</ButtonLink>
        {manager && period.status === 'Locked' && period.lockedRevision != null &&
          <ButtonLink to={ROUTES.outputUnlockForm(period.id)}>Lập đề nghị mở khóa</ButtonLink>}
        {manager && data.activeUnlockId && <ButtonLink to={ROUTES.outputUnlock(data.activeUnlockId)}>Xem đề nghị và khóa lại</ButtonLink>}
        {manager && <ButtonLink to={`${ROUTES.outputUnlocks}?period=${period.id}`} variant="secondary">Đề nghị của kỳ</ButtonLink>}
        {canSubmit && <Button disabled={busy || blockers.length > 0} onClick={() => transition('submit')}>Hoàn tất và chuyển xem xét</Button>}
        {canDecide && <><Button variant="secondary" onClick={() => setAction('return')}>Yêu cầu hoàn thiện</Button>
          <Button disabled={blockers.length > 0} onClick={() => setAction('lock')}>Xác nhận khóa kỳ</Button></>}
      </>} />
    {error && <Notice tone="danger">{error} <Button variant="secondary" onClick={reload}>Tải lại</Button></Notice>}
    {period.status === 'Adjusting' && <Notice tone="warning">
      Kỳ đang điều chỉnh. Số liệu đang xử lý chưa chốt để thanh toán. {period.lockedRevision != null && `Bản đã chốt gần nhất là v${period.lockedRevision}.`}
    </Notice>}
    <Panel title="Khách hàng, hợp đồng và kỳ"><Facts values={[
      ['Khách hàng', period.customer], ['Hợp đồng', period.contractCode], ['Kỳ ghi nhận', formatPeriod(period.billingPeriod)],
      ['Tình trạng kỳ', <PeriodBadge status={period.status} />],
      ...(period.status === 'Locked' ? [
        ['Phiên bản chốt', period.lockedRevision ?? 'Kỳ cũ'], ['Người khóa', period.lockedBy], ['Thời điểm khóa', outputDate(period.lockedAt)],
      ] as [string, string | number | null][] : []),
    ]} /></Panel>
    {period.returnReason && <Notice tone="warning">Yêu cầu hoàn thiện: {period.returnReason}</Notice>}
    {warnings.length > 0 && <Notice tone="warning"><strong>Thiếu bảng giá Effective</strong><p>{warnings.join(', ')}. Sản lượng hợp lệ vẫn có thể được khóa.</p></Notice>}
    {unreceivedSourceCount > 0 && period.status !== 'Locked' && <Notice tone="danger">
      Còn {unreceivedSourceCount} nguồn ARE chờ tiếp nhận trước khi trình hoặc khóa kỳ.
      {user?.permissions.has('outputs.create') && <> <Link to={ROUTES.outputSources}>Xem nguồn bàn giao</Link></>}
    </Notice>}
    {Boolean(data.blockerDetails?.length) && period.status !== 'Locked' && <LockBlockers blockers={data.blockerDetails ?? []} lines={lines} />}
    {blockedLines.length > 0 && !data.blockerDetails?.length && period.status !== 'Locked' && <Notice tone="danger">
      Còn {blockedLines.length} dòng chưa đủ điều kiện khóa kỳ.
      <ul>{blockedLines.map(line => {
        const waitingForArea = line.areaSourceId && line.status === 'Confirmed' && line.files.length > 0;
        return <li key={line.id}>
          <Link to={ROUTES.outputDetail(line.id)}>{line.code ?? line.service}</Link>
          {' · '}{waitingForArea ? 'Chờ tiếp nhận bản xác nhận lại từ khu vực' : line.status === 'Confirmed' ? 'Thiếu chứng từ' : 'Chưa xác nhận'}
          {waitingForArea && user?.permissions.has('outputs.adjust') && user.permissions.has('outputs.create') &&
            <> · <Link to={`${ROUTES.outputSources}?source=${line.areaSourceId}`}>Xem phiên bản đã bàn giao</Link></>}
        </li>;
      })}</ul>
    </Notice>}
    {data.snapshotVersionId && <Notice tone="info">
      Đang xem bản đã chốt v{period.lockedRevision}. Kỳ đang điều chỉnh; bản này chỉ dùng để tra cứu và đối chiếu.
    </Notice>}
    <Panel title={data.snapshotVersionId ? 'Sản lượng trong bản đã chốt' : 'Sản lượng đủ điều kiện khóa'}>
      {groups.length ? <div className="out-table-wrap"><table className="out-table">
        <thead><tr><th>Loại dịch vụ</th><th>Khu vực</th><th>Số bản ghi</th><th>Số lượng</th><th>Đơn vị tính</th>{hasMultipleGroups && <th>Thao tác</th>}</tr></thead>
        <tbody>{groups.map((item, index) => <tr key={`${item.serviceId}:${item.areaId}:${item.areaName}:${item.unit}`}>
          <td>{item.service}</td><td>{item.areaName ?? '—'}</td><td>{item.count}</td><td>{outputQuantity(item.quantity, null)}</td><td>{item.unit}</td>
          {hasMultipleGroups && <td><Button variant="ghost" onClick={() => setSelectedGroup(index)}>Xem chi tiết</Button></td>}
        </tr>)}</tbody>
      </table></div> : <p>Chưa có dòng đủ dữ liệu để tổng hợp.</p>}
    </Panel>
    <Panel title="Đối chiếu bản ghi, nguồn và điều chỉnh">
      {group && <Button variant="secondary" onClick={() => setSelectedGroup(undefined)}>Xem tất cả nhóm</Button>}
      {displayed.length ? <OutputTable lines={displayed} showAdjustment
        lineLink={data.snapshotVersionId ? line => ROUTES.outputHistory(period.id, line.id, data.snapshotVersionId!) : undefined} /> : <p>Chưa có bản ghi.</p>}
    </Panel>
    {action && <Dialog title={action === 'lock' ? 'Xác nhận khóa kỳ' : 'Yêu cầu hoàn thiện'} onClose={() => { if (!busy) setAction(undefined); }}
      initialFocus="first" actions={<><Button variant="secondary" disabled={busy} onClick={() => setAction(undefined)}>Quay lại</Button>
        <Button disabled={busy || (action === 'return' && !reason.trim())} onClick={() => transition(action)}>{action === 'lock' ? 'Xác nhận khóa' : 'Gửi yêu cầu'}</Button></>}>
      {action === 'lock' ? <p>Chốt phiên bản đang xem cho toàn bộ hợp đồng {period.contractCode} trong kỳ {formatPeriod(period.billingPeriod)}.</p>
        : <label className="out-dialog-field">Lý do yêu cầu hoàn thiện<textarea rows={4} maxLength={1000} value={reason} onChange={event => setReason(event.target.value)} /></label>}
    </Dialog>}
  </>;
}

function LockedOutputPeriod({ detail }: { detail: PeriodDetail }) {
  const { period, lines } = detail;
  const [selected, setSelected] = useState<string[]>([]);
  const references = useOutputRequest(async () => {
    const [snapshot, requests] = await Promise.all([
      outputsApi.unlockPreview(period.id), outputsApi.unlockRequests(period.id),
    ]);
    const impact = snapshot.lines.length ? await outputsApi.unlockImpact(period.id, snapshot.baseVersion.id, snapshot.lines.map(line => line.id)) : undefined;
    return { impact, requests };
  }, `${period.id}:${period.lockedRevision}`);
  const requests = references.result?.requests.filter(request => ['Pending', 'Approved', 'Adjusting'].includes(request.status));
  const query = new URLSearchParams();
  selected.forEach(line => query.append('line', line));
  const periodLabel = `${period.contractCode} · Kỳ ${formatPeriod(period.billingPeriod)}`;
  return <div className="out-page out-s3">
    <OutputHeader title={periodLabel} trail={`Kỳ sản lượng / ${periodLabel}`}
      subtitle={`${period.customer} · khóa bởi ${period.lockedBy ?? '—'} lúc ${outputDate(period.lockedAt)}`}
      badge={<StatusBadge tone="success" label={`Đã khóa · phiên bản ${period.lockedRevision}`} />}
      actions={<><ButtonLink to={ROUTES.outputHistory(period.id)} variant="secondary">Lịch sử điều chỉnh và phiên bản</ButtonLink>
        <ButtonLink to={`${ROUTES.outputUnlockForm(period.id)}${query.size ? `?${query}` : ''}`}>Lập đề nghị mở khóa</ButtonLink></>} />
    <S3Card title={`Phiên bản đã khóa v${period.lockedRevision} · ${lines.length} dòng sản lượng`} subtitle="Chọn các bản ghi cần sửa">
      <UnlockLines lines={lines} choices={{ selected, toggle: id =>
        setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]) }} />
    </S3Card>
    <S3Card title="Thông tin chốt kỳ" body>
      <div className="out-s3-facts-four"><Facts values={[
        ['Phiên bản hiện hành', `v${period.lockedRevision} · chốt ${outputDate(period.lockedAt)}`], ['Người khóa', period.lockedBy],
        ['Bảng thanh toán dùng dữ liệu', references.result?.impact?.payments.map(payment => `${payment.id} (${paymentStatus(payment.status)})`).join(', ')
          || (references.result ? 'Chưa có bảng thanh toán' : '—')],
        ['Đề nghị đang xử lý', requests?.length ? <Link to={`${ROUTES.outputUnlocks}?period=${period.id}`}>{requests.length} đề nghị</Link>
          : requests ? 'Không có' : '—'],
      ]} /></div>
      {references.error && <RequestState error={references.error} retry={references.retry} />}
    </S3Card>
  </div>;
}
