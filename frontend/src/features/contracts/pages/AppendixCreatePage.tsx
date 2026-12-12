import { cloneElement, useEffect, useRef, useState, type FormEvent, type MouseEvent } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { renewalsApi } from '../api/renewalsApi';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useFormDraft } from '@/hooks/useFormDraft';
import { todayIso } from '@/utils/format';
import { appendicesApi } from '../api/appendicesApi';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { ApiError } from '../api/contractHttp';
import { AppendixFormFields, type AppendixServiceOptionsState } from '../components/AppendixFormParts';
import { validateAppendixServiceChanges } from '../utils/appendixServiceChoices';
import { ContractUnavailable } from '../components/ContractDetailParts';
import { useAppendixDraftForm } from '../hooks/useAppendixDraftForm';
import type { AppendixDraft, AppendixFormOptions } from '../types/appendix';
import { EMPTY_APPENDIX_DRAFT, appendixExtensionBase, normalizeAppendixDraft, validateAppendixDraft } from '../utils/appendixValidation';
import { documentErrorMessage, documentFieldErrors } from '../utils/documentPresentation';
import './Contracts.css';

type Load = { kind: 'loading' } | { kind: 'ok'; options: AppendixFormOptions } | { kind: 'forbidden' | 'not-found' | 'error'; error: unknown };
const FORM_ID = 'create-appendix-form';
type RenewalPrefill = { code: string; version: number; newEndDate: string; adjustPrice: boolean; adjustTerms: boolean; note: string | null };
export function AppendixCreatePage() {
  const { parentCode = '' } = useParams();
  const { user } = useAuth();
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setLoad({ kind: 'loading' });
    appendicesApi.options(parentCode, controller.signal).then(options => {
      if (!controller.signal.aborted) setLoad({ kind: 'ok', options });
    }).catch(error => {
      if (!controller.signal.aborted) setLoad({ kind: error instanceof ApiError && error.status === 403 ? 'forbidden' : error instanceof ApiError && error.status === 404 ? 'not-found' : 'error', error });
    });
    return () => controller.abort();
  }, [parentCode, retry, user?.id]);
  const breadcrumb = <nav className="breadcrumb" aria-label="Đường dẫn"><Link to={ROUTES.contracts}>Hợp đồng</Link><span className="breadcrumb__separator">/</span><Link to={ROUTES.contractDetail(parentCode)}>{parentCode}</Link><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Thêm phụ lục</span></nav>;
  if (!user) return null;
  if (load.kind === 'loading') return <>{breadcrumb}<p className="contract-loading" role="status">Đang tải thông tin hợp đồng gốc…</p></>;
  if (load.kind !== 'ok') return <>{breadcrumb}<Alert tone="danger" title="Chưa thể tạo phụ lục">{documentErrorMessage(load.error)}</Alert><ContractUnavailable kind={load.kind} code={parentCode} onRetry={load.kind === 'error' ? () => setRetry(n => n + 1) : undefined} /></>;
  return <CreateForm key={parentCode} options={load.options} owner={user.fullName} canCreate={user.permissions.has('contracts.create')} breadcrumb={breadcrumb} reload={() => setRetry(n => n + 1)} />;
}

