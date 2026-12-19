import { useEffect, useMemo, useState, type FocusEvent, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError } from '@/lib/http/client';
import { currentContacts, directoryReceipt, editContext, submitDirectory, type ContactPerson, type DirectoryOperation,
  type DirectoryResult, type DirectorySubmission, type EditContext, type PersonFields } from '../api/customerDirectoryApi';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { focusFirstError, leftField, useTouched } from '@/hooks/useTouched';
import { normalizeTaxCode } from '@/utils/contactRules';
import { useTaxCodeCheck } from '../hooks/useTaxCodeCheck';
import { MISSING_CHANNEL_MESSAGE, PERSON_MAX_LENGTH, validatePerson } from '../utils/contactPersonValidation';
import { FormSection } from './FormSection';

type TaxDraft = { newTax: string; reason: string; basis: string; same: string };
type PersonDraft = { values: PersonFields; makePrimary: boolean };
const personKeys = Object.keys({ name: '', title: '', role: '', email: '', phone: '' } satisfies PersonFields) as (keyof PersonFields)[];
const pickPerson = (p: PersonFields): PersonFields =>
  Object.fromEntries(personKeys.map(k => [k, p[k] ?? ''])) as PersonFields;

type FormField = keyof PersonFields | 'newTax' | 'reason' | 'basis' | 'same';
type Mode = DirectoryOperation | 'new-primary' | null;
const empty: PersonFields = { name: '', title: '', role: '', email: '', phone: '' };
const labels: Record<keyof PersonFields, string> = { name: 'Họ và tên', title: 'Chức vụ', role: 'Vai trò công việc', email: 'Email liên hệ', phone: 'Số điện thoại liên hệ' };
const titles = { tax: 'Thay đổi mã số thuế', 'add-person': 'Thêm người liên hệ', 'edit-person': 'Sửa người liên hệ',
  'remove-person': 'Loại người liên hệ', primary: 'Đặt người liên hệ chính', 'new-primary': 'Đặt người liên hệ chính' };
const errors: Record<string, string> = {
  FORBIDDEN: 'Quyền hoặc phạm vi hồ sơ đã thay đổi.', NOT_FOUND: 'Hồ sơ không còn khả dụng.',
  DUPLICATE_TAX_CODE: 'Mã số thuế đã thuộc một khách hàng khác, kể cả hồ sơ tạm ngưng.',
  INVALID_TAX_CODE: 'Nhập 10 hoặc 13 chữ số. Có thể đặt một dấu gạch sau 10 số đầu.',
  LEGAL_ACCOUNTING_REVIEW: 'Chuyển thông tin cho Pháp chế và Kế toán để rà soát hợp đồng và chứng từ.',
  INVALID_EMAIL: 'Email chưa đúng định dạng.', INVALID_PHONE: 'Số điện thoại chỉ gồm chữ số và có thể bắt đầu bằng dấu +.',
  CONTACT_CHANNEL_REQUIRED: 'Nhập điện thoại hoặc email của người liên hệ.', INVALID_CONTACT_NAME_ROLE: 'Kiểm tra họ tên, chức vụ và vai trò.',
  NO_CHANGES: 'Chưa có thay đổi để lưu.', VALIDATION: 'Kiểm tra các thông tin bắt buộc.',
};
function ContactsTable({ people, actions }: { people: ContactPerson[]; actions?: (person: ContactPerson) => ReactNode }) {
  if (!people.length) return <p className="customer-contact-empty">Chưa có người liên hệ.</p>;
  return <div className="customer-table-scroll">
    <table className="record-table">
      <thead><tr><th scope="col">Họ và tên</th><th scope="col">Chức vụ</th><th scope="col">Điện thoại</th>
        <th scope="col">Email</th><th scope="col">Vai trò</th>{actions && <th scope="col">Thao tác</th>}</tr></thead>
      <tbody>{people.map(person => <tr key={person.id}>
        <td>{person.name}</td><td>{person.title || '—'}</td><td>{person.phone || '—'}</td><td>{person.email || '—'}</td>
        <td>{person.isPrimary ? <><span className="customer-contact-primary">Liên hệ chính</span>{person.role && <div>{person.role}</div>}</> : person.role || '—'}</td>
        {actions && <td>{actions(person)}</td>}
      </tr>)}</tbody>
    </table>
  </div>;
}

