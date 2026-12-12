import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatDateTime } from '@/utils/format';
import { appendicesApi } from '../api/appendicesApi';
import { ApiError } from '../api/contractHttp';
import { AppendixAttachments } from '../components/AppendixAttachments';
import { ContractApprovalPanel } from '../components/ContractApprovalPanel';
import { DocumentLifecyclePanel } from '../components/DocumentLifecyclePanel';
import { ContractUnavailable, StepTimeline } from '../components/ContractDetailParts';
import { ContractSection, Summary } from '../components/ContractFormParts';
import type { AppendixDetail } from '../types/appendix';
import type { SubmitCheck } from '../types/contract';
import { appendixSubmitError } from '../utils/appendixSubmitError';
import { approvalRoundBadge, STEP_LABELS } from '../utils/contractStatus';
import { ADJUSTMENT_LABELS, documentBadge, documentErrorMessage, documentFieldErrors } from '../utils/documentPresentation';
import './Contracts.css';
import './AppendixDetail.css';

type Load = { kind: 'loading' } | { kind: 'ok'; appendix: AppendixDetail } | { kind: 'forbidden' | 'not-found' | 'error' };
export function AppendixDetailPage() {
  const { code = '' } = useParams();
  const { user } = useAuth();
  const location = useLocation();
  const arrival = location.state as { created?: boolean; updated?: boolean; replayed?: boolean } | null;
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [attachmentsBusy, setAttachmentsBusy] = useState(false);
  const [resubmitOpen, setResubmitOpen] = useState(false);
  const [notice, setNotice] = useState('');
  const [submitCheck, setSubmitCheck] = useState<SubmitCheck | null>(null);
  const [checking, setChecking] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [lifecycleActions, setLifecycleActions] = useState<HTMLDivElement | null>(null);
  const [lifecycleNotices, setLifecycleNotices] = useState<HTMLDivElement | null>(null);
  const target = useRef(''); target.current = `${code}|${user?.id}`;
  useEffect(() => {
    const controller = new AbortController();
    setLoad({ kind: 'loading' }); setNotice(''); setCancelOpen(false); setSubmitCheck(null); setSubmitError('');
    if (user) void appendicesApi.get(code, controller.signal).then(appendix => {
      if (!controller.signal.aborted) setLoad({ kind: 'ok', appendix });
    }).catch(error => {
      if (controller.signal.aborted) return;
      setLoad({ kind: error instanceof ApiError && error.status === 403 ? 'forbidden' : error instanceof ApiError && error.status === 404 ? 'not-found' : 'error' });
    });
    return () => controller.abort();
  }, [code, user?.id, retry]);
  if (!user) return null;
  const breadcrumb = <nav className="breadcrumb" aria-label="Đường dẫn">
    <Link to={ROUTES.contracts}>Hợp đồng</Link><span className="breadcrumb__separator">/</span>
    {load.kind === 'ok' && <><Link to={ROUTES.contractDetail(load.appendix.parent.code)}>{load.appendix.parent.code}</Link><span className="breadcrumb__separator">/</span></>}
    <span className="breadcrumb__current" aria-current="page">{code}</span>
  </nav>;
  if (load.kind === 'loading') return <>{breadcrumb}<p className="contract-loading">Đang tải phụ lục…</p></>;
  if (load.kind !== 'ok') return <>{breadcrumb}<ContractUnavailable kind={load.kind} code={code} onRetry={load.kind === 'error' ? () => setRetry(value => value + 1) : undefined} /></>;
  const appendix = load.appendix;
  const allowed = user.id === appendix.ownerId && user.permissions.has('contracts.create');
  const editable = allowed && appendix.availableActions.edit;
  const badge = documentBadge(appendix.status);
  const round = appendix.rounds[appendix.rounds.length - 1];
  const currentTarget = target.current;
  function update(next: AppendixDetail) { if (target.current === currentTarget) setLoad({ kind: 'ok', appendix: next }); }
  // Reload so the page shows the latest status after a rejected submission.
  async function submitFailed(cause: unknown) {
    setSubmitCheck(null); setNotice(''); setSubmitError(appendixSubmitError(cause));
    try { update(await appendicesApi.get(code)); } catch { /* keep the current view */ }
  }
  async function openSubmit() {
    setChecking(true); setSubmitError('');
    try { const check = await appendicesApi.checkSubmit(code); if (target.current === currentTarget) setSubmitCheck(check); }
    catch (cause) { if (target.current === currentTarget) await submitFailed(cause); }
    finally { setChecking(false); }
  }
  return <>
    {breadcrumb}
    <div className="page-header">
      <div className="page-header__title contract-detail-title"><div><h1>{appendix.title}</h1><StatusBadge {...badge} /></div>
        <p>{appendix.code} · Hợp đồng gốc {appendix.parent.code} · Người phụ trách: {appendix.ownerName}</p>
      </div>
      <div className="page-header__actions">
        <div ref={setLifecycleActions} className="document-lifecycle__action-slot" />
        <ButtonLink to={ROUTES.contractDetail(appendix.parent.code)} variant="secondary">Về hợp đồng gốc</ButtonLink>
        {editable && <ButtonLink to={ROUTES.appendixEdit(code)} variant="secondary">Chỉnh sửa</ButtonLink>}
        {allowed && appendix.availableActions.submit && !appendix.availableActions.resubmitWithdrawn && <Button disabled={attachmentsBusy || checking} onClick={() => void openSubmit()}>{checking ? 'Đang kiểm tra…' : appendix.status === 'revision-requested' ? 'Trình lại' : 'Gửi trình duyệt'}</Button>}
        {allowed && appendix.availableActions.resubmitWithdrawn && <Button disabled={attachmentsBusy} onClick={() => setResubmitOpen(true)}>Trình lại sau khi rút</Button>}
        {allowed && appendix.availableActions.cancel && appendix.status === 'draft' && <Button variant="secondary" disabled={attachmentsBusy} onClick={() => setCancelOpen(true)}>Hủy phụ lục</Button>}
        {allowed && appendix.availableActions.sendSigning && <ButtonLink to={ROUTES.signing(code, 'appendix')}>Gửi ký</ButtonLink>}
        {user.permissions.has('contracts.view') && ['approved', 'signing', 'signed', 'active', 'expired'].includes(appendix.status) && <ButtonLink to={ROUTES.signingProgress(code, 'appendix')} variant="secondary">Quá trình ký kết</ButtonLink>}
      </div>
    </div>
    {(notice || arrival?.created || arrival?.updated) && <Alert tone="success" title={notice || (arrival?.created ? 'Tạo phụ lục thành công' : 'Cập nhật phụ lục thành công')}>{notice ? 'Kết quả và lịch sử xử lý đã được ghi nhận.' : `Đã lưu hồ sơ ${appendix.code}.${arrival?.replayed ? ' Đây là kết quả yêu cầu đã được xử lý trước đó.' : ''}`}</Alert>}
    {submitError && <Alert tone="danger" title="Chưa thể gửi trình duyệt">{submitError}</Alert>}
    {appendix.revisionRequest && <Alert tone="warning" title={`Yêu cầu chỉnh sửa từ ${appendix.revisionRequest.stepLabel}`}>
      {appendix.revisionRequest.byName}{appendix.revisionRequest.at ? ` · ${formatDateTime(appendix.revisionRequest.at)}` : ''} · {appendix.revisionRequest.reason || 'Chưa có nội dung yêu cầu.'}
    </Alert>}
    {appendix.cancellation && <Alert tone="info" title="Phụ lục đã hủy">{appendix.cancellation.byName || 'Người hủy'} · {formatDateTime(appendix.cancellation.at)} · {appendix.cancellation.reason}</Alert>}
    <ContractApprovalPanel key={appendix.id} user={user} contract={appendix} onRefresh={async () => update(await appendicesApi.get(code))}>
      {({ reviewAction, reviewNotice, reviewCard }) => <>
        {reviewNotice}
        {reviewAction && <div className="review-panel__actions">{reviewAction}</div>}
        {reviewCard}
      </>}
    </ContractApprovalPanel>
    <div ref={setLifecycleNotices} className="document-lifecycle__notices" />
    <DocumentLifecyclePanel key={code} code={code} actionTarget={lifecycleActions}
      noticeTarget={lifecycleNotices} onChanged={() => setRetry(n => n + 1)} />
    <div className="contract-layout contract-detail-layout">
      <div className="contract-card">
        <ContractSection title="1. Hợp đồng gốc"><div className="contract-customer-snapshot">
          <div><span>Mã hợp đồng</span><strong><Link className="contract-link" to={ROUTES.contractDetail(appendix.parent.code)}>{appendix.parent.code}</Link></strong></div>
          <div><span>Khách hàng</span><strong>{appendix.customerCode} · {appendix.parent.customerName}</strong></div>
          <div><span>Tên hợp đồng</span><strong>{appendix.parent.title}</strong></div>
          <div><span>Thời gian hiệu lực</span><strong>{formatDate(appendix.parent.effectiveFrom)} – {formatDate(appendix.parent.effectiveTo)}</strong></div>
        </div></ContractSection>
        <hr className="contract-divider" />
        <ContractSection title="2. Thông tin phụ lục"><dl className="contract-summary">
          <Summary label="Tên phụ lục" value={appendix.title} /><Summary label="Ngày bắt đầu hiệu lực" value={formatDate(appendix.effectiveFrom)} />
          <Summary label="Ngày kết thúc áp dụng" value={appendix.applicableUntil ? formatDate(appendix.applicableUntil) : `Áp dụng đến hết hiệu lực hợp đồng (${formatDate(appendix.resolvedApplicableUntil)})`} />
          <Summary label="Thời điểm tạo" value={formatDateTime(appendix.createdAt)} />
          <div className="contract-span-2"><dt>Lý do lập phụ lục</dt><dd className="appendix-detail__text">{appendix.reason || 'Chưa có thông tin'}</dd></div>
        </dl></ContractSection>
        <hr className="contract-divider" />
        <ContractSection title="3. Loại điều chỉnh"><div className="appendix-detail__tags">{appendix.adjustmentTypes.map(type => <StatusBadge key={type} label={ADJUSTMENT_LABELS[type]} tone="info" />)}</div></ContractSection>
        <hr className="contract-divider" />
        <ContractSection title="4. Nội dung điều chỉnh" description="Nội dung sau điều chỉnh thay thế khoản tương ứng của hợp đồng gốc kể từ ngày bắt đầu hiệu lực của phụ lục.">
          {appendix.adjustmentTypes.includes('extension') && <Adjustment title="Gia hạn hợp đồng" before={appendix.originalEndDate ? formatDate(appendix.originalEndDate) : null} after={appendix.newContractEndDate ? formatDate(appendix.newContractEndDate) : null} />}
          {appendix.adjustmentTypes.includes('services') && <div className="appendix-detail__adjustment"><h3>Điều chỉnh dịch vụ và khu vực</h3>{appendix.serviceChanges.length ? appendix.serviceChanges.map((change, index) => <dl className={`contract-summary appendix-detail__service appendix-detail__service--${change.operation}`} key={`${change.serviceCode}-${change.areaCode}-${index}`}>
            <Summary label="Dịch vụ · khu vực" value={`${change.serviceName ?? change.serviceCode}${change.areaCode ? ` · ${change.areaName ?? change.areaCode}` : ' · Không gắn khu vực'}`} />
            <Summary label="Thao tác" value={change.operation === 'add' ? '+ Bổ sung' : '− Loại bỏ'} />
          </dl>) : <p>Chưa có thay đổi dịch vụ.</p>}</div>}
          {appendix.adjustmentTypes.includes('terms') && <Adjustment title="Điều chỉnh điều khoản" before={appendix.termsBefore} after={appendix.termsAfter} />}
          {appendix.adjustmentTypes.includes('other') && <Adjustment title={appendix.otherName || 'Điều chỉnh khác'} before={appendix.otherBefore} after={appendix.otherAfter} />}
        </ContractSection>
      </div>
      <aside className="contract-layout__side">
        <section className="side-card"><h2 className="side-card__title">Thông tin quản lý</h2><p className="side-card__subtitle">Do hệ thống ghi nhận khi lưu hồ sơ.</p>
          <ManagementItem label="Mã phụ lục">{appendix.code}</ManagementItem><ManagementItem label="Loại hồ sơ">Phụ lục</ManagementItem><ManagementItem label="Trạng thái"><StatusBadge {...badge} /></ManagementItem>
          <ManagementItem label="Hợp đồng gốc"><Link className="contract-link" to={ROUTES.contractDetail(appendix.parent.code)}>{appendix.parent.code} · {appendix.parent.title}</Link></ManagementItem>
          <ManagementItem label="Người lập">{appendix.creatorName}</ManagementItem><ManagementItem label="Người phụ trách">{appendix.ownerName}</ManagementItem>
          <ManagementItem label="Thời điểm tạo">{formatDateTime(appendix.createdAt)}</ManagementItem><ManagementItem label="Cập nhật gần nhất">{formatDateTime(appendix.updatedAt)} · phiên bản {appendix.version}</ManagementItem>
        </section>
        <AppendixAttachments key={`${code}|${user.id}`} appendix={appendix} editable={editable} disabled={cancelOpen} onChange={update} onBusyChange={setAttachmentsBusy} />
        <section className="side-card"><h2 className="side-card__title">Tiến độ phê duyệt</h2>
          {!round ? <p className="side-card__subtitle">Chưa gửi trình duyệt.</p> : <><p className="side-card__subtitle">Lượt {round.no} · trình {formatDateTime(round.submittedAt)}{round.result === 'withdrawn' && ` · ${approvalRoundBadge(round).label}`}</p>
            <StepTimeline round={round} compact /></>}
        </section>
      </aside>
    </div>
    {submitCheck && <SubmitAppendixDialog appendix={appendix} check={submitCheck} onClose={() => setSubmitCheck(null)} onDone={next => { update(next); setSubmitCheck(null); setNotice('Gửi trình duyệt thành công'); }} onError={cause => void submitFailed(cause)} />}
    {resubmitOpen && <ResubmitAppendixDialog appendix={appendix} onClose={() => setResubmitOpen(false)} onDone={next => { update(next); setResubmitOpen(false); setNotice('Đã trình lại phụ lục sau khi rút'); }} />}
    {cancelOpen && <CancelAppendixDialog appendix={appendix} onClose={() => setCancelOpen(false)} onDone={next => { update(next); setCancelOpen(false); setNotice('Đã hủy phụ lục dự thảo'); }} />}
  </>;
}

