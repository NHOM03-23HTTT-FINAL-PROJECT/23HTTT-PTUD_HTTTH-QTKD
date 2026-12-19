import { useId, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { notifyApprovalsChanged } from '@/features/contracts/api/approvalEvents';
import { outputsApi } from '../api/outputsApi';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { PeriodChecksSummary } from '../components/PeriodChecksSummary';
import { PeriodBadge } from '../components/OutputStatus';
import { OutputTable } from '../components/OutputTable';
import { S3Card, UnlockLines, paymentStatus } from '../components/OutputUnlockParts';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { PeriodDetail } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputDate } from '../utils/outputFormat';

export function OutputPeriodPage() {
  const id = useParams().id ?? '';
  return <OutputPeriodRecord id={id} />;
}

export function OutputPeriodRecord({ id, embedded = false }: { id: string; embedded?: boolean }) {
  const query = useOutputRequest((signal) => outputsApi.period(id, signal), id);
  return <div className="out-page">
    <RequestState {...query} />
    {!query.pending && !query.error && query.result && <PeriodWorkspace key={id} initial={query.result} reload={query.retry} embedded={embedded} />}
  </div>;
}

function PeriodWorkspace({ initial, reload, embedded }: { initial: PeriodDetail; reload: () => void; embedded: boolean }) {
  const { user } = useAuth();
  const { showToast } = useToast();
  const [data, setData] = useState(initial);
  const [action, setAction] = useState<'return' | 'lock'>();
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [selectedGroup, setSelectedGroup] = useState<number>();
  const blockersId = useId();
  const { period, lines, groups, blockers } = data;
  const hasMultipleGroups = groups.length > 1;
  const review = period.status === 'Confirmed';
  const manager = user?.permissions.has('outputs.lock');
  const canSubmit = user?.permissions.has('outputs.submit') && period.status === 'Draft';
  const canDecide = manager && review;
  const lockBlocked = blockers.length > 0;
  async function transition(next: 'submit' | 'return' | 'lock') {
    if (busy || (next !== 'return' && lockBlocked)) return;
    setBusy(true); setError('');
    try {
      setData(await outputsApi.transition(period, next, next === 'return' ? reason.trim() : undefined));
      setAction(undefined); setReason('');
      showToast({ title: next === 'lock' ? 'Đã khóa kỳ sản lượng' : next === 'return' ? 'Đã gửi yêu cầu hoàn thiện' : 'Đã chuyển kỳ để rà soát' });
      notifyApprovalsChanged();
    } catch (failure) { setError(outputError(failure)); setAction(undefined); }
    finally { setBusy(false); }
  }
  const group = hasMultipleGroups && selectedGroup !== undefined ? groups[selectedGroup] : undefined;
  const displayed = group ? lines.filter(line => line.serviceId === group.serviceId && line.areaId === group.areaId && line.unit === group.unit) : lines;
  if (!embedded && manager && period.status === 'Locked' && period.lockedRevision != null) return <LockedOutputPeriod detail={data} />;
  const relatedLinks = <>
    <ButtonLink to={ROUTES.outputHistory(period.id)} variant="secondary">Lịch sử điều chỉnh và phiên bản</ButtonLink>
    {manager && <ButtonLink to={`${ROUTES.outputUnlocks}?period=${period.id}`} variant="secondary">Đề nghị của kỳ</ButtonLink>}
  </>;
  return <>
    <OutputHeader embedded={embedded} title={period.status === 'Locked' ? 'Kỳ sản lượng đã khóa' : period.status === 'Adjusting' ? 'Kỳ đang mở khóa đặc biệt' : manager ? 'Kiểm tra trước khi khóa kỳ' : 'Chuẩn bị khóa kỳ'}
      trail="Kỳ sản lượng"
      actions={<>
        {!embedded && relatedLinks}
        {manager && data.activeUnlockId && <ButtonLink to={ROUTES.outputUnlock(data.activeUnlockId)}>Xem đề nghị và khóa lại</ButtonLink>}
        {canSubmit && <Button disabled={busy || lockBlocked} aria-describedby={lockBlocked ? blockersId : undefined}
          onClick={() => transition('submit')}>Hoàn tất và chuyển xem xét</Button>}
        {canDecide && <><Button variant="secondary" disabled={busy} onClick={() => setAction('return')}>Yêu cầu hoàn thiện</Button>
          <Button disabled={busy || lockBlocked} aria-describedby={lockBlocked ? blockersId : undefined}
            onClick={() => setAction('lock')}>Xác nhận khóa kỳ</Button></>}
      </>} />
    {error && <Notice tone="danger">{error} <Button variant="secondary" onClick={reload}>Tải lại</Button></Notice>}
    {period.status === 'Adjusting' && <Notice tone="warning">
      Kỳ đang điều chỉnh. Số liệu đang xử lý chưa chốt để thanh toán. {period.lockedRevision != null && `Bản đã chốt gần nhất là v${period.lockedRevision}.`}
    </Notice>}
    {!embedded && <Panel title="Khách hàng, hợp đồng và kỳ"><Facts values={[
      ['Khách hàng', period.customer], ['Hợp đồng', period.contractCode], ['Kỳ ghi nhận', formatPeriod(period.billingPeriod)],
      ['Tình trạng kỳ', <PeriodBadge status={period.status} />],
    ]} /></Panel>}
    {period.status === 'Locked' && <Panel title="Thông tin chốt kỳ"><Facts values={[
      ['Phiên bản chốt', period.lockedRevision ?? 'Kỳ cũ'], ['Người khóa', period.lockedBy], ['Thời điểm khóa', outputDate(period.lockedAt)],
    ]} /></Panel>}
    {data.snapshotVersionId && <Notice tone="info">
      Đang xem bản đã chốt v{period.lockedRevision}. Kỳ đang điều chỉnh; bản này chỉ dùng để tra cứu và đối chiếu.
    </Notice>}
    <PeriodChecksSummary
      detail={data}
      blockersId={blockersId}
      canViewSources={user?.permissions.has('outputs.create')}
      canReconcileArea={user?.permissions.has('outputs.adjust') && user.permissions.has('outputs.create')}
      onSelectGroup={setSelectedGroup}
    />
    <Panel title="Đối chiếu bản ghi, nguồn và điều chỉnh">
      {group && <Button variant="secondary" onClick={() => setSelectedGroup(undefined)}>Xem tất cả nhóm</Button>}
      {displayed.length ? <OutputTable lines={displayed} showAdjustment
        lineLink={data.snapshotVersionId ? line => ROUTES.outputHistory(period.id, line.id, data.snapshotVersionId!) : undefined} /> : <p>Chưa có bản ghi.</p>}
    </Panel>
    {embedded && <div className="out-actions">{relatedLinks}</div>}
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
