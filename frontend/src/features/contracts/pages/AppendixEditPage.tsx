import { useEffect, useRef, useState, type FormEvent, type MouseEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useFormDraft } from '@/hooks/useFormDraft';
import { formatDate, formatDateTime, todayIso } from '@/utils/format';
import { appendicesApi } from '../api/appendicesApi';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { ApiError } from '../api/contractHttp';
import { AppendixAttachments } from '../components/AppendixAttachments';
import { AppendixFormFields, type AppendixServiceOptionsState } from '../components/AppendixFormParts';
import { validateAppendixServiceChanges } from '../utils/appendixServiceChoices';
import { ContractUnavailable } from '../components/ContractDetailParts';
import { useAppendixDraftForm } from '../hooks/useAppendixDraftForm';
import type { AppendixDetail, AppendixDraft, AppendixFormOptions } from '../types/appendix';
import { normalizeAppendixDraft, validateAppendixDraft } from '../utils/appendixValidation';
import { ADJUSTMENT_LABELS, documentBadge, documentErrorMessage, documentFieldErrors } from '../utils/documentPresentation';
import './Contracts.css';

type Load = { kind: 'loading' } | { kind: 'ok'; appendix: AppendixDetail; options: AppendixFormOptions } | { kind: 'forbidden' | 'not-found' | 'error'; error: unknown };
const FORM_ID = 'edit-appendix-form';
function toDraft(appendix: AppendixDetail, options: AppendixFormOptions): AppendixDraft {
  return { title: appendix.title, adjustmentTypes: [...appendix.adjustmentTypes], effectiveFrom: appendix.effectiveFrom,
    applicableUntil: appendix.applicableUntil, reason: appendix.reason,
    extensionBaseEndDate: appendix.originalEndDate ?? options.currentEffectiveEndDate,
    newContractEndDate: appendix.newContractEndDate, serviceChanges: appendix.serviceChanges.map(row => ({ ...row })),
    termsBefore: appendix.termsBefore, termsAfter: appendix.termsAfter, otherName: appendix.otherName, otherBefore: appendix.otherBefore, otherAfter: appendix.otherAfter };
}
export function AppendixEditPage() {
  const { code = '' } = useParams();
  const { user } = useAuth();
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setLoad({ kind: 'loading' });
    void (async () => {
      try {
        const appendix = await appendicesApi.get(code, controller.signal);
        const options = await appendicesApi.options(appendix.parent.code, controller.signal);
        if (!controller.signal.aborted) setLoad({ kind: 'ok', appendix, options });
      } catch (error) {
        if (!controller.signal.aborted) setLoad({ kind: error instanceof ApiError && error.status === 403 ? 'forbidden' : error instanceof ApiError && error.status === 404 ? 'not-found' : 'error', error });
      }
    })();
    return () => controller.abort();
  }, [code, retry, user?.id]);
  if (!user) return null;
  if (load.kind === 'loading') return <p className="contract-loading" role="status">Đang tải phụ lục…</p>;
  if (load.kind !== 'ok') return <><Alert tone="danger" title="Chưa thể chỉnh sửa phụ lục">{documentErrorMessage(load.error)}</Alert><ContractUnavailable kind={load.kind} code={code} onRetry={load.kind === 'error' ? () => setRetry(n => n + 1) : undefined} /></>;
  if (!load.appendix.availableActions.edit || load.appendix.ownerId !== user.id || !user.permissions.has('contracts.create')) return <div className="contract-card contract-not-found"><h1>Không thể chỉnh sửa phụ lục</h1><p>Quyền, người phụ trách hoặc trạng thái hiện tại không cho phép chỉnh sửa hồ sơ này.</p><ButtonLink variant="secondary" to={ROUTES.appendixDetail(code)}>Về chi tiết phụ lục</ButtonLink></div>;
  return <EditForm key={`${code}-${retry}`} initial={load.appendix} options={load.options} reload={() => setRetry(n => n + 1)} />;
}

