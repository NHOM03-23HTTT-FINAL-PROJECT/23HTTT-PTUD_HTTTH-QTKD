import { useEffect, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError } from '@/lib/http/client';
import { currentContacts, directoryReceipt, editContext, submitDirectory, type ContactPerson, type DirectoryOperation,
  type DirectoryResult, type DirectorySubmission, type EditContext, type PersonFields } from '../api/customerDirectoryApi';
import { FormSection } from './FormSection';
import { AutosaveNote } from './AutosaveNote';
import { useEditDraft } from '../hooks/useEditDraft';
import { formatDateTime } from '@/utils/format';

type TaxDraft = { newTax: string; reason: string; basis: string; same: string };
type PersonDraft = { values: PersonFields; makePrimary: boolean };
const personKeys = Object.keys({ name: '', title: '', role: '', email: '', phone: '' } satisfies PersonFields) as (keyof PersonFields)[];
const pickPerson = (p: PersonFields): PersonFields =>
  Object.fromEntries(personKeys.map(k => [k, p[k] ?? ''])) as PersonFields;

type Mode = DirectoryOperation | 'new-primary' | null;
const empty: PersonFields = { name: '', title: '', role: '', email: '', phone: '' };
const labels: Record<keyof PersonFields, string> = { name: 'Họ và tên', title: 'Chức vụ', role: 'Vai trò công việc', email: 'Email liên hệ', phone: 'Số điện thoại liên hệ' };
const titles = { tax: 'Thay đổi mã số thuế', 'add-person': 'Thêm người liên hệ', 'edit-person': 'Sửa người liên hệ',
  'remove-person': 'Loại người liên hệ', primary: 'Đặt người liên hệ chính', 'new-primary': 'Đặt người liên hệ chính' };