function ManagementItem({ label, children }: { label: string; children: ReactNode }) {
  return <div className="side-card__item"><span className="side-card__label">{label}</span><span className="side-card__value">{children}</span></div>;
}
function Adjustment({ title, before, after }: { title: string; before: string | null; after: string | null }) {
  return <div className="appendix-detail__adjustment"><h3>{title}</h3><dl className="appendix-detail__comparison"><Summary label="Trước điều chỉnh" value={before || 'Chưa có thông tin'} /><Summary label="Sau điều chỉnh" value={after || 'Chưa có thông tin'} /></dl></div>;
}
function changeSummary(appendix: AppendixDetail) {
  return appendix.adjustmentTypes.map(type => {
    const label = type === 'other' ? appendix.otherName || ADJUSTMENT_LABELS.other : ADJUSTMENT_LABELS[type];
    if (type === 'services') return { type, label, lines: appendix.serviceChanges.map(c => `${c.operation === 'add' ? '+ Bổ sung' : '− Loại bỏ'}: ${c.serviceName ?? c.serviceCode}${c.areaCode ? ` · ${c.areaName ?? c.areaCode}` : ''}`) };
    const [before, after] = type === 'extension'
      ? [appendix.originalEndDate && formatDate(appendix.originalEndDate), appendix.newContractEndDate && formatDate(appendix.newContractEndDate)]
      : type === 'terms' ? [appendix.termsBefore, appendix.termsAfter] : [appendix.otherBefore, appendix.otherAfter];
    return { type, label, lines: [`Trước: ${before || 'Chưa có thông tin'}`, `Sau: ${after || 'Chưa có thông tin'}`] };
  });
}

