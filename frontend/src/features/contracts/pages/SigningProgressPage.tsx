import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES, type SigningKind } from '@/constants/routes';
import { SIGNING_NOUN } from '../utils/contractStatus';
import { formatDateTime } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { downloadDocumentFile } from '../api/documentApi';
import { signingApi } from '../api/signingApi';
import { ContractUnavailable } from '../components/ContractDetailParts';
import { ContractSection, Summary } from '../components/ContractFormParts';
import type { SigningDelivery, SigningFormOptions, SigningProgress, SigningSummary } from '../types/signing';
import { documentBadge, documentErrorMessage, documentFieldErrors, SIGNING_BADGES } from '../utils/documentPresentation';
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
  const locked = useRef(false);
  const serial = useRef(0);
  const currentTarget = `${kind}|${code}|${user?.id}`;
  const target = useRef(currentTarget); target.current = currentTarget;
  const mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  useEffect(() => { setNotice(''); }, [currentTarget]);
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
  const { sessions, options, status, title } = load.data;
  const sorted = [...sessions].sort((a, b) => b.sentAt.localeCompare(a.sentAt));
  const latest = sorted[0];
  const preview = options && !signerOnly ? readSigningSnapshot(options.snapshot) : null;
  const documentStatus = status.toLowerCase();
  const mayManage = user.roles.includes('NV_KD') && user.permissions.has('contracts.create') && owner(options) === user.id;
  const canCancel = latest && mayManage && open(latest) && ['approved', 'signing'].includes(documentStatus);
  const linkExpired = latest && Date.parse(latest.expiresAt) <= Date.now();
  const canRetry = canCancel && documentStatus === 'signing' && !linkExpired;
  return <>
    {breadcrumb}<div className="page-header"><div className="page-header__title"><h1>Quá trình ký kết {SIGNING_NOUN[kind]}</h1><p>{code} · Cập nhật trạng thái và kết quả ký đã ghi nhận.</p></div>
      <div className="page-header__actions"><ButtonLink to={backTo} variant="secondary">{backLabel}</ButtonLink><Button variant="secondary" disabled={busy} onClick={() => setRefresh(value => value + 1)}>Làm mới</Button>
        {canCancel && <Button variant="danger" disabled={busy} onClick={() => setCancelSession(latest)}>Hủy phiên ký</Button>}
      </div></div>
    {notice && <Alert tone="success" title={notice}>Trạng thái hiển thị theo kết quả hệ thống trả về.</Alert>}
    {error && <Alert tone="danger" title="Chưa thể cập nhật quá trình ký">{error}</Alert>}
    {latest && open(latest) && (linkExpired
      ? <Alert tone="warning" title="Liên kết ký đã hết hạn">{canCancel ? 'Hủy phiên này để gửi yêu cầu ký mới.' : 'Liên hệ người phụ trách để gửi yêu cầu ký mới.'}</Alert>
      : <Alert tone="info" title={SIGNING_BADGES[latest.status].label}>Khách hàng ký trước. Doanh nghiệp ký sau khi khách hàng hoàn tất.</Alert>)}
    {latest?.status === 'Declined' && <Alert tone="danger" title="Khách hàng đã từ chối ký">Lý do: {latest.reason}. Hồ sơ đã quay về trạng thái Đã duyệt; có thể điều chỉnh rồi gửi ký lại.</Alert>}
    <div className="contract-layout contract-detail-layout"><div className="contract-card">
      <ContractSection title="1. Thông tin hồ sơ" description="Chỉ đọc — thông tin hồ sơ được hệ thống trả về.">
        <dl className="contract-summary contract-customer-snapshot">
          <Summary label="Mã hồ sơ" value={code} /><Summary label="Loại hồ sơ" value={kind === 'appendix' ? 'Phụ lục hợp đồng' : kind === 'exit' ? 'Văn bản hủy ngang/chấm dứt' : 'Hợp đồng'} />
          <Summary label="Tên hồ sơ" value={title} /><Summary label="Trạng thái hồ sơ" value={documentBadge(status).label} />
        </dl>
      </ContractSection><hr className="contract-divider" />
      <ContractSection title="2. Tình trạng ký của hai bên" description="Cập nhật theo kết quả được lưu trong hệ thống.">
        {!latest ? <p className="side-card__subtitle">Hồ sơ chưa có phiên ký.</p> : <>
          <PartyTable session={latest} />
          {canRetry && latest.deliveries.some(delivery => delivery.state === 'Failed') && <div><Button variant="secondary" disabled={busy} onClick={() => void mutate('retry', latest).catch(() => undefined)}>{busy ? 'Đang xử lý…' : 'Gửi lại email ký'}</Button></div>}
          {latest.status === 'Succeeded' && latest.signedFileId && <div><Button disabled={downloading} onClick={() => void download(() => signingApi.downloadSigned(code, latest.id))}>{downloading ? 'Đang tải…' : 'Tải tài liệu đã ký'}</Button></div>}
        </>}
      </ContractSection>
      {!signerOnly && <><hr className="contract-divider" />
      <ContractSection title="3. Tài liệu gửi ký" description="Tệp của hồ sơ; liên kết tải được kiểm tra quyền bởi hệ thống.">
        {preview?.attachments.length ? preview.attachments.map(file => <div key={file.id} className="signing-progress__previous">
          <Button variant="ghost" disabled={downloading} onClick={() => void download(() => downloadDocumentFile(kind === 'appendix' ? 'appendix' : 'contract', code, file.id, file.name))}>{file.name}</Button>
        </div>) : <p className="side-card__subtitle">{preview ? 'Chưa có tệp đính kèm.' : 'Thông tin tài liệu chưa khả dụng. Mở chi tiết hồ sơ để xem tệp được cấp quyền.'}</p>}
      </ContractSection></>}
      {sorted.length > 1 && <><hr className="contract-divider" /><ContractSection title={`Các phiên ký trước (${sorted.length - 1})`} description="Mới nhất ở trên. Chọn một phiên để xem chi tiết hai bên ký."><PreviousSessions sessions={sorted.slice(1)} total={sorted.length} /></ContractSection></>}
    </div><aside className="contract-layout__side">
      <section className="side-card"><h2 className="side-card__title">Phiên ký</h2>{latest ? <>
        <div className="side-card__item"><span className="side-card__label">Mã phiên ký</span><span className="side-card__value signing-progress__id">{latest.id}</span></div>
        <div className="side-card__item"><span className="side-card__label">Trạng thái phiên ký</span><StatusBadge {...SIGNING_BADGES[latest.status]} /></div>
        <div className="side-card__item"><span className="side-card__label">Tạo yêu cầu ký lúc</span><span className="side-card__value">{date(latest.sentAt)}</span></div>
        <div className="side-card__item"><span className="side-card__label">Hết hạn liên kết</span><span className="side-card__value">{date(latest.expiresAt)}</span></div>
        {latest.reason && <div className="side-card__item"><span className="side-card__label">Lý do</span><span className="side-card__value">{latest.reason}</span></div>}
      </> : <p className="side-card__subtitle">Chưa có phiên ký.</p>}</section>
      {latest && <section className="side-card"><h2 className="side-card__title">Lịch sử phiên ký</h2><SessionHistory session={latest} /></section>}
    </aside></div>
    {cancelSession && <CancelSigningDialog session={cancelSession} busy={busy} onClose={() => { if (!locked.current) setCancelSession(null); }} onConfirm={reason => mutate('cancel', cancelSession, reason)} />}
  </>;
}