const errors: Record<string, string> = {
  FORBIDDEN: 'Quyền hoặc phạm vi hồ sơ đã thay đổi.', NOT_FOUND: 'Hồ sơ không còn khả dụng.',
  DUPLICATE_TAX_CODE: 'Mã số thuế đã thuộc một khách hàng khác, kể cả hồ sơ tạm ngưng.',
  INVALID_TAX_CODE: 'Nhập 10 chữ số hoặc 13 chữ số. Có thể đặt một dấu gạch sau 10 số đầu.',
  LEGAL_ACCOUNTING_REVIEW: 'Chuyển thông tin cho Pháp chế và Kế toán để rà soát hợp đồng và chứng từ.',
  INVALID_EMAIL: 'Email chưa đúng định dạng.', INVALID_PHONE: 'Số điện thoại chỉ gồm chữ số và có thể bắt đầu bằng dấu +.',
  CONTACT_CHANNEL_REQUIRED: 'Nhập điện thoại hoặc email của người liên hệ.', INVALID_CONTACT_NAME_ROLE: 'Kiểm tra họ tên, chức vụ và vai trò.',
  NO_CHANGES: 'Chưa có thay đổi để lưu.', VALIDATION: 'Kiểm tra các thông tin bắt buộc.',
};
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
    <div className="directory-person"><div><strong>Liên lạc chung của doanh nghiệp</strong>
      <p>{[customer.phone, customer.email].filter(Boolean).join(' · ') || 'Chưa có số điện thoại hoặc email chung'}</p></div></div>
    {error && <Alert tone="warning" title="Chưa tải được danh sách người liên hệ"
      action={<Button variant="ghost" onClick={() => setAttempt(n => n + 1)}>Thử lại</Button>} />}
    {!error && !people && <p>Đang tải danh sách người liên hệ…</p>}
    {people && !people.some(p => p.isPrimary) && <p>Chưa có liên hệ chính</p>}
    {people?.map(p => <article className="directory-person" key={p.id} aria-label={p.name}><div>
      <strong>{p.name}</strong>{p.isPrimary && <span className="directory-tag">Liên hệ chính</span>}
      <p>{[p.title, p.role].filter(Boolean).join(' · ')}</p><p>{[p.phone, p.email].filter(Boolean).join(' · ')}</p>
    </div></article>)}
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
  const draft = useEditDraft<TaxDraft | PersonDraft>({
    code,
    form: draftForm,
    baseVersion: review.customer.version,
    value: draftForm === 'tax' ? { newTax, reason, basis, same } : { values: pickPerson(values), makePrimary },
    dirty: draftDirty && !busy && !pending,
    onRestore: (d) => {
      if ('newTax' in d) { setNewTax(d.newTax); setReason(d.reason); setBasis(d.basis); setSame(d.same); }
      else { setValues(v => ({ ...v, ...d.values })); setMakePrimary(d.makePrimary); }
    },
  });
  function discardDraft() {
    void draft.discard();
    if (draftForm === 'tax') { setNewTax(''); setReason(''); setBasis(''); setSame(''); }
    else { setValues(v => ({ ...v, ...savedPerson })); setMakePrimary(false); }
  }

  async function open(next: DirectoryOperation, target?: ContactPerson) {
    setBusy(true); setMessage(''); setSuccess('');
    try {
      const latest = await editContext(code, next === 'tax' ? 'tax' : 'contacts');
      const current = target && latest.contacts.find(p => p.id === target.id);
      setReview(latest); onResult(latest);
      if (target && !current) { setMessage('Người được chọn đã rời danh sách hiện hành.'); return; }
      setSelected(current?.id ?? ''); setValues(current ?? empty); setReason(''); setBasis(''); setNewTax('');
      setSame(''); setMakePrimary(false); resetMatch(); setPending(undefined); setMode(next);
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
    if (mode === 'tax' && (!newTax.trim() || !reason.trim() || !basis.trim() || !same)) {
      setMessage('Nhập mã mới, lý do, căn cứ và xác nhận bên đứng tên.'); return;
    }
    if (mode === 'remove-person' && !reason.trim()) { setMessage('Nhập lý do loại người liên hệ.'); return; }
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
      <FormSection title="Người liên hệ hiện hành" layout="stack">
        <p>{context.contacts.find(p => p.isPrimary)?.name
          ? 'Liên hệ chính hiện tại · ' + context.contacts.find(p => p.isPrimary)!.name : 'Chưa có liên hệ chính'}</p>
        {context.contacts.map(p => <article className="directory-person" key={p.id} aria-label={p.name}>
          <div><strong>{p.name}</strong>{p.isPrimary && <span className="directory-tag">Liên hệ chính</span>}
            <p>{[p.title, p.role].filter(Boolean).join(' · ')}</p><p>{[p.email, p.phone].filter(Boolean).join(' · ')}</p></div>
          {context.canUpdate && <div className="directory-actions"><Button variant="ghost" onClick={() => void open('edit-person', p)}>Sửa</Button>
            <Button variant="ghost" onClick={() => void open('remove-person', p)}>Loại</Button></div>}
        </article>)}
        {context.canUpdate && <div className="directory-actions"><Button variant="secondary" disabled={busy} onClick={() => void open('add-person')}>Thêm người liên hệ</Button>
          <Button variant="secondary" disabled={busy} onClick={() => void open('primary')}>Đặt người liên hệ chính</Button></div>}
      </FormSection>}
    {!mode && message && <Alert tone="warning" title={message} />}
    {!mode && success && <p role="status">{success}</p>}
    {mode && <Dialog title={titles[mode]} width={580} onClose={close} actions={<>
      {draftForm && <AutosaveNote status={draft.status} savedAt={draft.savedAt} />}
      <Button variant="secondary" disabled={locked} onClick={close}>Hủy</Button>
      {mode === 'primary' && !review.contacts.length
        ? <Button onClick={() => void open('add-person')}>Thêm người liên hệ</Button>
        : <Button disabled={busy || same === 'different' || (!pending && (mode === 'remove-person' || mode === 'edit-person') && !person)} onClick={() => void save()}>
          {pending ? 'Kiểm tra kết quả và thử lại' : isForm || mode === 'tax' ? 'Lưu' : 'Xác nhận'}</Button>}
    </>}>
      <div className="directory-dialog"><p>{review.customer.name} · {code}</p>
        {draftForm && draft.restoredAt && <p role="status">Đã khôi phục bản nháp lưu lúc {formatDateTime(draft.restoredAt)} ·{' '}
          <button type="button" className="autosave-link" disabled={locked} onClick={discardDraft}>Bỏ bản nháp</button></p>}
        {draftForm && draft.stale && <Alert tone="warning" title="Hồ sơ đã thay đổi sau khi bạn lưu nháp"
          action={<button type="button" className="autosave-link" onClick={discardDraft}>Bỏ bản nháp</button>}>
          Bản nháp lưu lúc {formatDateTime(draft.stale.savedAt)} không được áp vào biểu mẫu. Giá trị đã nhập:{' '}
          {'newTax' in draft.stale.values
            ? [draft.stale.values.newTax && 'Mã mới: ' + draft.stale.values.newTax, draft.stale.values.reason && 'Lý do: ' + draft.stale.values.reason,
              draft.stale.values.basis && 'Căn cứ: ' + draft.stale.values.basis].filter(Boolean).join(' · ')
            : personKeys.map(k => (draft.stale!.values as PersonDraft).values[k] && labels[k] + ': ' + (draft.stale!.values as PersonDraft).values[k])
              .filter(Boolean).join(' · ')}
        </Alert>}
        {mode === 'tax' && <>
          <p>Mã số thuế hiện tại <strong>{review.customer.taxCode}</strong></p>
          <InputField label="Mã số thuế mới" required value={newTax} disabled={locked} onChange={e => setNewTax(e.target.value)} />
          <TextAreaField label="Lý do thay đổi" required value={reason} disabled={locked} onChange={e => setReason(e.target.value)} />
          <TextAreaField label="Căn cứ đối chiếu" required value={basis} disabled={locked} onChange={e => setBasis(e.target.value)} />
          <label>Bên đứng tên<select value={same} disabled={locked} onChange={e => setSame(e.target.value)}>
            <option value="">Chọn kết quả đối chiếu</option><option value="same">Cùng bên đứng tên</option><option value="different">Khác bên đứng tên</option></select></label>
          {same === 'different' && <Alert title={errors.LEGAL_ACCOUNTING_REVIEW} tone="warning" />}
        </>}
        {isForm && <>
          {message && mode === 'edit-person' && person && <p>Đang lưu trong hồ sơ · {[person.name,person.title,person.role,person.email,person.phone].filter(Boolean).join(' · ')}</p>}
          {(Object.keys(labels) as (keyof PersonFields)[]).map(k => <InputField label={labels[k]} key={k} value={values[k]} required={k === 'name'}
            disabled={locked} onChange={e => { setValues({ ...values, [k]: e.target.value }); resetMatch(); if (k === 'name') setMakePrimary(false); }} />)}
          {mode === 'add-person' && <Button variant="secondary" disabled={!values.name.trim() || locked}
            onClick={() => makePrimary ? setMakePrimary(false) : setMode('new-primary')}>{makePrimary ? 'Bỏ chọn làm liên hệ chính' : 'Đặt người mới làm liên hệ chính'}</Button>}
          {!!matches.length && <div>{matches.map(p => <p key={p.id}>{p.name} · {p.email} · {p.phone} <Button variant="ghost" onClick={() => void open('edit-person', p)}>Sửa bản ghi này</Button></p>)}
            <label><input type="checkbox" checked={shared} onChange={e => setShared(e.target.checked)} /> Đã xác nhận đây là những người khác nhau</label></div>}
        </>}
        {mode === 'remove-person' && <><p>{[person?.name,person?.role,person?.isPrimary ? 'Liên hệ chính' : 'Liên hệ'].filter(Boolean).join(' · ')}</p>
          <TextAreaField label="Lý do loại người liên hệ" required value={reason} disabled={locked} onChange={e => setReason(e.target.value)} /></>}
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