function CreateForm({ options, owner, canCreate, breadcrumb, reload }: { options: AppendixFormOptions; owner: string; canCreate: boolean; breadcrumb: JSX.Element; reload: () => void }) {
  const navigate = useNavigate();
  const renewal = (useLocation().state as { renewal?: RenewalPrefill } | null)?.renewal;
  const [blank] = useState<AppendixDraft>(() => ({
    ...EMPTY_APPENDIX_DRAFT, extensionBaseEndDate: appendixExtensionBase(options).value,
    ...(renewal && {
      title: `Gia hạn hợp đồng ${options.parent.code}`,
      effectiveFrom: appendixExtensionBase(options).value ?? '',
      reason: `Gia hạn theo đề xuất ${renewal.code}${renewal.note ? `: ${renewal.note}` : ''}`,
      adjustmentTypes: ['extension', ...(renewal.adjustTerms ? ['terms' as const] : []), ...(renewal.adjustPrice ? ['other' as const] : [])],
      newContractEndDate: renewal.newEndDate,
      otherName: renewal.adjustPrice ? 'Đơn giá' : null,
    }),
  }));
  const form = useAppendixDraftForm(blank);
  const formRef = useRef<HTMLFormElement>(null);
  const request = useRef<{ payload: string; key: string } | null>(null);
  const inFlight = useRef(false);
  const [saving, setSaving] = useState(false);
  const [serviceOptions, setServiceOptions] = useState<AppendixServiceOptionsState>({ at: null, loading: true, error: null, baseline: null });
  const [failure, setFailure] = useState<{ message: string; conflict: boolean } | null>(null);
  const [leave, setLeave] = useState<'cancel' | 'reload' | null>(null);
  const destination = useRef<string | null>(null);
  const parentAllowed = ['approved', 'signing', 'signed', 'active'].includes(options.parent.status.toLowerCase());
  const disabled = saving || !canCreate || !parentAllowed;
  const [formStore] = useState(() => draftStore<AppendixDraft>(draftKeys.newAppendix(options.parent.code)));
  const autosave = useFormDraft({
    store: canCreate ? formStore : null,
    value: form.draft,
    dirty: form.dirty,
    enabled: !saving,
    onRestore: form.setDraft,
    onReset: () => form.reset(blank),
  });
  const serviceBlocked = form.draft.adjustmentTypes.includes('services') && (serviceOptions.at !== (form.draft.effectiveFrom || todayIso()) || serviceOptions.loading || !!serviceOptions.error || !serviceOptions.baseline);
  const back = () => navigate(destination.current ?? ROUTES.contractDetail(options.parent.code));
  function focusError() { window.requestAnimationFrame(() => formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()); }
  async function save(event?: FormEvent<HTMLFormElement>) {
    event?.preventDefault();
    if (inFlight.current || disabled) return;
    if (serviceBlocked) { setFailure({ message: 'Danh sách dịch vụ đang áp dụng chưa tải xong hoặc tải lỗi. Chờ tải xong rồi lưu lại.', conflict: false }); return; }
    form.setAttempted(true); form.setServerErrors({}); setFailure(null);
    if (Object.keys(validateAppendixDraft(form.draft)).length) { setFailure({ message: 'Bổ sung hoặc sửa các trường được đánh dấu trước khi lưu.', conflict: false }); focusError(); return; }
    if (form.draft.adjustmentTypes.includes('services')) {
      const error = validateAppendixServiceChanges(form.draft.serviceChanges, serviceOptions.baseline, options, { effectiveFrom: form.draft.effectiveFrom, applicableUntil: form.draft.applicableUntil });
      if (error) { form.setServerErrors({ serviceChanges: error }); setFailure({ message: error, conflict: false }); focusError(); return; }
    }
    const draft = normalizeAppendixDraft(form.draft);
    const payload = JSON.stringify({ baseVersion: options.parent.version, draft });
    if (!request.current || request.current.payload !== payload) request.current = { payload, key: crypto.randomUUID() };
    inFlight.current = true; setSaving(true);
    try {
      await autosave.flush();
      const result = await appendicesApi.create(options.parent.code, options.parent.version, draft, request.current.key);
      if (renewal) await renewalsApi.linkAppendix(renewal.code, renewal.version, result.appendix.code).catch(() => undefined);
      autosave.done();
      form.reset(form.draft);
      navigate(ROUTES.appendixDetail(result.appendix.code), { replace: true, state: { created: true, replayed: result.replayed } });
    } catch (error) {
      form.setServerErrors(documentFieldErrors(error));
      setFailure({ message: documentErrorMessage(error), conflict: error instanceof ApiError && ['CONFLICT', 'EXTENSION_BASE_CHANGED', 'VERSION_MISMATCH'].includes(error.code) });
      focusError();
    } finally { inFlight.current = false; setSaving(false); }
  }
  return <>
    {cloneElement(breadcrumb, { onClick: (event: MouseEvent<HTMLElement>) => {
      const anchor = (event.target as HTMLElement).closest('a');
      if (anchor && form.dirty) { event.preventDefault(); destination.current = anchor.pathname; setLeave('cancel'); }
    } })}
    <div className="page-header"><div className="page-header__title"><h1>Tạo phụ lục hợp đồng</h1><p>{options.parent.code} · Phụ lục mới · Trường có dấu * là bắt buộc. Hợp đồng gốc chỉ đọc và không bị thay đổi.</p></div><div className="page-header__actions"><DraftNote draft={autosave} /><Button variant="secondary" disabled={saving} onClick={() => { destination.current = null; if (form.dirty) setLeave('cancel'); else back(); }}>Hủy</Button><Button type="submit" form={FORM_ID} disabled={disabled}>{saving ? 'Đang lưu…' : 'Lưu nháp'}</Button></div></div>
    <DraftBanner draft={autosave} disabled={saving} />
    {(!canCreate || !parentAllowed) && <Alert tone="warning" title="Chưa thể tạo phụ lục">Tài khoản hoặc trạng thái hợp đồng gốc không còn cho phép tạo phụ lục.</Alert>}
    {failure && <Alert tone="danger" title="Chưa thể lưu phụ lục" action={failure.conflict ? <button type="button" className="alert__link" disabled={saving} onClick={() => form.dirty ? setLeave('reload') : reload()}>Tải lại dữ liệu mới nhất</button> : <button type="button" className="alert__link" disabled={saving} onClick={() => void save()}>Thử lại</button>}>{failure.message} Nội dung đã nhập được giữ nguyên.</Alert>}
    <div className="contract-layout"><form id={FORM_ID} ref={formRef} className="contract-card contract-form appendix-form" noValidate aria-busy={saving} onSubmit={event => void save(event)}><AppendixFormFields draft={form.draft} setField={form.setField} errors={form.errors} options={options} disabled={disabled} onServiceOptionsStateChange={setServiceOptions} /></form>
      <aside className="contract-layout__side"><section className="side-card"><h2 className="side-card__title">Thông tin quản lý</h2><p className="side-card__subtitle">Hệ thống ghi nhận khi lưu nháp.</p><div className="side-card__item"><span className="side-card__label">Mã phụ lục</span><span className="side-card__value">Hệ thống cấp khi lưu</span></div><div className="side-card__item"><span className="side-card__label">Trạng thái</span><StatusBadge label="Nháp" tone="neutral" /></div><div className="side-card__item"><span className="side-card__label">Người phụ trách</span><span className="side-card__value">{owner}</span></div><div className="side-card__item"><span className="side-card__label">Hợp đồng gốc</span><Link to={ROUTES.contractDetail(options.parent.code)} onClick={event => { if (form.dirty) { event.preventDefault(); destination.current = null; setLeave('cancel'); } }}>{options.parent.code}</Link></div></section>
      <section className="side-card contract-attachment-locked"><div className="contract-side-title"><h2 className="side-card__title">Tệp đính kèm</h2><Icon name="lock" size={16} /></div><p>Bổ sung được sau khi phụ lục đã lưu và có mã định danh.</p><button type="button" className="file-upload__button" disabled>+ Tải tệp lên</button></section>
      <section className="side-card"><h2 className="side-card__title">Kiểm tra khi lưu</h2><ul className="side-card__notes"><li>Quyền tạo phụ lục và trạng thái hợp đồng gốc.</li><li>Dữ liệu hợp lệ theo từng loại điều chỉnh.</li><li>Kiểm tra xung đột hiệu lực, gia hạn và dịch vụ giữa các phụ lục.</li></ul></section></aside>
    </div>
    {leave && <Dialog title={leave === 'reload' ? 'Tải lại dữ liệu hợp đồng?' : 'Rời biểu mẫu tạo phụ lục?'} width={480} initialFocus="first" onClose={() => setLeave(null)} actions={<><Button variant="secondary" onClick={() => setLeave(null)}>Tiếp tục nhập</Button><Button variant="danger" onClick={() => { if (leave === 'reload') void autosave.discard().then(reload); else back(); }}>{leave === 'reload' ? 'Bỏ thay đổi và tải lại' : 'Rời biểu mẫu'}</Button></>}><p className="dialog__body">{leave === 'reload' ? 'Nội dung đã nhập chưa được lưu. Tiếp tục thao tác sẽ bỏ các thay đổi này.' : 'Thông tin đã nhập được giữ trong bản nháp của bạn; mở lại Thêm phụ lục để tiếp tục. Hệ thống chưa tạo phụ lục.'}</p></Dialog>}
  </>;
}