function SubmitAppendixDialog({ appendix, check, onClose, onDone, onError }: { appendix: AppendixDetail; check: SubmitCheck; onClose: () => void; onDone: (next: AppendixDetail) => void; onError: (cause: unknown) => void }) {
  const [busy, setBusy] = useState(false);
  const key = useRef(crypto.randomUUID());
  const locked = useRef(false);
  async function confirm() {
    if (locked.current) return;
    locked.current = true; setBusy(true);
    try { onDone((await appendicesApi.submit(appendix.code, appendix.version, key.current)).appendix); }
    catch (cause) { onError(cause); }
    finally { locked.current = false; setBusy(false); }
  }
  return <Dialog title={check.resubmit ? 'Trình lại phụ lục?' : 'Gửi trình duyệt phụ lục?'} icon="workflow" tone="info" width={560} initialFocus="first" onClose={() => { if (!locked.current) onClose(); }}
    actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button><Button disabled={busy} onClick={() => void confirm()}>{busy ? 'Đang gửi…' : 'Xác nhận trình'}</Button></>}>
    <div className="dialog__body contract-dialog-summary">
      <dl>
        <div><dt>Mã phụ lục</dt><dd>{appendix.code}</dd></div>
        <div><dt>Hợp đồng gốc</dt><dd>{appendix.parent.code}</dd></div>
        <div><dt>Khách hàng</dt><dd>{appendix.customerName}</dd></div>
        <div><dt>Ngày hiệu lực</dt><dd>{formatDate(appendix.effectiveFrom)}</dd></div>
        <div><dt>Tuyến duyệt</dt><dd>Trưởng phòng Kinh doanh → Pháp chế → Ban Giám đốc</dd></div>
        <div><dt>Bước đầu giao cho</dt><dd>{check.salesReviewer} ({STEP_LABELS.sales})</dd></div>
        {changeSummary(appendix).map(change => <div key={change.type}><dt>{change.label}</dt><dd className="appendix-detail__text">{change.lines.join('\n')}</dd></div>)}
      </dl>
      <p>{check.resubmit
        ? 'Hệ thống tạo lượt duyệt mới bắt đầu lại từ Trưởng phòng Kinh doanh; kết quả các lượt trước được giữ trong lịch sử.'
        : 'Sau khi trình, phụ lục chuyển sang Đã trình và không được chỉnh sửa trực tiếp. Hợp đồng gốc giữ nguyên.'}</p>
    </div>
  </Dialog>;
}

