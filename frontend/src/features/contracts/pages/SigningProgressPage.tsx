import { Icon, type IconName } from '@/components/icon/Icon';
import { ContractRelatedRecords } from '../components/ContractRelatedRecords';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES, type SigningKind } from '@/constants/routes';

import { formatDate, formatDateTime, formatTime } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { documentAttachmentPath, downloadFile, getDocumentFile } from '../api/documentApi';
import { signingApi, signingSignedFilePath } from '../api/signingApi';
import { ContractUnavailable } from '../components/ContractDetailParts';
import { SigningMilestones } from '../components/SigningMilestones';
import { Summary } from '../components/ContractFormParts';
import type { SigningDelivery, SigningFormOptions, SigningProgress, SigningSummary } from '../types/signing';
import { documentBadge, documentErrorMessage, documentFieldErrors, SIGNING_BADGES } from '../utils/documentPresentation';
import { canResendCustomerInvitation } from '../utils/signingResend';
import { readSigningSnapshot } from '../utils/signingSnapshot';
import './Contracts.css';
import './SigningProgress.css';

const POLL_INTERVAL = 5000;
type Data = SigningProgress & { options: SigningFormOptions | null };
type Load = { kind: 'loading' } | { kind: 'ok'; data: Data } | { kind: 'forbidden' | 'not-found' | 'error' };
const date = (value: string | null) => value ? formatDateTime(value) : '—';
function owner(options: SigningFormOptions | null): string {
  return options ? readSigningSnapshot(options.snapshot).ownerId : '';
}
function open(session: SigningSummary) { return ['PendingSend', 'Signing'].includes(session.status); }
const DELIVERY_LABELS: Record<SigningDelivery['state'], string> = { Pending: 'Chờ gửi', Blocked: 'Chưa đến lượt', Sent: 'Đã gửi', Failed: 'Gửi thất bại', Cancelled: 'Đã hủy' };