function EditForm({ initial, options, reload }: { initial: AppendixDetail; options: AppendixFormOptions; reload: () => void }) {
  const navigate = useNavigate();
  const original = useRef(toDraft(initial, options));
  const form = useAppendixDraftForm(original.current);
  const [record, setRecord] = useState(initial);
  const [saving, setSaving] = useState(false);
  const [serviceOptions, setServiceOptions] = useState<AppendixServiceOptionsState>({ at: null, loading: true, error: null, baseline: null });
  const [attachmentsBusy, setAttachmentsBusy] = useState(false);
  const [failure, setFailure] = useState<{ message: string; conflict: boolean } | null>(null);
  const [leave, setLeave] = useState<'cancel' | 'reload' | null>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const request = useRef<{ payload: string; key: string } | null>(null);
  const inFlight = useRef(false);
  const destination = useRef(ROUTES.appendixDetail(record.code));
  const versionRef = useRef(record.version);
  versionRef.current = record.version;
  const [formStore] = useState(() => draftStore<AppendixDraft>(draftKeys.editAppendix(initial.code), () => versionRef.current));
  const autosave = useFormDraft({
    store: formStore,
    value: form.draft,
    dirty: form.dirty,
    enabled: !saving,
    onRestore: form.setDraft,
    onReset: () => form.setDraft(original.current),
  });
  const changedKeys = (Object.keys(form.draft) as (keyof AppendixDraft)[]).filter(key => JSON.stringify(form.draft[key]) !== JSON.stringify(original.current[key]));
  const badge = documentBadge(record.status);
  const disabled = saving || attachmentsBusy || !record.availableActions.edit;
  const serviceBlocked = form.draft.adjustmentTypes.includes('services') && (serviceOptions.at !== (form.draft.effectiveFrom || todayIso()) || serviceOptions.loading || !!serviceOptions.error || !serviceOptions.baseline);
  function focusError() { window.requestAnimationFrame(() => formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()); }
  function leaveTo(path: string) { destination.current = path; if (form.dirty) setLeave('cancel'); else navigate(path); }
  function guardLink(event: MouseEvent<HTMLElement>) {
    const anchor = (event.target as HTMLElement).closest('a');
    if (anchor && form.dirty) { event.preventDefault(); leaveTo(anchor.pathname); }
  }
  async function save(event?: FormEvent<HTMLFormElement>) {
    event?.preventDefault();
    if (inFlight.current || disabled) return;
    if (!form.dirty) { setFailure({ message: 'Chưa có thay đổi để lưu.', conflict: false }); return; }
    if (serviceBlocked) { setFailure({ message: 'Danh sách dịch vụ đang áp dụng chưa tải xong hoặc tải lỗi. Chờ tải xong rồi lưu lại.', conflict: false }); return; }
    form.setAttempted(true); form.setServerErrors({}); setFailure(null);
    if (Object.keys(validateAppendixDraft(form.draft)).length) { setFailure({ message: 'Bổ sung hoặc sửa các trường được đánh dấu trước khi lưu.', conflict: false }); focusError(); return; }
    if (form.draft.adjustmentTypes.includes('services')) {
      const error = validateAppendixServiceChanges(form.draft.serviceChanges, serviceOptions.baseline, options, { effectiveFrom: form.draft.effectiveFrom, applicableUntil: form.draft.applicableUntil, editingCode: record.code });
      if (error) { form.setServerErrors({ serviceChanges: error }); setFailure({ message: error, conflict: false }); focusError(); return; }
    }
    const draft = normalizeAppendixDraft(form.draft);
    const payload = JSON.stringify({ version: record.version, draft });
    if (!request.current || request.current.payload !== payload) request.current = { payload, key: crypto.randomUUID() };
    inFlight.current = true; setSaving(true);
    try {
      await autosave.flush();
      const result = await appendicesApi.update(record.code, record.version, draft, request.current.key);
      autosave.done();
      form.reset(form.draft);
      navigate(ROUTES.appendixDetail(result.appendix.code), { replace: true, state: { updated: true, replayed: result.replayed } });
    } catch (error) {
      form.setServerErrors(documentFieldErrors(error));
      setFailure({ message: documentErrorMessage(error), conflict: error instanceof ApiError && ['CONFLICT', 'EXTENSION_BASE_CHANGED', 'VERSION_MISMATCH'].includes(error.code) });
      focusError();
    } finally { inFlight.current = false; setSaving(false); }
  }
  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn" onClick={guardLink}><Link to={ROUTES.contracts}>Hợp đồng</Link><span className="breadcrumb__separator">/</span><Link to={ROUTES.contractDetail(record.parent.code)}>{record.parent.code}</Link><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Chỉnh sửa {record.code}</span></nav>
    <div className="page-header"><div className="page-header__title"><h1>Chỉnh sửa phụ lục <StatusBadge {...badge} /></h1><p>{record.code} · Phiên bản {record.version} · Trường có dấu * là bắt buộc. Mã, loại hồ sơ, người phụ trách, trạng thái và hợp đồng gốc chỉ đọc.</p></div><div className="page-header__actions"><DraftNote draft={autosave} /><Button variant="secondary" disabled={saving || attachmentsBusy} onClick={() => leaveTo(ROUTES.appendixDetail(record.code))}>Hủy</Button><Button type="submit" form={FORM_ID} disabled={disabled}>{saving ? 'Đang lưu…' : 'Lưu thay đổi'}</Button></div></div>
    <DraftBanner draft={autosave} disabled={saving} staleSummary={autosave.stale && ((Object.keys(FIELD_LABELS) as (keyof AppendixDraft)[])
      .filter(key => JSON.stringify(autosave.stale!.values[key]) !== JSON.stringify(original.current[key]))
      .map(key => `${FIELD_LABELS[key]}: ${present(autosave.stale!.values[key], key)}`).join(' · ') || 'không có thay đổi.')} />
    {record.revisionRequest && <Alert tone="warning" title="Yêu cầu chỉnh sửa">{record.revisionRequest.reason || 'Kiểm tra yêu cầu chỉnh sửa của người duyệt.'}</Alert>}
    {!record.availableActions.edit && <Alert tone="warning" title="Phụ lục không còn cho phép chỉnh sửa">Trạng thái hoặc quyền đã thay đổi. Nội dung đang nhập được giữ lại.</Alert>}
    {failure && <Alert tone="danger" title="Chưa thể lưu thay đổi" action={failure.conflict ? <button type="button" className="alert__link" disabled={disabled} onClick={() => form.dirty ? setLeave('reload') : reload()}>Tải lại dữ liệu mới nhất</button> : <button type="button" className="alert__link" disabled={disabled} onClick={() => void save()}>Thử lại</button>}>{failure.message} Nội dung đã nhập được giữ nguyên.</Alert>}
    <div className="contract-layout"><form ref={formRef} id={FORM_ID} className="contract-card contract-form appendix-form" noValidate aria-busy={saving} onSubmit={event => void save(event)}><AppendixFormFields editingCode={record.code} draft={form.draft} original={original.current} setField={form.setField} options={options} errors={form.errors} disabled={disabled} onServiceOptionsStateChange={setServiceOptions} /></form>
      <aside className="contract-layout__side"><section className="side-card"><h2 className="side-card__title">Thông tin quản lý</h2><p className="side-card__subtitle">Chỉ đọc – do hệ thống quản lý.</p><div className="side-card__item"><span className="side-card__label">Mã phụ lục</span><span className="side-card__value">{record.code}</span></div><div className="side-card__item"><span className="side-card__label">Trạng thái</span><StatusBadge {...badge} /></div><div className="side-card__item"><span className="side-card__label">Người phụ trách</span><span className="side-card__value">{record.ownerName}</span></div><div className="side-card__item"><span className="side-card__label">Hợp đồng gốc</span><Link to={ROUTES.contractDetail(record.parent.code)} onClick={guardLink}>{record.parent.code}</Link></div><div className="side-card__item"><span className="side-card__label">Phiên bản đang sửa</span><span className="side-card__value">v{record.version} · lưu lúc {formatDateTime(record.updatedAt)}</span></div></section>
      <section className="side-card"><h2 className="side-card__title">Thay đổi chưa lưu ({changedKeys.length})</h2>{!changedKeys.length ? <p className="side-card__subtitle">Chưa có thay đổi nội dung.</p> : changedKeys.map(key => <div className="side-card__item" key={key}><span className="side-card__label">{FIELD_LABELS[key]}</span><span className="side-card__value"><del>{present(original.current[key], key)}</del> → {present(form.draft[key], key)}</span></div>)}</section>
      <AppendixAttachments appendix={record} editable={record.availableActions.edit} disabled={saving} onBusyChange={setAttachmentsBusy} onChange={next => setRecord(current => ({ ...current, version: next.version, updatedAt: next.updatedAt, attachments: next.attachments, availableActions: next.availableActions }))} />
      <section className="side-card"><h2 className="side-card__title">Kiểm tra khi lưu</h2><ul className="side-card__notes"><li>Quyền chỉnh sửa, phạm vi phụ trách và trạng thái hiện tại.</li><li>Dữ liệu hợp lệ theo từng loại điều chỉnh.</li><li>Kiểm tra xung đột hiệu lực, gia hạn và dịch vụ giữa các phụ lục.</li></ul></section></aside>
    </div>
    {leave && <Dialog title={leave === 'reload' ? 'Tải lại dữ liệu phụ lục?' : 'Rời biểu mẫu chỉnh sửa?'} width={480} initialFocus="first" onClose={() => setLeave(null)} actions={<><Button variant="secondary" onClick={() => setLeave(null)}>Tiếp tục chỉnh sửa</Button><Button variant="danger" onClick={() => leave === 'reload' ? void autosave.discard().then(reload) : navigate(destination.current)}>{leave === 'reload' ? 'Bỏ thay đổi và tải lại' : 'Rời biểu mẫu'}</Button></>}><p className="dialog__body">{leave === 'reload' ? 'Thay đổi nội dung chưa được lưu sẽ bị bỏ. Các thay đổi tệp đã lưu được giữ lại.' : 'Các thay đổi chưa lưu được giữ trong bản nháp của bạn; mở lại Chỉnh sửa để tiếp tục. Các thay đổi tệp đã lưu được giữ lại.'}</p></Dialog>}
  </>;
}
const FIELD_LABELS: Record<keyof AppendixDraft, string> = { title: 'Tên phụ lục', adjustmentTypes: 'Loại điều chỉnh', effectiveFrom: 'Ngày bắt đầu hiệu lực', applicableUntil: 'Ngày kết thúc áp dụng', reason: 'Lý do lập phụ lục', extensionBaseEndDate: 'Mốc gia hạn', newContractEndDate: 'Ngày kết thúc mới', serviceChanges: 'Dịch vụ và khu vực', termsBefore: 'Điều khoản trước điều chỉnh', termsAfter: 'Điều khoản sau điều chỉnh', otherName: 'Tên nội dung khác', otherBefore: 'Nội dung khác trước điều chỉnh', otherAfter: 'Nội dung khác sau điều chỉnh' };
function present(value: AppendixDraft[keyof AppendixDraft], key: keyof AppendixDraft): string {
  if (value == null || value === '') return 'Chưa nhập';
  if (key === 'adjustmentTypes') return (value as AppendixDraft['adjustmentTypes']).map(type => ADJUSTMENT_LABELS[type]).join(', ') || 'Chưa chọn';
  if (Array.isArray(value)) return `${value.length} thay đổi dịch vụ`;
  if (['effectiveFrom', 'applicableUntil', 'extensionBaseEndDate', 'newContractEndDate'].includes(key)) return formatDate(String(value));
  const text = String(value); return text.length > 100 ? `${text.slice(0, 100)}…` : text;
}