function ResubmitAppendixDialog({ appendix, onClose, onDone }: { appendix: AppendixDetail; onClose: () => void; onDone: (next: AppendixDetail) => void }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const key = useRef(crypto.randomUUID());
  const locked = useRef(false);
  async function confirm() {
    if (locked.current) return;
    locked.current = true; setBusy(true); setError('');
    try { const result = await appendicesApi.resubmitWithdrawn(appendix.code, appendix.version, key.current); onDone(result.appendix); }
    catch (cause) { setError(cause instanceof ApiError && cause.code === 'MISSING' ? 'Bổ sung ít nhất một tệp phụ lục hoặc tài liệu căn cứ trước khi trình lại.'
      : cause instanceof ApiError && cause.code === 'APPENDIX_REVIEW_RUNNING' ? 'Hợp đồng đang có phụ lục khác trong quy trình duyệt.' : documentErrorMessage(cause)); }
    finally { locked.current = false; setBusy(false); }
  }
  return <Dialog title="Trình lại phụ lục sau khi rút?" onClose={() => { if (!busy) onClose(); }} actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Đóng</Button><Button disabled={busy} onClick={() => void confirm()}>{busy ? 'Đang trình…' : 'Xác nhận trình lại'}</Button></>}>
    <div className="dialog__body"><p>{appendix.code} · {appendix.title}</p><p>Tạo lượt duyệt mới từ Trưởng phòng Kinh doanh. Nội dung và tài liệu của lượt đã rút được giữ nguyên trong lịch sử.</p>
      {error && <Alert tone="danger" title="Chưa thể trình lại">{error}</Alert>}</div>
  </Dialog>;
}