function partyBadge(session: SigningSummary, party: 'customer' | 'company'): { label: string; tone: BadgeTone } {
  if (party === 'customer' ? session.customerSignedAt : session.companySignedAt) return { label: 'Đã ký', tone: 'success' };
  if (session.status === 'Declined') return party === 'customer' ? { label: 'Từ chối ký', tone: 'danger' } : { label: 'Không tiếp tục', tone: 'neutral' };
  if (session.status === 'Cancelled') return { label: 'Đã hủy', tone: 'neutral' };
  if (session.status === 'Failed') return { label: 'Chưa hoàn tất', tone: 'danger' };
  if (Date.parse(session.expiresAt) <= Date.now()) return { label: 'Hết hạn', tone: 'warning' };
  if (party === 'company' && !session.customerSignedAt) return { label: 'Chưa đến lượt', tone: 'neutral' };
  return { label: 'Chờ ký', tone: 'info' };
}
function PartyTable({ session }: { session: SigningSummary }) {
  return <div className="signing-progress__table-wrap"><table className="signing-progress__table"><thead><tr><th>Bên ký</th><th>Người ký</th><th>Email</th><th>Tình trạng</th><th>Thời điểm ký</th><th>Gửi email</th></tr></thead><tbody>{(['customer', 'company'] as const).map(party => {
    const delivery = session.deliveries.find(item => item.party === party);
    return <tr key={party}><th scope="row">{party === 'customer' ? 'Khách hàng' : 'Doanh nghiệp'}</th><td>{party === 'customer' ? session.customerSignerName : session.companySignerName}</td><td>{party === 'customer' && session.customerSignerEmail ? session.customerSignerEmail : '—'}</td><td><StatusBadge {...partyBadge(session, party)} /></td><td>{date(party === 'customer' ? session.customerSignedAt : session.companySignedAt)}</td><td>{delivery ? <>{DELIVERY_LABELS[delivery.state]}<small>{delivery.attempts} lần thử{delivery.sentAt ? ` · ${date(delivery.sentAt)}` : ''}</small></> : 'Chưa có thông tin'}</td></tr>;
  })}</tbody></table></div>;
}
/** Earlier sessions as one compact row each, newest first; numbered by attempt (1 = first request). */
function PreviousSessions({ sessions, total }: { sessions: SigningSummary[]; total: number }) {
  return <ol className="signing-progress__attempts">{sessions.map((session, index) => <li key={session.id}><details>
    <summary><span className="signing-progress__attempt-no">Lần {total - 1 - index}</span><time dateTime={session.sentAt}>{date(session.sentAt)}</time><StatusBadge {...SIGNING_BADGES[session.status]} />{session.reason && <span className="signing-progress__attempt-reason" title={session.reason}>{session.reason}</span>}</summary>
    <div className="signing-progress__attempt-body"><p className="side-card__subtitle">Mã phiên <span className="signing-progress__id">{session.id}</span>{session.resultAt ? ` · Kết quả ${date(session.resultAt)}` : ''}</p><PartyTable session={session} /></div>
  </details></li>)}</ol>;
}
function SessionHistory({ session }: { session: SigningSummary }) {
  const entries: { at: string; label: string }[] = [{ at: session.sentAt, label: 'Tạo yêu cầu ký' }];
  session.deliveries.forEach(delivery => { if (delivery.sentAt) entries.push({ at: delivery.sentAt, label: `Đã gửi email cho ${delivery.party === 'customer' ? 'khách hàng' : 'doanh nghiệp'} · ${delivery.attempts} lần thử` }); });
  if (session.customerSignedAt) entries.push({ at: session.customerSignedAt, label: 'Khách hàng đã ký' });
  if (session.companySignedAt) entries.push({ at: session.companySignedAt, label: 'Doanh nghiệp đã ký' });
  if (session.resultAt) entries.push({ at: session.resultAt, label: SIGNING_BADGES[session.status].label });
  return <ol className="signing-progress__history">{entries.sort((a, b) => a.at.localeCompare(b.at)).map((entry, index) => <li key={`${entry.at}-${index}`}><time dateTime={entry.at}>{date(entry.at)}</time><span>{entry.label}</span></li>)}</ol>;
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
