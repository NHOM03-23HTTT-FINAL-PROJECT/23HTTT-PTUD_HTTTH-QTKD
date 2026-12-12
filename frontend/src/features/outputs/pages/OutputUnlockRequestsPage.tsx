import { ApprovalProgressCard } from '@/components/feedback/ApprovalProgressCard';
import { useEffect, useState, type ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { outputsApi } from '../api/outputsApi';
import { Facts, OutputHeader, RequestState } from '../components/OutputLayout';
import { DownloadOutputFile, LockBlockers, OutputActionError, PaymentReferences, paymentStatus, S3Card, ScopedRows, UnlockBadge, UnlockLines, VersionTable } from '../components/OutputUnlockParts';
import { OutputUnlockQueueTable } from '../components/OutputUnlockQueueCard';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { LockedVersion, RelockPreview, UnlockDetail, UnlockSummary } from '../types/unlock';
import type { OutputLine } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';
import { inUnlockTab, unlockQueueTabs as queueTabs } from '../utils/outputUnlockView';

export function OutputUnlockRequestsPage() {
  const [params, setParams] = useSearchParams();
  const period = params.get('period') ?? '';
  const code = params.get('code')?.trim() ?? '';
  const [tab, setTab] = useState<typeof queueTabs[number][0]>('pending');
  const [needsReview, setNeedsReview] = useState(false);
  const query = useOutputRequest(signal => outputsApi.unlockRequests(period, code, undefined, signal), `${period}:${code}`);
  const requests = code ? query.result : query.result?.filter(r => inUnlockTab(r, tab) &&
    (tab !== 'all' || !needsReview || r.status === 'Stale'));
  function find(value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set('code', value);
    else next.delete('code');
    if (next.toString() === params.toString()) query.retry();
    else setParams(next);
  }
  return <div className="out-page out-s3">
    <OutputHeader title="Đề nghị mở khóa kỳ sản lượng" trail="Đề nghị mở khóa"
      subtitle="Đề nghị do Trưởng phòng Khai thác trình · chỉ quyết định trong thẩm quyền"
      actions={period && <ButtonLink variant="secondary" to={ROUTES.outputPeriod(period)}>Về chi tiết kỳ</ButtonLink>} />
    <S3Card title="Tra cứu đề nghị" body>
      <form key={code} className="out-s3-code-search" onSubmit={event => {
        event.preventDefault();
        find(String(new FormData(event.currentTarget).get('code') ?? '').trim());
      }}>
        <InputField label="Mã đề nghị" name="code" defaultValue={code} maxLength={40} />
        {code && <Button type="button" variant="secondary" onClick={() => find('')}>Xóa bộ lọc</Button>}
        <Button type="submit">Tra cứu</Button>
      </form>
    </S3Card>
    <RequestState {...query} />
    {requests && <>
      {!code && <div className="out-s3-tabs" role="tablist" aria-label="Trạng thái đề nghị">
        {queueTabs.map(([key, label], index) => <button key={key} type="button" role="tab" className="out-s3-tab"
          id={`unlock-tab-${key}`} aria-controls="unlock-tab-panel" aria-selected={key === tab} tabIndex={key === tab ? 0 : -1}
          onClick={() => setTab(key)} onKeyDown={event => {
            if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
            event.preventDefault();
            const next = queueTabs[(index + (event.key === 'ArrowLeft' ? queueTabs.length - 1 : 1)) % queueTabs.length][0];
            setTab(next);
            document.getElementById(`unlock-tab-${next}`)?.focus();
          }}>
          {label}<span>{query.result?.filter(request => inUnlockTab(request, key)).length ?? 0}</span>
        </button>)}
      </div>}
      {!code && tab === 'all' && <label className="out-s3-review-filter">
        <input type="checkbox" checked={needsReview} onChange={event => setNeedsReview(event.target.checked)} /> Chỉ hiện hồ sơ cần rà soát
      </label>}
      <div role={code ? undefined : 'tabpanel'} id="unlock-tab-panel" aria-labelledby={code ? undefined : `unlock-tab-${tab}`}>
        <S3Card title={code ? `Kết quả tra cứu · ${requests.length} đề nghị` : tab === 'all'
          ? `${requests.length} đề nghị${needsReview ? ' cần rà soát' : ''}`
          : `${requests.length} đề nghị ${queueTabs.find(([key]) => key === tab)?.[1].toLowerCase()}`}>
          {requests.length ? <OutputUnlockQueueTable requests={requests} />
            : <div className="out-s3-card__body"><p>Chưa có đề nghị phù hợp.</p></div>}
        </S3Card>
      </div>
    </>}
  </div>;
}

export function OutputUnlockDetailPage() {
  const id = useParams().id ?? '';
  const query = useOutputRequest(() => outputsApi.unlockDetail(id), id);
  const detail = query.result ?? query.previousResult;
  return <div className="out-page out-s3">
    <RequestState {...query} />
    {detail?.request.id === id && <UnlockWorkspace key={id} initial={detail} reload={query.retry} />}
  </div>;
}

function UnlockWorkspace({ initial, reload }: { initial: UnlockDetail; reload: () => void }) {
  const { user } = useAuth();
  const { showToast } = useToast();
  const [data, setData] = useState(initial);
  useEffect(() => setData(initial), [initial]);
  const [decision, setDecision] = useState<'approve' | 'reject' | 'open'>();
  const [note, setNote] = useState('');
  const [rejectReason, setRejectReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [recorded, setRecorded] = useState<'idle' | 'loading' | 'ready' | 'error'>('idle');
  const request = data.request;
  const manager = user?.permissions.has('outputs.lock');
  const canDecide = recorded === 'idle' && user?.permissions.has('outputs.unlock.decide') && request.status === 'Pending';
  const awaitingDecision = recorded === 'loading' || recorded === 'error';

  async function readRecordedDecision() {
    setRecorded('loading');
    try {
      const latest = await outputsApi.unlockDetail(request.id);
      if (!latest.request.decidedAt) { setRecorded('error'); return; }
      setData(latest);
      setRecorded('ready');
    } catch {
      setRecorded('error');
    }
  }

  async function confirm() {
    if (!decision || busy) return;
    setBusy(true); setError('');
    try {
      const result = decision === 'open' ? await outputsApi.openUnlock(request.id)
        : await outputsApi.decideUnlock(request.id, decision === 'approve', (decision === 'reject' ? rejectReason : note).trim());
      setData(result);
      if (decision !== 'open') showToast({
        appearance: 'output-decision',
        title: decision === 'approve' ? 'Đã chấp thuận đề nghị' : 'Đã lưu quyết định từ chối',
        description: 'Trưởng phòng Khai thác đã được thông báo.',
      });
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 409 && failure.code === 'OUTPUT_UNLOCK_ALREADY_DECIDED') {
        setDecision(undefined);
        await readRecordedDecision();
      } else {
        setError(outputError(failure));
        if (failure instanceof ApiError && failure.code === 'OUTPUT_UNLOCK_STALE') {
          try { setData(await outputsApi.unlockDetail(request.id)); } catch { /* Keep the current document and retry action visible. */ }
        }
      }
    } finally { setDecision(undefined); setBusy(false); }
  }

  if (manager && request.status === 'Adjusting') return <RelockWorkspace detail={data} reload={reload} />;
  if (manager && request.resultVersionId) return <RelockResult detail={data} />;
  const period = formatPeriod(request.period);
  const periodTitle = `${request.contract} · Kỳ ${period}`;
  const customer = data.lines[0]?.customer;
  const baseVersion = `v${data.baseVersion.revision} · ${outputDate(data.baseVersion.lockedAt)}`;
  const recordCodes = data.lines.map(line => line.code ?? line.id).join(', ');
  const submitted = `trình bởi ${request.submittedBy} lúc ${outputDate(request.submittedAt)}`;
  const pendingReceipt = manager && request.status === 'Pending';
  const opening = manager && request.status === 'Approved';
  const close = () => { if (!busy) setDecision(undefined); };
  const evidence = data.evidence.map(file => <DownloadOutputFile key={file.id} name={file.name}
    download={() => outputsApi.unlockEvidence(request.id, file)} onError={failure => setError(outputError(failure))} />);
  const summary: [string, ReactNode][] = [
    ['Phiên bản gốc', baseVersion], ['Bản ghi cần sửa', recordCodes],
    ['Phạm vi', data.scope], ['Bảng thanh toán bị ảnh hưởng', data.payments.map(p => `${p.id} (${paymentStatus(p.status)})`).join(', ') || 'Chưa có bảng thanh toán'],
  ];
  return <>
    <ApprovalProgressCard refresh={reload} rounds={[{
      id: request.id, label: 'Đề nghị ' + request.code, version: data.baseVersion.revision,
      by: request.submittedBy, at: request.submittedAt,
      badge: request.status === 'Rejected' ? { label: 'Từ chối', tone: 'danger' }
        : request.decidedAt ? { label: 'Hoàn thành', tone: 'success' }
        : request.status === 'Pending' ? { label: 'Đang xử lý', tone: 'warning' } : { label: request.status },
      steps: [{
        id: request.id, label: 'Ban Giám đốc',
        state: request.status === 'Rejected' ? 'stopped' : request.decidedAt ? 'done' : request.status === 'Pending' ? 'reviewing' : 'waiting',
        badge: request.status === 'Rejected' ? { label: 'Từ chối', tone: 'danger' }
          : request.decidedAt ? { label: 'Chấp thuận', tone: 'success' }
          : { label: request.status === 'Pending' ? 'Chờ xử lý' : 'Chưa có quyết định' },
        meta: request.decidedBy || undefined,
        time: request.decidedAt ? { value: request.decidedAt, label: outputDate(request.decidedAt) } : undefined,
        comment: request.decisionNote || undefined,
      }],
      snapshot: <Facts values={[
        ['Phiên bản đã khóa', baseVersion], ['Bản ghi xin điều chỉnh', recordCodes],
        ['Nội dung sai lệch', data.discrepancy], ['Căn cứ', data.basis],
        ['Chứng từ giải trình', evidence.length ? <span className="out-s3-evidence-links">{evidence}</span> : '—'],
        ['Phạm vi', data.scope], ['Lý do', data.reason],
      ]} />,
    }]} />
    <OutputHeader title={`Đề nghị mở khóa ${request.code}`} badge={!awaitingDecision && <UnlockBadge status={request.status} />}
      subtitle={opening ? [customer, `đề nghị ${request.code} đã được Ban Giám đốc chấp thuận`].filter(Boolean).join(' · ')
        : [periodTitle, customer, submitted].filter(Boolean).join(' · ')}
      trail={opening || pendingReceipt ? `Kỳ sản lượng / ${periodTitle}` : `Đề nghị mở khóa kỳ / ${request.code}`}
      actions={<>{manager ? <ButtonLink variant="secondary" to={ROUTES.outputPeriod(request.periodId)}>Về kỳ sản lượng</ButtonLink>
        : undefined}
        {opening && <Button onClick={() => setDecision('open')}>Thực hiện mở khóa</Button>}
      </>} />
    <OutputActionError message={error}><button type="button" onClick={reload}>Tải lại hồ sơ</button></OutputActionError>
    {recorded === 'loading' && <RequestState pending />}
    {recorded === 'error' && <Alert tone="danger" title="Đề nghị đã có quyết định · chưa tải được kết quả"
      action={<button type="button" onClick={() => void readRecordedDecision()}>Tải lại hồ sơ</button>}>
      Thử lại để xem quyết định đã ghi. Thao tác quyết định tạm thời bị khóa.
    </Alert>}
    {recorded === 'ready' && <Alert tone="info" title={`Đề nghị đã được ${request.decidedBy} ${request.status === 'Rejected' ? 'từ chối' : 'chấp thuận'} lúc ${outputDate(request.decidedAt)}`}>
      Quyết định của bạn không được ghi thêm.
    </Alert>}
    {recorded === 'idle' && request.status === 'Approved' && !opening && <Alert tone="success" title={`Đã chấp thuận đề nghị ${request.code}`}>
      Trưởng phòng Khai thác đã được thông báo để thực hiện mở khóa trong phạm vi được duyệt.
    </Alert>}
    {recorded === 'idle' && request.status === 'Rejected' && <Alert tone="warning" title="Đề nghị bị từ chối. Kỳ vẫn khóa.">
      Quyết định và lý do đã được ghi nhận.
    </Alert>}
    {request.status === 'Stale' && <Alert tone="warning" title="Phiên bản gốc đã thay đổi — cần rà soát"
      action={manager && <Link to={ROUTES.outputUnlockForm(request.periodId)}>Lập đề nghị mới</Link>}>
      {request.decidedAt ? 'Quyết định trước đây được giữ nguyên; đề nghị này không còn hiệu lực để mở khóa.' : 'Chưa có quyết định. Hồ sơ không còn nằm trong hàng chờ phê duyệt.'}
      {' '}Trưởng phòng rà soát và lập đề nghị mới theo phiên bản hiện hành nếu vẫn cần điều chỉnh.
    </Alert>}
    {pendingReceipt ? <>
      <Alert tone="success" title="Đã trình Ban Giám đốc">
        Mã đề nghị {request.code}. Kỳ {period} vẫn Đã khóa cho đến khi được chấp thuận và mở khóa.
      </Alert>
      <S3Card title="Hồ sơ đề nghị" body><Facts values={summary} /></S3Card>
    </> : opening ? <>
      <S3Card title="Bản ghi được phép điều chỉnh" subtitle={decisionSubtitle(request)}>
        <ScopedRows before={data.lines} baseRevision={data.baseVersion.revision} />
      </S3Card>
      <DecisionCard request={request} />
    </> : <>
      <S3Card title="Nội dung đề nghị" body><Facts values={[
        ['Phiên bản đã khóa', baseVersion], ['Bản ghi xin điều chỉnh', recordCodes],
        ['Nội dung sai lệch', data.discrepancy], ['Căn cứ', data.basis],
        ['Chứng từ giải trình', evidence.length ? <span className="out-s3-evidence-links">{evidence}</span> : '—'],
        ['Phạm vi', data.scope], ['Lý do', data.reason],
      ]} /></S3Card>
      <S3Card title={`Phiên bản đã khóa v${data.baseVersion.revision} · ${data.lines.length} dòng sản lượng`}
        subtitle="Bản ghi thuộc phạm vi đề nghị">
        <UnlockLines lines={data.lines} selectionColumn evidence={(line, file) =>
          <DownloadOutputFile key={file.id} name={file.name} download={() => outputsApi.unlockSourceEvidence(request.id, line.id, file)}
            onError={failure => setError(outputError(failure))} />} />
      </S3Card>
      <S3Card title="Bảng thanh toán đã dùng dữ liệu kỳ" subtitle="Hệ thống xác định tự động · Trưởng phòng ghi nhận ảnh hưởng dự kiến">
        <PaymentReferences payments={data.payments} lines={data.lines}
          impact={<span className="out-s3-readonly-field">{data.impact}</span>} />
      </S3Card>
      {(request.decidedBy || canDecide) && <S3Card title="Quyết định" body>
        {request.decidedBy ? <div className="out-s3-decision-facts"><Facts values={[
          ['Kết quả', request.status === 'Rejected' ? 'Bị từ chối' : 'Đã chấp thuận'],
          ['Người quyết định', request.decidedBy], ['Thời điểm', outputDate(request.decidedAt)],
          [request.status === 'Rejected' ? 'Lý do từ chối' : 'Ý kiến', request.decisionNote],
        ]} /></div>
          : <><TextAreaField label="Ý kiến" value={note} maxLength={1000} onChange={event => setNote(event.target.value)} />
            <div className="out-s3-actions"><Button variant="secondary" className="out-s3-reject"
              onClick={() => { setRejectReason(''); setDecision('reject'); }}>Từ chối</Button><Button onClick={() => setDecision('approve')}>Chấp thuận</Button></div></>}
      </S3Card>}
    </>}
    {decision && <Dialog className="out-s3-dialog" width={560} hideCloseButton initialFocus="first" onClose={close}
      title={decision === 'open' ? `Mở khóa kỳ ${period} của ${request.contract}?` :
        decision === 'approve' ? `Chấp thuận đề nghị ${request.code}?` : `Từ chối đề nghị ${request.code}?`}
      description={decision === 'open' ? `Phiên bản đã khóa v${data.baseVersion.revision} được bảo toàn và liên kết với đề nghị. Chỉ ${data.lines.length} bản ghi trong phạm vi được duyệt được điều chỉnh.`
        : decision === 'reject' ? `Đề nghị sẽ chuyển Bị từ chối và không thể dùng để mở khóa kỳ ${period}.`
        : `Chấp thuận phạm vi đã trình. Kỳ ${period} vẫn khóa đến khi Trưởng phòng thực hiện mở khóa.`}
      actions={<><Button variant="secondary" disabled={busy} onClick={close}>Hủy</Button>
        <Button variant={decision === 'reject' ? 'danger' : 'primary'}
          disabled={busy || (decision === 'approve' && !note.trim()) || (decision === 'reject' && !rejectReason.trim())} onClick={confirm}>
          {decision === 'reject' ? 'Từ chối' : decision === 'open' ? 'Xác nhận mở khóa' : 'Xác nhận'}
        </Button></>}>
      {decision === 'open' ? <div className="out-s3-dialog-note"><p>Người mở khóa: {user?.fullName} · thời điểm ghi khi xác nhận</p>
        <p>Quyền sửa kết thúc khi kỳ được khóa lại</p></div>
        : decision === 'reject' ? <TextAreaField label="Lý do từ chối" aria-label="Lý do từ chối *" required
          error={!rejectReason.trim() ? 'Nhập lý do từ chối' : undefined} maxLength={1000} value={rejectReason}
          onChange={event => setRejectReason(event.target.value)} />
          : <TextAreaField label="Ý kiến phê duyệt" aria-label="Ý kiến phê duyệt *" required value={note}
            maxLength={1000} onChange={event => setNote(event.target.value)} />}
    </Dialog>}
  </>;
}

function decisionSubtitle(request: UnlockSummary) {
  return `Phạm vi theo quyết định Ban Giám đốc · ${request.decidedBy ?? '—'} · ${outputDate(request.decidedAt)}`;
}

function decisionFacts(request: UnlockSummary): [string, ReactNode][] {
  return [['Người quyết định', request.decidedBy], ['Thời điểm', outputDate(request.decidedAt)], ['Ý kiến', request.decisionNote]];
}

function DecisionCard({ request }: { request: UnlockSummary }) {
  return <S3Card title="Quyết định Ban Giám đốc" body><Facts values={decisionFacts(request)} /></S3Card>;
}

function RelockResult({ detail, locked }: { detail: UnlockDetail; locked?: LockedVersion }) {
  const { periodId, period, contract, resultVersionId, code } = detail.request;
  const index = useOutputRequest(() => outputsApi.history(periodId, ''), periodId);
  const produced = locked ?? index.result?.versions.find(item => item.id === resultVersionId);
  const latestId = index.result?.latestVersionId;
  const versions = index.result?.versions ?? (produced ? [produced, detail.baseVersion] : [detail.baseVersion]);
  const title = `${contract} · Kỳ ${formatPeriod(period)}`;
  return <>
    <OutputHeader title={title} badge={<StatusBadge tone="success" label={produced ? `Hồ sơ đã tạo phiên bản ${produced.revision}` : 'Hồ sơ đã khóa lại'} />}
      subtitle={[detail.lines[0]?.customer, produced && `khóa lại bởi ${produced.lockedBy} lúc ${outputDate(produced.lockedAt)}`].filter(Boolean).join(' · ')}
      trail={`Kỳ sản lượng / ${title}`}
      actions={<ButtonLink variant="secondary" to={ROUTES.outputHistory(periodId, undefined, produced?.id ?? resultVersionId ?? undefined)}>
        Lịch sử điều chỉnh và phiên bản
      </ButtonLink>} />
    <Alert tone="success" title={`Kết quả hồ sơ ${code}${produced ? ` · đã tạo phiên bản ${produced.revision}` : ''}`}>
      Phiên bản v{detail.baseVersion.revision}{produced && `, v${produced.revision}`}, hồ sơ {code} và lịch sử điều chỉnh đã được liên kết.
      Phòng Kế toán có thể đối chiếu phiên bản trước, phiên bản sau và các dòng thay đổi.
    </Alert>
    <S3Card title="Phiên bản của kỳ">
      <VersionTable versions={versions} current={latestId} basis={item => item.id === (produced?.id ?? resultVersionId)
        ? `Khóa lại sau ${code}` : item.relockRequestCode ? `Khóa lại sau ${item.relockRequestCode}` : '—'} />
    </S3Card>
    <RequestState error={index.error} retry={index.retry} />
  </>;
}

function RelockWorkspace({ detail, reload }: { detail: UnlockDetail; reload: () => void }) {
  const { id, periodId } = detail.request;
  const preview = useOutputRequest(() => outputsApi.relockPreview(id), id);
  const [result, setResult] = useState<LockedVersion>();
  const [confirm, setConfirm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const data = preview.result;
  const [previous, setPrevious] = useState<RelockPreview>();
  const changed = previous && data && previous.revision !== data.revision ? data.after.filter(line =>
    !previous.after.some(old => old.id === line.id && old.version === line.version) ||
    previous.blockers.filter(b => b.lineId === line.id).map(b => b.reason).join() !==
      data.blockers.filter(b => b.lineId === line.id).map(b => b.reason).join(),
  ) : [];

  async function relock() {
    if (!data) return;
    setBusy(true); setError('');
    try { setResult(await outputsApi.relock(id, data.revision)); }
    catch (failure) {
      if (failure instanceof ApiError && failure.code === 'OUTPUT_RELOCK_STALE') setPrevious(data);
      setError(outputError(failure));
    }
    finally { setConfirm(false); setBusy(false); }
  }

  if (result) return <RelockResult detail={detail} locked={result} />;
  const title = `${detail.request.contract} · Kỳ ${formatPeriod(detail.request.period)}`;
  return <>
    <OutputHeader title={title} badge={<StatusBadge tone="warning" label={`Đang mở khóa · ${detail.request.code}`} />}
      subtitle={[detail.lines[0]?.customer, `đề nghị ${detail.request.code} đã được Ban Giám đốc chấp thuận`].filter(Boolean).join(' · ')}
      trail={`Kỳ sản lượng / ${title}`}
      actions={<><ButtonLink variant="secondary" to={ROUTES.outputPeriod(periodId)}>Về kỳ sản lượng</ButtonLink>
        <Button disabled={busy || !data || data.blockers.length > 0 || Boolean(error)} onClick={() => setConfirm(true)}>Khóa lại kỳ</Button></>} />
    <RequestState {...preview} />
    <OutputActionError message={error}>{!previous && <><button onClick={relock} disabled={busy}>Thử lại khóa kỳ</button>{' · '}</>}
      <button onClick={() => { setError(''); preview.retry(); }}>Rà soát lại dữ liệu</button>
      {' · '}<button onClick={reload}>Tải lại hồ sơ</button></OutputActionError>
    {data && <>
      {previous && previous.revision !== data.revision && <Alert tone="warning" title="Tổng hợp khóa lại đã đổi">
        {changed.length > 0 && `Rà soát các dòng: ${changed.map(l => l.code ?? l.service).join(', ')}.`}
      </Alert>}
      <LockBlockers blockers={data.blockers} lines={data.after} />
      <S3Card title="Bản ghi được phép điều chỉnh" subtitle={decisionSubtitle(detail.request)}>
        <ScopedRows before={data.before} after={data.after} baseRevision={detail.baseVersion.revision} blockers={data.blockers} />
      </S3Card>
      <S3Card title={`Tổng hợp thay đổi so với phiên bản v${detail.baseVersion.revision}`} body>
        <div className="out-s3-facts-four"><Facts values={[
          ...summarizeChanges(data.before, data.after),
          ['Trong phạm vi được duyệt', `${data.after.filter(line => line.version !== data.before.find(item => item.id === line.id)?.version).length}/${data.before.length} bản ghi thay đổi`],
          ['Yêu cầu đối soát đang mở', data.blockers.filter(item => item.reason === 'RECONCILIATION_OPEN').length],
        ]} /></div>
      </S3Card>
    </>}
    {confirm && <Dialog title="Xác nhận khóa lại kỳ" className="out-s3-dialog" width={560} hideCloseButton
      onClose={() => { if (!busy) setConfirm(false); }} initialFocus="first"
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setConfirm(false)}>Hủy</Button>
        <Button disabled={busy} onClick={relock}>Xác nhận khóa lại</Button></>}>
      <p>Chốt số liệu hiện tại thành phiên bản mới và kết thúc quyền sửa của đề nghị này.</p>
    </Dialog>}
  </>;
}

function summarizeChanges(before: OutputLine[], after: OutputLine[]): [string, string][] {
  const groups = new Map<string, { name: string; unit: string | null; before: number; after: number }>();
  for (const [key, lines] of [['before', before], ['after', after]] as const) {
    for (const line of lines) {
      const groupKey = `${line.serviceId}:${line.unit}`;
      const group = groups.get(groupKey) ?? { name: line.service, unit: line.unit, before: 0, after: 0 };
      group[key] += line.quantity;
      groups.set(groupKey, group);
    }
  }
  return Array.from(groups.values(), item => [item.name, item.before === item.after
    ? `${outputQuantity(item.before, item.unit)} (không đổi)`
    : `${outputQuantity(item.before, null)} → ${outputQuantity(item.after, item.unit)}`]);
}