export function CurrentContactSummary({ customer }: { customer: EditContext['customer'] }) {
  const [people, setPeople] = useState<ContactPerson[]>();
  const [error, setError] = useState(false);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let active = true;
    setPeople(undefined); setError(false);
    currentContacts(customer.code).then(result => { if (active) setPeople(result); })
      .catch(() => { if (active) setError(true); });
    return () => { active = false; };
  }, [customer.code, customer.version, attempt]);
  return <>
    <dl className="customer-detail__grid">
      <div className="customer-detail__item"><dt>Email doanh nghiệp</dt><dd>{customer.email || '—'}</dd></div>
      {customer.phone && <div className="customer-detail__item"><dt>Điện thoại doanh nghiệp</dt><dd>{customer.phone}</dd></div>}
    </dl>
    {error && <Alert tone="warning" title="Chưa tải được danh sách người liên hệ"
      action={<Button variant="ghost" onClick={() => setAttempt(n => n + 1)}>Thử lại</Button>} />}
    {!error && !people && <p>Đang tải danh sách người liên hệ…</p>}
    {people && <>
      <hr className="customer-card__divider" />
      {people.length > 0 && <ContactsTable people={people} />}
      {!people.some(person => person.isPrimary) && <p className="customer-contact-empty">Chưa có người liên hệ chính.</p>}
    </>}
  </>;
}