function CancelAppendixDialog({ appendix, onClose, onDone }: { appendix: AppendixDetail; onClose: () => void; onDone: (next: AppendixDetail) => void }) {
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [fieldError, setFieldError] = useState('');
  const keys = useRef(new Map<string, string>());
  const locked = useRef(false);
  const active = useRef(true);
  useEffect(() => { active.current = true; return () => { active.current = false; }; }, []);
  async function confirm() {
    if (locked.current) return;
    const text = reason.trim();
    if (!text) { setFieldError('Vui lòng nhập lý do hủy.'); return; }
    const payload = JSON.stringify([appendix.code, appendix.version, text]);
    let key = keys.current.get(payload);
    if (!key) { key = crypto.randomUUID(); keys.current.set(payload, key); }
    locked.current = true; setBusy(true); setError(''); setFieldError('');
    try { const result = await appendicesApi.cancel(appendix.code, appendix.version, text, key); if (active.current) onDone(result.appendix); }
    catch (cause) { if (active.current) { setError(documentErrorMessage(cause)); setFieldError(documentFieldErrors(cause).reason || ''); } }
    finally { locked.current = false; if (active.current) setBusy(false); }
  }
  return <Dialog title="Hủy phụ lục dự thảo?" icon="x-circle" tone="danger" initialFocus="first" onClose={() => { if (!locked.current) onClose(); }} actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Không</Button><Button variant="danger" disabled={busy} onClick={() => void confirm()}>{busy ? 'Đang hủy…' : 'Xác nhận hủy'}</Button></>}>
    <div className="dialog__body appendix-cancel">
      <div className="contract-customer-snapshot appendix-cancel__identity"><div><span>Mã phụ lục</span><strong>{appendix.code}</strong></div><div><span>Tên phụ lục</span><strong>{appendix.title}</strong></div><div><span>Hợp đồng gốc</span><strong>{appendix.parent.code} · {appendix.parent.title}</strong></div></div>
      <Alert tone="warning" title="Hồ sơ bị hủy sẽ không thể tiếp tục chỉnh sửa hoặc trình duyệt">Hồ sơ chuyển sang Đã hủy; lý do, người hủy và thời điểm hủy được lưu lại.</Alert>
      {error && <Alert tone="danger" title="Chưa thể hủy phụ lục">{error}</Alert>}
      <TextAreaField label="Lý do hủy" required value={reason} onChange={event => { setReason(event.target.value); setFieldError(''); }} disabled={busy} error={fieldError} rows={3} maxLength={2000} />
      <p className="side-card__subtitle">Lý do được lưu cùng người hủy và thời điểm hủy.</p>
    </div>
  </Dialog>;
}