export function SigningProgressPage({ kind = 'contract' }: { kind?: SigningKind }) {
  const { code = '' } = useParams();
  const location = useLocation();
  const { user } = useAuth();
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [refresh, setRefresh] = useState(0);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const [cancelSession, setCancelSession] = useState<SigningSummary | null>(null);
  const [downloading, setDownloading] = useState(false);
  const signingRequest = useRef<AbortController>();
  const [openingSigning, setOpeningSigning] = useState(false);
  useEffect(() => () => signingRequest.current?.abort(), [code, kind, user?.id]);
  const [filePreview, setFilePreview] = useState<{ url: string; name: string; pdf: boolean } | null>(null);
  useEffect(() => () => { if (filePreview) URL.revokeObjectURL(filePreview.url); }, [filePreview]);
  const locked = useRef(false);
  const serial = useRef(0);
  const currentTarget = `${kind}|${code}|${user?.id}`;
  const target = useRef(currentTarget); target.current = currentTarget;
  const mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  useEffect(() => { setNotice(''); setFilePreview(null); }, [currentTarget]);
  useEffect(() => {
    const controller = new AbortController();
    let timer: number | undefined;
    let options: SigningFormOptions | null = null;
    serial.current += 1; locked.current = false;
    setBusy(false); setDownloading(false);
    setLoad({ kind: 'loading' }); setCancelSession(null); setError('');
    if (!user) return () => controller.abort();
    const valid = () => !controller.signal.aborted && target.current === currentTarget;
    const unavailable = (cause: unknown) => {
      if (!valid()) return;
      if (cause instanceof ApiError && [401, 403, 404].includes(cause.status)) {
        setLoad({ kind: cause.status === 404 ? 'not-found' : 'forbidden' });
      } else setLoad({ kind: 'error' });
    };
    async function poll() {
      if (!valid()) return;
      if (locked.current) { timer = window.setTimeout(() => void poll(), POLL_INTERVAL); return; }
      const requestSerial = serial.current;
      let keepPolling = true;
      try {
        const progress = await signingApi.progress(code, controller.signal);
        keepPolling = progress.sessions.some(open);
        if (!valid() || serial.current !== requestSerial) return;
        setError(''); setLoad({ kind: 'ok', data: { ...progress, options } });
      } catch (cause) {
        if (!valid() || serial.current !== requestSerial) return;
        if (cause instanceof ApiError && [401, 403, 404].includes(cause.status)) { unavailable(cause); keepPolling = false; }
        else { setError(documentErrorMessage(cause)); keepPolling = true; }
      } finally {
        if (valid() && keepPolling) timer = window.setTimeout(() => void poll(), POLL_INTERVAL);
      }
    }
    void (async () => {
      try {
        const progress = await signingApi.progress(code, controller.signal);
        if (!valid()) return;
        options = progress.mayViewDocument && user.permissions.has('contracts.create')
          ? await signingApi.formOptions(code, controller.signal).catch(cause => {
            if (cause instanceof ApiError && cause.status === 403) return null;
            throw cause;
          }) : null;
        if (!valid()) return;
        setLoad({ kind: 'ok', data: { ...progress, options } });
        if (progress.sessions.some(open)) timer = window.setTimeout(() => void poll(), POLL_INTERVAL);
      } catch (cause) { unavailable(cause); }
    })();
    return () => { controller.abort(); if (timer !== undefined) window.clearTimeout(timer); };
    // The target includes both the signed-in user and document kind.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [code, kind, user?.id, refresh]);

  async function mutate(action: 'retry' | 'cancel', session: SigningSummary, reason = '') {
    if (locked.current) return;
    const requestedTarget = currentTarget;
    locked.current = true; serial.current += 1; setBusy(true); setError(''); setNotice('');
    try {
      const next = action === 'retry' ? await signingApi.retry(code, session.id) : await signingApi.cancel(code, session.id, reason);
      if (!mounted.current || target.current !== requestedTarget) return;
      setLoad(previous => previous.kind === 'ok' ? { kind: 'ok', data: { ...previous.data, sessions: previous.data.sessions.map(item => item.id === next.id ? next : item) } } : previous);
      setNotice(action === 'retry' ? 'Đã ghi nhận yêu cầu gửi lại email ký.' : 'Đã hủy phiên ký.');
      setCancelSession(null); setRefresh(value => value + 1);
    } catch (cause) {
      if (mounted.current && target.current === requestedTarget) setError(documentErrorMessage(cause));
      throw cause;
    } finally {
      if (mounted.current && target.current === requestedTarget) { locked.current = false; setBusy(false); }
    }
  }
  async function download(file: () => Promise<void>) {
    setDownloading(true);
    setError('');
    try { await file(); }
    catch (cause) { if (mounted.current && target.current === currentTarget) setError(documentErrorMessage(cause)); }
    finally { if (mounted.current && target.current === currentTarget) setDownloading(false); }
  }
  if (!user) return null;
  const detailPath = kind === 'appendix' ? ROUTES.appendixDetail(code) : kind === 'exit' ? ROUTES.contractExit(code) : ROUTES.contractDetail(code);
  const fromInbox = (location.state as { fromSigningInbox?: boolean } | null)?.fromSigningInbox === true;
  const signerOnly = load.kind === 'ok' ? !load.data.mayViewDocument : fromInbox;
  const backTo = signerOnly ? ROUTES.signingInbox : detailPath;
  const backLabel = signerOnly ? 'Về hàng chờ ký' : 'Về chi tiết hồ sơ';
  const breadcrumb = <nav className="breadcrumb" aria-label="Đường dẫn"><Link to={signerOnly ? ROUTES.signingInbox : ROUTES.contracts}>{signerOnly ? 'Hồ sơ chờ ký' : 'Hợp đồng'}</Link><span className="breadcrumb__separator">/</span>{signerOnly || load.kind !== 'ok' ? <span>{code}</span> : <Link to={detailPath}>{code}</Link>}<span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Quá trình ký kết</span></nav>;
  if (load.kind === 'loading') return <>{breadcrumb}<p className="contract-loading">Đang tải quá trình ký kết…</p></>;
  if (load.kind !== 'ok') return <>{breadcrumb}<ContractUnavailable kind={load.kind} code={code} backTo={backTo} backLabel={backLabel} onRetry={load.kind === 'error' ? () => setRefresh(value => value + 1) : undefined} /></>;
  const { sessions, options, status, title, attachments, parentCode } = load.data;
  const sorted = [...sessions].sort((a, b) => b.sentAt.localeCompare(a.sentAt));
  const latest = sorted[0];
  const snapshot = options && !signerOnly ? readSigningSnapshot(options.snapshot) : null;
  const relatedCode = signerOnly ? '' : kind === 'contract' ? code : parentCode || snapshot?.parentCode;
  const documentStatus = status.toLowerCase();
  const mayManage = user.roles.includes('NV_KD') && user.permissions.has('contracts.create') && owner(options) === user.id;
  const canStart = mayManage && documentStatus === 'approved' && !!options?.companySigners.length
    && !sessions.some(session => open(session) || session.status === 'Succeeded');
  const canCancel = latest && mayManage && open(latest) && ['approved', 'signing'].includes(documentStatus);
  const linkExpired = latest && open(latest) && Date.parse(latest.expiresAt) <= Date.now();
  const canSign = latest && open(latest) && latest.companySignerId === user.id && !latest.companySignedAt && !linkExpired;
  const canResendCustomer = !!latest && canResendCustomerInvitation(latest, documentStatus, user.id, mayManage);
  const canRetry = canCancel && documentStatus === 'signing' && !linkExpired
    && latest.deliveries.some(delivery => delivery.state === 'Failed');
  const signedFile = latest?.status === 'Succeeded' && latest.signedFileId ? {
    name: code + '-da-ky.pdf', path: signingSignedFilePath(code, latest.id), type: 'PDF',
  } : null;
  const files = (attachments ?? snapshot?.attachments ?? []).map(file => ({
    name: file.name,
    path: documentAttachmentPath(kind, code, file.id),
    type: file.name.match(/\.([a-z0-9]+)$/i)?.[1].toUpperCase() ?? '—',
  }));
  const signedCount = Number(Boolean(latest?.companySignedAt)) + Number(Boolean(latest?.customerSignedAt));
  const signingBadge = latest
    ? latest.status === 'Succeeded' ? { label: 'Đã ký', tone: 'success' as const }
      : linkExpired ? { label: 'Hết hạn', tone: 'warning' as const } : SIGNING_BADGES[latest.status]
    : { label: 'Chưa tạo phiên', tone: 'neutral' as const };
  const hint = linkExpired ? 'Liên kết ký đã hết hạn.'
    : canRetry ? 'Có email gửi ký thất bại. Bạn có thể gửi lại.'
    : !latest && documentStatus !== 'approved' ? 'Hồ sơ cần được duyệt trước khi tạo phiên ký.'
    : latest?.status === 'Signing' ? latest.companySignedAt ? 'Đang chờ khách hàng ký.' : 'Đang chờ bên công ty ký.'
    : null;

  function viewFile(file: SigningFile) {
    void download(async () => {
      const blob = await getDocumentFile(file.path);
      if (!mounted.current || target.current !== currentTarget) return;
      const typed = file.type === 'PDF' ? new Blob([blob], { type: 'application/pdf' }) : blob;
      setFilePreview({ url: URL.createObjectURL(typed), name: file.name, pdf: file.type === 'PDF' });
    });
  }

  async function openSigning(session: SigningSummary) {
    if (signingRequest.current && !signingRequest.current.signal.aborted) return;
    const controller = new AbortController();
    signingRequest.current = controller;
    setOpeningSigning(true);
    setError('');
    try {
      const response = await signingApi.signingLink(session.id, controller.signal);
      if (controller.signal.aborted) return;
      const url = new URL(response.url, window.location.origin);
      if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password
        || !/^\/api\/v1\/signing\/public\/[a-f0-9]{64}$/i.test(url.pathname) || url.search || url.hash) {
        throw new Error('Invalid signing destination');
      }
      window.location.assign(url.href);
    } catch (cause) {
      if (!controller.signal.aborted) setError(cause instanceof ApiError
        ? documentErrorMessage(cause) : 'Chưa thể mở trang ký. Hãy thử lại.');
    } finally {
      if (signingRequest.current === controller) {
        signingRequest.current = undefined;
        if (mounted.current) setOpeningSigning(false);
      }
    }
  }

  return <div className="signing-workspace">
    {breadcrumb}
    <div className="page-header">
      <div className="signing-workspace__header">
        <Link to={backTo} className="btn btn--ghost btn--icon signing-workspace__back" aria-label={backLabel} title={backLabel}><Icon name="arrow-right" size={18} /></Link>
        <div className="page-header__title"><h1>Theo dõi ký kết</h1><p>{code} · {title}</p></div>
      </div>
      <div className="page-header__actions">
        {canSign && <Button disabled={openingSigning} onClick={() => void openSigning(latest)}>{openingSigning ? 'Đang mở…' : 'Ký ngay'}</Button>}
        <Button variant={latest && open(latest) ? 'secondary' : 'ghost'}
          className={latest && open(latest) ? undefined : 'btn--icon'}
          aria-label={latest && open(latest) ? 'Cập nhật kết quả' : 'Làm mới'} title="Tải trạng thái ký mới nhất"
          disabled={busy || downloading} onClick={() => setRefresh(value => value + 1)}>
          <Icon name="refresh" size={16} />{latest && open(latest) && 'Cập nhật kết quả'}
        </Button>
        {canCancel && <Button variant="danger-outline" disabled={busy} onClick={() => setCancelSession(latest)}>Hủy phiên</Button>}
        {canRetry && !canResendCustomer && <Button disabled={busy} onClick={() => void mutate('retry', latest).catch(() => undefined)}>Gửi lại email ký</Button>}
        {canStart && <ButtonLink to={ROUTES.signing(code, kind)}>{latest ? 'Tạo lại phiên ký' : 'Tạo phiên ký'}</ButtonLink>}
        {signedFile && <Button variant="secondary" disabled={downloading} onClick={() => void download(() => downloadFile(signedFile.path, signedFile.name))}>
          Tải tài liệu đã ký
        </Button>}
      </div>
    </div>
    {notice && <Alert tone="success" title={notice} />}
    {error && <Alert tone="danger" title="Chưa thể cập nhật quá trình ký">{error}</Alert>}
    <section className="signing-workspace__section">
      <div className="signing-workspace__heading"><h2>Tiến độ ký kết</h2><StatusBadge {...signingBadge} /></div>
      <SigningMilestones approved={documentStatus === 'approved' || !!latest} sessionCreated={!!latest}
        signing={!!latest && open(latest)} bothSigned={signedCount === 2} completed={latest?.status === 'Succeeded'} />
      {hint && <p className="signing-workspace__hint"><Icon name="info" size={14} />{hint}</p>}
    </section>
    <div className="signing-workspace__layout">
      <div className="signing-workspace__column">
        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Kết quả ký kết</h2><span>{signedCount}/2 bên đã ký</span></div>
          <PartyResults session={latest} customerAction={canResendCustomer && <Button variant="secondary" disabled={busy}
            onClick={() => void mutate('retry', latest).catch(() => undefined)}><Icon name="mail" size={16} />Gửi ký khách hàng</Button>} />
        </section>
        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Phiên ký</h2></div>
          {latest ? <dl className="signing-workspace__facts">
            <Summary label="Mã phiên" value={<span className="signing-progress__id">{latest.id}</span>} />
            <Summary label="Lần ký" value={sorted.length} />
            <Summary label="Người khởi tạo" value={latest.requestedByName || '—'} />
            <Summary label="Thời điểm tạo" value={date(latest.sentAt)} />
            {open(latest) && <Summary label="Hết hạn liên kết" value={date(latest.expiresAt)} />}
            {latest.reason && <Summary label="Lý do" value={latest.reason} />}
          </dl> : <p className="side-card__subtitle">Chưa tạo phiên ký.</p>}
        </section>
        {!signerOnly && <SigningFiles title="Tài liệu gửi ký" files={files} busy={downloading}
          onView={viewFile} onDownload={file => void download(() => downloadFile(file.path, file.name))} />}
        {signedFile && <SigningFiles title="Tài liệu đã ký" files={[signedFile]} busy={downloading}
          onView={viewFile} onDownload={file => void download(() => downloadFile(file.path, file.name))} />}
        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Lịch sử ký kết</h2></div>
          {sorted.length ? <SessionHistory sessions={sorted} /> : <p className="side-card__subtitle">Chưa có hoạt động ký kết.</p>}
        </section>
        {sorted.length > 1 && <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Phiên ký trước ({sorted.length - 1})</h2></div>
          <PreviousSessions sessions={sorted.slice(1)} total={sorted.length} />
        </section>}
      </div>
      <aside className="signing-workspace__column" aria-label="Thông tin bổ trợ">
        <section className="signing-workspace__section">
          <div className="signing-workspace__heading"><h2>Thông tin hồ sơ</h2></div>
          <dl className="signing-workspace__facts signing-workspace__facts--stack">
            <Summary label="Loại hồ sơ" value={kind === 'appendix' ? 'Phụ lục' : kind === 'exit' ? 'Văn bản hủy ngang/chấm dứt' : 'Hợp đồng'} />
            <Summary label="Trạng thái hồ sơ" value={<StatusBadge {...documentBadge(status)} />} />
          </dl>
        </section>
        {relatedCode && <details className="signing-workspace__section signing-workspace__related">
          <summary>Hồ sơ liên quan</summary>
          <ContractRelatedRecords code={relatedCode} />
        </details>}
      </aside>
    </div>
    {filePreview && <Dialog title={filePreview.name} className="signing-workspace__preview" role="dialog" width={960}
      onClose={() => setFilePreview(null)} actions={<Button variant="secondary" onClick={() => setFilePreview(null)}>Đóng</Button>}>
      <iframe sandbox={filePreview.pdf ? undefined : ''} title={filePreview.name} src={filePreview.url} />
    </Dialog>}
    {cancelSession && <CancelSigningDialog session={cancelSession} busy={busy} onClose={() => { if (!locked.current) setCancelSession(null); }} onConfirm={reason => mutate('cancel', cancelSession, reason)} />}
  </div>;
}

function partyBadge(session: SigningSummary | undefined, party: 'customer' | 'company'): { label: string; tone: BadgeTone } {
  if (!session) return { label: 'Chưa ký', tone: 'neutral' };
  if (party === 'customer' ? session.customerSignedAt : session.companySignedAt) return { label: 'Đã ký', tone: 'success' };
  if (session.status === 'Declined') return party === 'customer' ? { label: 'Từ chối ký', tone: 'danger' } : { label: 'Chưa ký', tone: 'neutral' };
  if (session.status === 'Cancelled') return { label: 'Đã hủy', tone: 'neutral' };
  if (session.status === 'Failed') return { label: 'Chưa hoàn tất', tone: 'danger' };
  if (Date.parse(session.expiresAt) <= Date.now()) return { label: 'Hết hạn', tone: 'warning' };
  if (party === 'customer' && !session.companySignedAt) return { label: 'Chưa đến lượt', tone: 'neutral' };
  return { label: 'Chờ ký', tone: 'info' };
}

function PartyResults({ session, customerAction }: { session?: SigningSummary; customerAction?: ReactNode }) {
  return <div className="signing-workspace__parties">{(['company', 'customer'] as const).map(party => {
    const company = party === 'company';
    const delivery = session?.deliveries.find(item => item.party === party);
    const name = company ? session?.companySignerName : session?.customerSignerName;
    const signedAt = company ? session?.companySignedAt : session?.customerSignedAt;
    return <div key={party}>
      <h3><Icon name={company ? 'building' : 'users'} size={16} />{company ? 'Bên công ty' : 'Bên khách hàng'}</h3>
      <StatusBadge {...partyBadge(session, party)} />
      <dl className="signing-workspace__facts signing-workspace__facts--stack">
        <Summary label="Người ký" value={name || '—'} />
        <Summary label="Thời điểm ký" value={date(signedAt ?? null)} />
        {!company && session?.customerSignerEmail && <Summary label="Email" value={session.customerSignerEmail} />}
        {delivery && <Summary label="Email ký" value={DELIVERY_LABELS[delivery.state]} />}
      </dl>
      {!company && customerAction}
    </div>;
  })}</div>;
}

type SigningFile = { name: string; type: string; path: string };
function SigningFiles({ title, files, busy, onView, onDownload }: {
  title: string; files: SigningFile[]; busy: boolean; onView: (file: SigningFile) => void; onDownload: (file: SigningFile) => void;
}) {
  return <section className="signing-workspace__section">
    <div className="signing-workspace__heading"><h2>{title} ({files.length})</h2></div>
    {files.length === 0 ? <p className="side-card__subtitle">Chưa có tài liệu.</p> : <table className="signing-workspace__files">
      <thead className="visually-hidden"><tr><th scope="col">Tên tệp</th><th scope="col">Định dạng</th><th scope="col">Thao tác</th></tr></thead>
      <tbody>{files.map(file => <tr key={file.path}>
        <th scope="row"><Icon name="file" size={16} /> <span>{file.name}</span></th>
        <td>{file.type}</td>
        <td><div className="signing-workspace__file-actions">
          {['PDF', 'PNG', 'JPG', 'JPEG', 'WEBP'].includes(file.type) && <Button variant="ghost" className="btn--icon"
            aria-label={'Xem ' + file.name} title="Xem" disabled={busy} onClick={() => onView(file)}><Icon name="eye" size={16} /></Button>}
          <Button variant="ghost" className="btn--icon" aria-label={'Tải ' + file.name} title="Tải xuống"
            disabled={busy} onClick={() => onDownload(file)}><span aria-hidden="true">↓</span></Button>
        </div></td>
      </tr>)}</tbody>
    </table>}
  </section>;
}

function PreviousSessions({ sessions, total }: { sessions: SigningSummary[]; total: number }) {
  return <ol className="signing-progress__attempts">{sessions.map((session, index) => <li key={session.id}><details>
    <summary>Lần {total - 1 - index} <time dateTime={session.sentAt}>{date(session.sentAt)}</time><StatusBadge {...SIGNING_BADGES[session.status]} /></summary>
    <PartyResults session={session} />
  </details></li>)}</ol>;
}

function SessionHistory({ sessions }: { sessions: SigningSummary[] }) {
  const entries = sessions.flatMap(session => {
    const events: { at: string; label: string; actor?: string | null; icon: IconName }[] = [
      { at: session.sentAt, label: 'Tạo phiên ký', actor: session.requestedByName, icon: 'file-plus' },
    ];
    session.deliveries.forEach(delivery => {
      if (delivery.sentAt) events.push({ at: delivery.sentAt, label: delivery.party === 'customer' ? 'Gửi ký cho khách hàng' : 'Gửi ký cho công ty', actor: 'Hệ thống', icon: 'mail' });
    });
    if (session.customerSignedAt) events.push({ at: session.customerSignedAt, label: 'Khách hàng đã ký', actor: session.customerSignerName, icon: 'check' });
    if (session.companySignedAt) events.push({ at: session.companySignedAt, label: 'Công ty đã ký', actor: session.companySignerName, icon: 'check' });
    if (session.resultAt && session.status !== 'Succeeded') events.push({
      at: session.resultAt, label: SIGNING_BADGES[session.status].label, actor: session.status === 'Declined' ? session.customerSignerName : null, icon: 'x-circle',
    });
    return events;
  }).sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
  return <>
    <div className="contract-history__head" aria-hidden="true"><span>Thời gian</span><span>Hoạt động</span><span>Người thực hiện</span></div>
    <ol className="contract-history">{entries.map((entry, index) => <li key={entry.at + index}>
      <span className="contract-history__node"><Icon name={entry.icon} size={14} /></span>
      <time className="contract-history__time" dateTime={entry.at}><strong>{formatTime(entry.at)}</strong><span>{formatDate(entry.at)}</span></time>
      <div className="contract-history__content"><strong>{entry.label}</strong></div>
      <span className="contract-history__meta">{entry.actor || '—'}</span>
    </li>)}</ol>
  </>;
}

function CancelSigningDialog({ session, busy, onClose, onConfirm }: { session: SigningSummary; busy: boolean; onClose: () => void; onConfirm: (reason: string) => Promise<void> }) {
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  const [fieldError, setFieldError] = useState('');
  const pending = useRef(false);
  async function confirm() {
    if (pending.current) return;
    const text = reason.trim();
    if (!text) { setFieldError('Vui lòng nhập lý do hủy phiên ký.'); return; }
    pending.current = true; setError(''); setFieldError('');
    try { await onConfirm(text); }
    catch (cause) { setError(documentErrorMessage(cause)); setFieldError(documentFieldErrors(cause).reason ?? ''); }
    finally { pending.current = false; }
  }
  return <Dialog title="Hủy phiên ký?" icon="x-circle" tone="danger" initialFocus="first" onClose={onClose} actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Không</Button><Button variant="danger" disabled={busy} onClick={() => void confirm()}>{busy ? 'Đang hủy…' : 'Xác nhận hủy'}</Button></>}><div className="dialog__body signing-progress__cancel"><p className="signing-progress__id">Phiên {session.id}</p><Alert tone="warning" title="Phiên ký sẽ dừng xử lý">Các liên kết của phiên ký bị hủy sẽ không thể tiếp tục ký.</Alert>{error && <Alert tone="danger" title="Chưa thể hủy phiên ký">{error}</Alert>}<TextAreaField label="Lý do hủy" required rows={3} maxLength={2000} disabled={busy} value={reason} onChange={event => { setReason(event.target.value); setFieldError(''); }} error={fieldError} /></div></Dialog>;
}