export function CustomerDirectory({ context, onResult, tax = false }: {
  context: EditContext; onResult: (r: DirectoryResult) => void; tax?: boolean;
}) {
  const [mode, setMode] = useState<Mode>(null);
  const [review, setReview] = useState(context);
  const [selected, setSelected] = useState('');
  const [values, setValues] = useState<PersonFields>(empty);
  const [newTax, setNewTax] = useState('');
  const [reason, setReason] = useState('');
  const [basis, setBasis] = useState('');
  const [same, setSame] = useState('');
  const [makePrimary, setMakePrimary] = useState(false);
  const [matches, setMatches] = useState<ContactPerson[]>([]);
  const [shared, setShared] = useState(false);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [attempted, setAttempted] = useState(false);
  const { touched, touch, reset: resetTouched } = useTouched<FormField>();
  const taxCheck = useTaxCodeCheck();
  const [success, setSuccess] = useState('');
  const [pending, setPending] = useState<DirectorySubmission>();
  const code = context.customer.code;
  const primary = review.contacts.find(p => p.isPrimary);
  const person = review.contacts.find(p => p.id === selected);
  const resetMatch = () => { setMatches([]); setShared(false); };
  const draftForm = mode === 'tax' ? 'tax' : mode === 'add-person' || mode === 'new-primary' ? 'add-person'
    : mode === 'edit-person' && selected ? 'edit-person:' + selected : null;
  const savedPerson = pickPerson(mode === 'edit-person' && person ? person : empty);
  const draftDirty = draftForm === 'tax' ? !!(newTax || reason || basis || same)
    : personKeys.some(k => pickPerson(values)[k] !== savedPerson[k]);
  const version = review.customer.version;
  const formStore = useMemo(
    () => (draftForm ? draftStore<TaxDraft | PersonDraft>(draftKeys.editCustomer(code, draftForm), () => version) : null),
    [code, draftForm, version],
  );
  const draft = useFormDraft<TaxDraft | PersonDraft>({
    store: formStore,
    value: draftForm === 'tax' ? { newTax, reason, basis, same } : { values: pickPerson(values), makePrimary },
    dirty: draftDirty,
    enabled: !busy && !pending,
    onRestore: (d) => {
      if ('newTax' in d) { setNewTax(d.newTax); setReason(d.reason); setBasis(d.basis); setSame(d.same); }
      else { setValues(v => ({ ...v, ...d.values })); setMakePrimary(d.makePrimary); }
    },
    onReset: () => {
      clearErrors();
      if (draftForm === 'tax') { setNewTax(''); setReason(''); setBasis(''); setSame(''); }
      else { setValues(v => ({ ...v, ...savedPerson })); setMakePrimary(false); }
    },
  });

  const found: Partial<Record<FormField, string>> = mode === 'tax' ? taxErrors()
    : mode === 'add-person' || mode === 'edit-person' ? validatePerson(values)
    : mode === 'remove-person' && !reason.trim() ? { reason: 'Nhập lý do loại người liên hệ.' } : {};
  const leftBothChannels = touched.has('email') && touched.has('phone');
  const errorOf = (field: FormField) => {
    const error = found[field];
    const shown = attempted || touched.has(field) && (error !== MISSING_CHANNEL_MESSAGE || leftBothChannels);
    return shown ? error : undefined;
  };
  const leave = (field: FormField) => (event: FocusEvent) => { if (leftField(event)) touch(field); };
  const clearErrors = () => { setAttempted(false); resetTouched(); taxCheck.reset(); };
  function taxErrors() {
    const next = normalizeTaxCode(newTax);
    return {
      ...(!next ? { newTax: errors.INVALID_TAX_CODE } : next === review.customer.taxCode ? { newTax: 'Mã mới đang trùng mã số thuế hiện tại.' }
        : taxCheck.isTaken(newTax) ? { newTax: errors.DUPLICATE_TAX_CODE } : {}),
      ...(!reason.trim() && { reason: 'Nhập lý do thay đổi.' }),
      ...(!basis.trim() && { basis: 'Nhập căn cứ đối chiếu.' }),
      ...(!same && { same: 'Chọn kết quả đối chiếu bên đứng tên.' }),
    };
  }

  async function open(next: DirectoryOperation, target?: ContactPerson) {
    setBusy(true); setMessage(''); setSuccess('');
    try {
      const latest = await editContext(code, next === 'tax' ? 'tax' : 'contacts');
      const current = target && latest.contacts.find(p => p.id === target.id);
      setReview(latest); onResult(latest);
      if (target && !current) { setMessage('Người được chọn đã rời danh sách hiện hành.'); return; }
      setSelected(current?.id ?? ''); setValues(current ?? empty); setReason(''); setBasis(''); setNewTax('');
      setSame(''); setMakePrimary(false); resetMatch(); clearErrors(); setPending(undefined); setMode(next);
    } catch (e) { setMessage(e instanceof ApiError && e.status === 403 ? errors.FORBIDDEN : 'Chưa mở được biểu mẫu. Hãy thử lại.'); }
    finally { setBusy(false); }
  }
  function close() {
    if (busy || pending) return;
    void draft.flush();
    setMessage('');
    if (mode === 'new-primary') { setMakePrimary(false); setMode('add-person'); }
    else setMode(null);
  }
  function accepted(result: DirectoryResult) {
    draft.done();
    onResult(result); setPending(undefined); setMode(null); setMessage(''); setSuccess(result.unchanged && mode === 'primary' ? 'Người được chọn đang là liên hệ chính.' : 'Đã lưu thay đổi.');
  }
  async function save() {
    if (!mode || busy) return;
    setMessage('');
    if (mode === 'new-primary') { setMakePrimary(true); setMode('add-person'); return; }
    if (mode === 'primary' && !selected) { setMessage('Chọn một người liên hệ hiện hành.'); return; }
    // Cảnh báo trùng mã số thuế có thể đã cũ nên không chặn lưu; máy chủ kiểm tra lại.
    const blocking = Object.values(found).filter(text => text !== errors.DUPLICATE_TAX_CODE);
    if (!pending && blocking.length > 0) { setAttempted(true); focusFirstError(); return; }
    const expected = { baseVersion: review.customer.version, expectedPrimary: primary?.id ?? null };
    let path = '/contacts', method = 'POST', body: object;
    if (mode === 'tax') {
      path = '/tax-code'; body = { expectedTaxCode: review.customer.taxCode, newTaxCode: newTax, reason, basis, sameEntity: same === 'same' };
    } else if (mode === 'primary') { path += '/primary'; body = { ...expected, contactId: selected }; }
    else if (mode === 'remove-person') { path += '/' + selected + '/remove'; body = { ...expected, reason }; }
    else {
      if (mode === 'edit-person') { path += '/' + selected; method = 'PUT'; }
      body = { ...expected, person: values, makePrimary, confirmedMatches: shared ? matches.map(p => p.id) : [] };
    }
    const action = pending ?? { operation: mode, path, method, body, key: crypto.randomUUID() };
    setBusy(true);
    try {
      if (pending) {
        const prior = await directoryReceipt(code, pending);
        if (prior.result) { accepted(prior.result); return; }
      }
      accepted(await submitDirectory(code, action));
    } catch (e) {
      if (!(e instanceof ApiError) || e.status >= 500) {
        setPending(action); setMessage('Chưa nhận được kết quả. Kiểm tra lần gửi này để tiếp tục.'); return;
      }
      setPending(undefined);
      if (e.code === 'CONTACT_MATCHES') {
        setMatches(e.detail.matches as ContactPerson[]); setShared(false); setMessage('Có người dùng chung email hoặc điện thoại. Hãy đối chiếu bên dưới.');
      } else if (['DIRECTORY_CHANGED', 'CONTACT_NOT_ACTIVE', 'TAX_CHANGED'].includes(e.code)) {
        try {
          const latest = await editContext(code, mode === 'tax' ? 'tax' : 'contacts'); setReview(latest); onResult(latest);
          resetMatch(); setMakePrimary(false);
          if (mode === 'add-person' && makePrimary) setMode('new-primary');
          if (mode === 'primary') setSelected('');
          setMessage('Dữ liệu đã thay đổi. Đối chiếu thông tin hiện tại trước khi xác nhận lại.');
        } catch { setMessage('Chưa tải lại được hồ sơ để đối chiếu.'); }
      } else setMessage(errors[e.code] ?? 'Chưa lưu được thay đổi. Hãy kiểm tra quyền và thông tin vừa nhập.');
    } finally { setBusy(false); }
  }
  const isForm = mode === 'add-person' || mode === 'edit-person';
  const locked = busy || !!pending;
  const chosen = mode === 'new-primary' ? values.name : person?.name;
  return <>
    {tax ? context.canChangeTax && <Button variant="secondary" disabled={busy} onClick={() => void open('tax')}>Thay đổi mã số thuế</Button> :
      <FormSection title={`Người liên hệ (${context.contacts.length})`} layout="stack">
        {context.canUpdate && <div className="directory-actions customer-contact-actions">
          <Button variant="secondary" disabled={busy} onClick={() => void open('add-person')}>+ Thêm liên hệ</Button>
          {context.contacts.length > 0 && <Button variant="ghost" disabled={busy} onClick={() => void open('primary')}>Đặt liên hệ chính</Button>}
        </div>}
        <ContactsTable people={context.contacts} actions={context.canUpdate ? person => <details className="customer-contact-menu">
          <summary aria-label={`Thao tác với ${person.name}`}>⋯</summary>
          <Button variant="ghost" disabled={busy} onClick={() => void open('edit-person', person)}>Sửa</Button>
          <Button variant="ghost" disabled={busy} onClick={() => void open('remove-person', person)}>Loại</Button>
        </details> : undefined} />
      </FormSection>}
    {!mode && message && <Alert tone="warning" title={message} />}
    {!mode && success && <p role="status">{success}</p>}
    {mode && <Dialog title={titles[mode]} width={580} onClose={close} actions={<>
      {draftForm && <DraftNote draft={draft} />}
      <Button variant="secondary" disabled={locked} onClick={close}>Hủy</Button>
      {mode === 'primary' && !review.contacts.length
        ? <Button onClick={() => void open('add-person')}>Thêm người liên hệ</Button>
        : <Button disabled={busy || same === 'different' || (!pending && (mode === 'remove-person' || mode === 'edit-person') && !person)} onClick={() => void save()}>
          {pending ? 'Kiểm tra kết quả và thử lại' : isForm || mode === 'tax' ? 'Lưu' : 'Xác nhận'}</Button>}
    </>}>
      <div className="directory-dialog"><p>{review.customer.name} · {code}</p>
        {draftForm && <DraftBanner draft={draft} disabled={locked} staleSummary={draft.stale && ('newTax' in draft.stale.values
          ? [draft.stale.values.newTax && 'Mã mới: ' + draft.stale.values.newTax, draft.stale.values.reason && 'Lý do: ' + draft.stale.values.reason,
            draft.stale.values.basis && 'Căn cứ: ' + draft.stale.values.basis].filter(Boolean).join(' · ')
          : personKeys.map(k => (draft.stale!.values as PersonDraft).values[k] && labels[k] + ': ' + (draft.stale!.values as PersonDraft).values[k])
            .filter(Boolean).join(' · '))} />}
        {mode === 'tax' && <>
          <p>Mã số thuế hiện tại <strong>{review.customer.taxCode}</strong></p>
          <InputField label="Mã số thuế mới" required value={newTax} disabled={locked} maxLength={14} error={errorOf('newTax')}
            onChange={e => setNewTax(e.target.value)} onBlur={e => { if (leftField(e)) { touch('newTax'); void taxCheck.check(e.target.value); } }} />
          <TextAreaField label="Lý do thay đổi" required value={reason} disabled={locked} maxLength={5000} error={errorOf('reason')}
            onChange={e => setReason(e.target.value)} onBlur={leave('reason')} />
          <TextAreaField label="Căn cứ đối chiếu" required value={basis} disabled={locked} maxLength={5000} error={errorOf('basis')}
            onChange={e => setBasis(e.target.value)} onBlur={leave('basis')} />
          <SelectField label="Bên đứng tên" required placeholder="Chọn kết quả đối chiếu" value={same} disabled={locked} error={errorOf('same')}
            options={[{ value: 'same', label: 'Cùng bên đứng tên' }, { value: 'different', label: 'Khác bên đứng tên' }]}
            onChange={setSame} onBlur={leave('same')} />
          {same === 'different' && <Alert title={errors.LEGAL_ACCOUNTING_REVIEW} tone="warning" />}
        </>}
        {isForm && <>
          {message && mode === 'edit-person' && person && <p>Đang lưu trong hồ sơ · {[person.name,person.title,person.role,person.email,person.phone].filter(Boolean).join(' · ')}</p>}
          {(Object.keys(labels) as (keyof PersonFields)[]).map(k => <InputField label={labels[k]} key={k} value={values[k]} required={k === 'name'}
            type={k === 'email' ? 'email' : k === 'phone' ? 'tel' : 'text'} maxLength={PERSON_MAX_LENGTH[k]} error={errorOf(k)} onBlur={leave(k)}
            disabled={locked} onChange={e => { setValues({ ...values, [k]: e.target.value }); resetMatch(); if (k === 'name') setMakePrimary(false); }} />)}
          {mode === 'add-person' && <Button variant="secondary" disabled={!values.name.trim() || locked}
            onClick={() => makePrimary ? setMakePrimary(false) : setMode('new-primary')}>{makePrimary ? 'Bỏ chọn làm liên hệ chính' : 'Đặt người mới làm liên hệ chính'}</Button>}
          {!!matches.length && <div>{matches.map(p => <p key={p.id}>{p.name} · {p.email} · {p.phone} <Button variant="ghost" onClick={() => void open('edit-person', p)}>Sửa bản ghi này</Button></p>)}
            <label><input type="checkbox" checked={shared} onChange={e => setShared(e.target.checked)} /> Đã xác nhận đây là những người khác nhau</label></div>}
        </>}
        {mode === 'remove-person' && <><p>{[person?.name,person?.role,person?.isPrimary ? 'Liên hệ chính' : 'Liên hệ'].filter(Boolean).join(' · ')}</p>
          <TextAreaField label="Lý do loại người liên hệ" required value={reason} disabled={locked} maxLength={5000} error={errorOf('reason')}
            onChange={e => setReason(e.target.value)} onBlur={leave('reason')} /></>}
        {(mode === 'primary' || mode === 'new-primary') && <>
          <p>Liên hệ chính hiện tại · <strong>{primary?.name ?? 'Chưa có liên hệ chính'}</strong></p>
          {mode === 'primary' && (review.contacts.length ? <label>Chọn người liên hệ<select value={selected} disabled={locked} onChange={e => setSelected(e.target.value)}>
            <option value="">Chọn người hiện hành</option>{review.contacts.map(p => <option key={p.id} value={p.id}>{p.name} · {p.role || p.email || p.phone}</option>)}</select></label>
            : <p>Danh sách hiện hành đang trống. Thêm người để đặt liên hệ chính.</p>)}
          {chosen && <p>Người được chọn · <strong>{chosen}</strong>{person?.isPrimary && mode === 'primary' ? ' (đang là liên hệ chính)' : ''}</p>}
        </>}
        {message && <Alert tone="warning" title={message} />}
      </div>
    </Dialog>}
  </>;
}
