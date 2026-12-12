import { useEffect, useRef, useState, type FormEvent, type MouseEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useUnsavedChanges } from '@/app/providers/SessionProvider';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES, type SigningKind } from '@/constants/routes';
import { SIGNING_NOUN } from '../utils/contractStatus';
import { ApiError } from '../api/contractHttp';
import { signingApi } from '../api/signingApi';
import { ContractUnavailable } from '../components/ContractDetailParts';
import { ContractSection } from '../components/ContractFormParts';
import { SigningDocumentSummary } from '../components/SigningDocumentSummary';
import type { SigningFormOptions, SigningSummary, StartSigningRequest } from '../types/signing';
import { documentBadge, documentErrorMessage, documentFieldErrors } from '../utils/documentPresentation';
import { readSigningSnapshot } from '../utils/signingSnapshot';
import './Contracts.css';
import './Signing.css';

type Inputs = Omit<StartSigningRequest, 'baseVersion'>;
const EMPTY: Inputs = { companySignerId: '', customerSignerName: '', customerSignerTitle: '', customerSignerEmail: '' };
const FORM_ID = 'create-signing-form';
const activeSession = (sessions: SigningSummary[]) => sessions.find(session => ['PendingSend', 'Signing', 'Succeeded'].includes(session.status));

export function SigningCreatePage({ kind = 'contract' }: { kind?: SigningKind }) {
  const { code = '' } = useParams();
  const navigate = useNavigate();
  const { can, user } = useAuth();
  const [options, setOptions] = useState<SigningFormOptions | null>(null);
  const [values, setValues] = useState<Inputs>(EMPTY);
  const [baseline, setBaseline] = useState('');
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<unknown>(null);
  const [existing, setExisting] = useState<SigningSummary | undefined>();
  const [error, setError] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [submitting, setSubmitting] = useState(false);
  const [conflict, setConflict] = useState(false);
  const [blocked, setBlocked] = useState(false);
  const [confirm, setConfirm] = useState<'leave' | 'reload' | null>(null);
  const [leaveTarget, setLeaveTarget] = useState('');
  const [reload, setReload] = useState(0);
  const request = useRef({ payload: '', key: '' });
  const inFlight = useRef(false);
  const activeTarget = `${kind}|${code}|${user?.id}`;
  const target = useRef(activeTarget); target.current = activeTarget;
  const mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  const formRef = useRef<HTMLFormElement>(null);
  const dirty = Boolean(baseline && JSON.stringify(values) !== baseline);
  const appendix = kind === 'appendix';
  const detail = appendix ? ROUTES.appendixDetail(code) : kind === 'exit' ? ROUTES.contractExit(code) : ROUTES.contractDetail(code);
  const noun = SIGNING_NOUN[kind];
  useUnsavedChanges(dirty ? `Gửi ký ${noun} – ${code}` : null);

  useEffect(() => {
    if (!dirty) return;
    function warn(event: BeforeUnloadEvent) {
      event.preventDefault();
      event.returnValue = '';
    }
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  useEffect(() => {
    const controller = new AbortController();
    inFlight.current = false; setSubmitting(false); setBaseline('');
    setConfirm(null); request.current = { payload: '', key: '' };
    setLoading(true); setLoadError(null); setOptions(null); setError(''); setErrors({}); setExisting(undefined); setConflict(false); setBlocked(false);
    void Promise.all([signingApi.formOptions(code, controller.signal), signingApi.list(code, controller.signal)]).then(([data, sessions]) => {
      if (controller.signal.aborted) return;
      const preferredSigner = data.companySigners.find(signer => signer.id === data.defaultCompanySignerId);
      const initial: Inputs = {
        companySignerId: preferredSigner?.id ?? (data.companySigners.length === 1 ? data.companySigners[0].id : ''),
        customerSignerName: data.customerSigner.name,
        customerSignerTitle: data.customerSigner.title,
        customerSignerEmail: data.customerSigner.email,
      };
      setOptions(data); setValues(initial); setBaseline(JSON.stringify(initial)); setExisting(activeSession(sessions));
    }).catch(error => { if (!controller.signal.aborted) setLoadError(error); }).finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [code, kind, reload]);

  function reloadData() { setConfirm(null); setReload(value => value + 1); }
  function leave(target: string) {
    if (submitting) return;
    if (dirty) { setLeaveTarget(target); setConfirm('leave'); }
    else navigate(target);
  }
  function guardLink(event: MouseEvent<HTMLAnchorElement>, target: string) {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    leave(target);
  }
  function change(field: keyof Inputs, value: string) { setValues(previous => ({ ...previous, [field]: value })); setErrors(previous => ({ ...previous, [field]: '' })); }
  function focusError() { window.requestAnimationFrame(() => formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()); }
  const approved = options?.status.toLowerCase() === 'approved';
  const snapshotOwnerId = options ? readSigningSnapshot(options.snapshot).ownerId : '';
  const owner = Boolean(user && snapshotOwnerId && user.id.toLowerCase() === snapshotOwnerId.toLowerCase());
  const allowed = can('contracts.create') && owner && approved && !existing && !blocked && !conflict;
  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!options || !allowed || inFlight.current) return;
    const nextErrors: Record<string, string> = {};
    if (!values.companySignerId || !options.companySigners.some(signer => signer.id === values.companySignerId)) nextErrors.companySignerId = 'Chọn người có thẩm quyền ký phía doanh nghiệp.';
    if (!values.customerSignerName.trim()) nextErrors.customerSignerName = 'Nhập họ tên người đại diện.';
    if (!values.customerSignerTitle.trim()) nextErrors.customerSignerTitle = 'Nhập chức danh người đại diện.';
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(values.customerSignerEmail.trim())) nextErrors.customerSignerEmail = 'Nhập địa chỉ email hợp lệ.';
    setErrors(nextErrors); setError('');
    if (Object.keys(nextErrors).length) { setError('Vui lòng kiểm tra các thông tin người ký được đánh dấu.'); focusError(); return; }
    const payload: StartSigningRequest = { baseVersion: options.version, companySignerId: values.companySignerId, customerSignerName: values.customerSignerName.trim(), customerSignerTitle: values.customerSignerTitle.trim(), customerSignerEmail: values.customerSignerEmail.trim() };
    const serialized = JSON.stringify(payload);
    if (request.current.payload !== serialized) request.current = { payload: serialized, key: crypto.randomUUID() };
    inFlight.current = true; setSubmitting(true);
    const requestedTarget = activeTarget;
    const valid = () => mounted.current && target.current === requestedTarget;
    try {
      const sessions = await signingApi.list(code);
      if (!valid()) return;
      const session = activeSession(sessions);
      if (session) { setExisting(session); return; }
      const result = await signingApi.start(code, payload, request.current.key);
      if (!valid()) return;
      setBaseline(JSON.stringify(values));
      navigate(ROUTES.signingProgress(code, kind), { replace: true, state: { sent: true, sessionId: result.id } });
    } catch (error) {
      if (!valid()) return;
      setError(documentErrorMessage(error)); setErrors(documentFieldErrors(error));
      if (error instanceof ApiError) {
        if (['CONFLICT', 'VERSION_MISMATCH'].includes(error.code)) setConflict(true);
        if (['NOT_OWNER', 'FORBIDDEN', 'SIGNING_REQUIRES_APPROVED', 'STATUS'].includes(error.code)) setBlocked(true);
        if (error.code === 'SIGNING_ALREADY_EXISTS') {
          try { const sessions = await signingApi.list(code); if (valid()) setExisting(activeSession(sessions)); } catch { /* Original error remains visible. */ }
        }
      }
      focusError();
    } finally { if (valid()) { inFlight.current = false; setSubmitting(false); } }
  }

  if (loading) return <div className="contract-card" role="status" aria-live="polite">Đang tải hồ sơ gửi ký…</div>;
  if (!options) return <ContractUnavailable code={code} kind={loadError instanceof ApiError && loadError.status === 403 ? 'forbidden' : loadError instanceof ApiError && loadError.status === 404 ? 'not-found' : 'error'} onRetry={() => setReload(value => value + 1)} backTo={detail} backLabel="Quay lại hồ sơ" />;
  const preview = readSigningSnapshot(options.snapshot);
  const badge = documentBadge(options.status);
  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn"><Link to={ROUTES.contracts} onClick={event => guardLink(event, ROUTES.contracts)}>Hợp đồng</Link><span className="breadcrumb__separator">/</span>{appendix && preview.parentCode && <><Link to={ROUTES.contractDetail(preview.parentCode)} onClick={event => guardLink(event, ROUTES.contractDetail(preview.parentCode))}>{preview.parentCode}</Link><span className="breadcrumb__separator">/</span></>}<Link to={detail} onClick={event => guardLink(event, detail)}>{code}</Link><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Gửi ký</span></nav>
    <div className="page-header"><div className="page-header__title"><h1>Gửi ký {noun}</h1><p>{code} · Trường có dấu * là bắt buộc. Nội dung hồ sơ chỉ đọc.</p></div><div className="page-header__actions"><Button variant="secondary" disabled={submitting} onClick={() => leave(detail)}>Hủy</Button>{existing ? <Button disabled={submitting} onClick={() => leave(ROUTES.signingProgress(code, kind))}>Theo dõi ký kết</Button> : <Button type="submit" form={FORM_ID} disabled={submitting || !allowed || options.companySigners.length === 0}>{submitting ? 'Đang gửi yêu cầu…' : 'Gửi yêu cầu ký'}</Button>}</div></div>
    {error && <Alert tone="danger" title="Chưa thể gửi yêu cầu ký" action={conflict ? <button className="alert__link" type="button" onClick={() => dirty ? setConfirm('reload') : reloadData()}>Tải lại hồ sơ</button> : undefined}>{error}</Alert>}
    {existing && <Alert tone="info" title="Hồ sơ đã có phiên ký">Mở quá trình ký kết để xem trạng thái phiên ký hiện tại.</Alert>}
    {!approved && !existing && <Alert tone="warning" title="Hồ sơ chưa sẵn sàng gửi ký">Chỉ hồ sơ đã được phê duyệt mới có thể gửi ký.</Alert>}
    {!can('contracts.create') && <Alert tone="warning" title="Bạn không có quyền gửi ký">Liên hệ người phụ trách hồ sơ để thực hiện yêu cầu ký.</Alert>}
    {can('contracts.create') && !owner && <Alert tone="warning" title="Chỉ người phụ trách hồ sơ được gửi ký">Liên hệ người phụ trách hồ sơ để thực hiện yêu cầu ký.</Alert>}
    <div className="contract-layout"><form id={FORM_ID} ref={formRef} className="contract-card contract-form" onSubmit={send} noValidate aria-busy={submitting}>
      <SigningDocumentSummary options={options} kind={appendix ? 'appendix' : 'contract'} />
      <hr className="contract-divider" />
      <ContractSection title="5. Người ký phía doanh nghiệp" description="Chọn người có thẩm quyền ký phía doanh nghiệp."><SelectField label="Người ký phía doanh nghiệp" required options={options.companySigners.map(signer => ({ value: signer.id, label: `${signer.name}${signer.email ? ` · ${signer.email}` : ''}` }))} placeholder="Chọn người ký phía doanh nghiệp" value={values.companySignerId} onChange={value => change('companySignerId', value)} disabled={submitting || !allowed} error={errors.companySignerId} />{options.companySigners.length === 0 && <p className="signing-field-hint">Chưa có người ký đủ điều kiện. Vui lòng liên hệ quản trị hệ thống.</p>}</ContractSection>
      <hr className="contract-divider" />
      <ContractSection title="6. Người ký phía khách hàng" description="Nhập thông tin người đại diện nhận yêu cầu ký."><div className="contract-grid"><InputField label="Họ tên người đại diện" required value={values.customerSignerName} onChange={event => change('customerSignerName', event.target.value)} disabled={submitting || !allowed} error={errors.customerSignerName} maxLength={200} /><InputField label="Chức danh" required value={values.customerSignerTitle} onChange={event => change('customerSignerTitle', event.target.value)} disabled={submitting || !allowed} error={errors.customerSignerTitle} maxLength={200} /><div className="contract-span-2"><InputField label="Email nhận yêu cầu ký" type="email" required value={values.customerSignerEmail} onChange={event => change('customerSignerEmail', event.target.value)} disabled={submitting || !allowed} error={errors.customerSignerEmail} maxLength={254} /></div></div><p className="signing-field-hint">Yêu cầu ký được gửi qua email này.</p></ContractSection>
    </form><aside className="contract-layout__side"><section className="side-card"><h2 className="side-card__title">Thông tin quản lý</h2><p className="side-card__subtitle">Hồ sơ cần ký.</p><div className="side-card__item"><span className="side-card__label">{appendix ? 'Mã phụ lục' : 'Mã hợp đồng'}</span><span className="side-card__value">{code}</span></div><div className="side-card__item"><span className="side-card__label">Trạng thái</span><StatusBadge label={badge.label} tone={badge.tone} /></div><div className="side-card__item"><span className="side-card__label">Phiên bản hồ sơ</span><span className="side-card__value">v{options.version}</span></div></section><section className="side-card"><h2 className="side-card__title">Kiểm tra khi gửi yêu cầu ký</h2><ul className="side-card__notes"><li>Quyền ký kết và người phụ trách hồ sơ.</li><li>{appendix ? 'Phụ lục đã được phê duyệt; hợp đồng gốc còn đủ điều kiện.' : 'Hồ sơ đang ở trạng thái đã phê duyệt.'}</li><li>Thông tin người ký đầy đủ, email hợp lệ.</li></ul></section><section className="side-card"><h2 className="side-card__title">Quy trình ký</h2><ul className="side-card__notes"><li>Yêu cầu được chuyển tới người ký phía khách hàng trước.</li><li>Phía doanh nghiệp ký sau khi khách hàng hoàn tất.</li><li>Theo dõi trạng thái gửi email và kết quả tại quá trình ký kết.</li></ul></section></aside></div>
    {confirm && <Dialog title={confirm === 'leave' ? 'Rời biểu mẫu gửi ký?' : 'Tải lại hồ sơ mới nhất?'} initialFocus="first" onClose={() => setConfirm(null)} actions={<><Button variant="secondary" onClick={() => setConfirm(null)}>Tiếp tục nhập</Button><Button variant="danger" onClick={() => confirm === 'leave' ? navigate(leaveTarget || detail) : reloadData()}>{confirm === 'leave' ? 'Rời biểu mẫu' : 'Tải lại hồ sơ'}</Button></>}><p className="dialog__body">Thông tin người ký đã thay đổi sẽ không được giữ lại.</p></Dialog>}
  </>;
}
