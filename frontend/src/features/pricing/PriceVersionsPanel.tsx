import { useEffect, useRef, useState, type FocusEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError, apiRequest } from '@/lib/http/client';
import { currentContacts, type ContactPerson } from '@/features/customers/api/customerDirectoryApi';
import type { PriceListVersion } from '@/features/customers/types/customerRecords';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { focusFirstError, leftField, useTouched } from '@/hooks/useTouched';
import { formatDate } from '@/utils/format';
import './PriceRevisionDialog.css';

type Line = { id: string; name: string; area: string; serviceId: string; areaId: string; unit: string; price: number; priceText: string };
export type PriceVersion = Omit<PriceListVersion, 'items'> & {
  status: string; appliedFrom?: string; appliedTo?: string; sourceVersion?: number; sourceCode?: string; sourceStatus?: string; replacedByVersion?: number; reason?: string; appendixId?: string;
  readiness: { code: string; billingReviewPending: boolean; customerNotice?: 'Pending' | 'Sent'; deliveries: { party: string; channel: string; state: string; at: string; by?: string; recipient?: string; version?: number }[]; missing: string[]; conflicts: { priceId: string; version: number; service: string; area: string; from: string; to: string }[] };
  recipientContactId?: string; reselectRecipient: boolean; canManage: boolean; confirmed: boolean; contentKey: string; items: Line[];
};
type Basis = { sourceStart: string; contractStart: string; contractEnd: string; appendixStart?: string; lastPeriod?: string; periodEnd?: string; earliest: string };
type Context = { source: PriceVersion; working?: PriceVersion; basis: Basis; appendices: { id: string; code: string; title: string }[] };
/** Phiên bản mới đang nhập dở, giữ làm bản nháp; đơn giá gắn theo dịch vụ và khu vực của bản nguồn. */
type RevisionValues = { from: string; to: string; appendix: string; reason: string;
  rates: { serviceId: string; areaId: string | null; price: string }[] };
const status: Record<string, string> = { Draft: 'Dự thảo', Approved: 'Đã duyệt', Effective: 'Đang áp dụng', Expired: 'Hết hiệu lực',
  Superseded: 'Bị thay thế', Submitted: 'Chờ duyệt', UnderReview: 'Đang duyệt', RevisionRequested: 'Yêu cầu chỉnh sửa', Rejected: 'Bị từ chối', Cancelled: 'Đã hủy' };
export const priceStatusLabel = (value: string) => status[value] ?? value;
const awaitingReceipt = (p: PriceVersion) => p.readiness.deliveries.some(d => d.party === 'customer' && ['Pending', 'Blocked'].includes(d.state));
const waits: Record<string, string> = { NOT_DUE: 'Chưa đến ngày bắt đầu.', WAIT_DELIVERY: 'Chờ kết quả gửi chính thức.',
  WAIT_CONTRACT: 'Chờ hợp đồng đủ điều kiện.', WAIT_APPENDIX: 'Chờ phụ lục được ký.', WAIT_PREDECESSOR: 'Chờ xác định khoảng áp dụng của bản liền trước.',
  NO_LINES: 'Bảng giá thiếu dòng giá.', SCOPE_CONFLICT: 'Trùng khoảng áp dụng.', SAME_DAY_APPLIED: 'Bản cũ cùng ngày đã áp dụng. Chờ quyết định nghiệp vụ.',
  READY: 'Đã đủ điều kiện. Đang chờ tác vụ áp dụng.' };
/** Bảng thông báo lỗi duy nhất của luồng bảng giá theo phiên bản và gửi chính thức. */
export function errorText(error: unknown) {
  const code = error instanceof ApiError ? error.code : '';
  const messages: Record<string, string> = { BILLING_SOURCE_UNAVAILABLE: 'Chưa xác minh được nguồn kỳ tính phí. Hãy thử lại.',
    PRICE_DATE_OUTSIDE_RANGE: 'Ngày nằm ngoài khoảng cho phép. Đối chiếu lại căn cứ kỳ tính phí.',
    PRICE_NEW_SCOPE: 'Khi đổi dịch vụ hoặc khu vực, hãy lập bảng giá mới.', PRICE_SOURCE_INELIGIBLE: 'Bản nguồn đã hết hạn hoặc bị thay thế.',
    PRICE_CHANGED: 'Nội dung bảng giá đã thay đổi. Mở lại để đối chiếu bản mới nhất.',
    PRICE_RESELECT_CONTACT: 'Người nhận đã rời danh sách hiện hành. Hãy chọn lại.',
    PRICE_APPLICATION_PENDING: 'Đã ghi nhận việc gửi. Bảng giá đang chờ áp dụng. Có thể thử áp dụng lại.',
    PRICE_DELIVERY_UNCONFIRMED: 'Đang chờ đối soát kết quả gửi email. Kiểm tra nhật ký máy chủ thư trước khi xử lý tiếp.',
    PRICE_DELIVERY_FAILED: 'Gửi email chưa thành công. Kiểm tra người nhận rồi gửi lại.',
    PRICE_MESSAGE_REQUIRED: 'Nhập nội dung thông báo (tối đa 5.000 ký tự).',
    PRICE_NOT_APPROVED: 'Chỉ gửi chính thức sau khi bảng giá đã duyệt.' + (error instanceof ApiError && typeof error.detail.status === 'string' ? ' Trạng thái hiện tại: ' + priceStatusLabel(error.detail.status) + '.' : ''),
    FORBIDDEN: 'Bạn không còn quyền xử lý bảng giá này.', PRICE_DATA_REQUIRED: 'Nhập đầy đủ lý do và căn cứ.',
    PRICE_PERIOD_NOT_BILLED: 'Chưa có dòng tính phí dùng giá này cho dịch vụ và kỳ đã chọn.',
    PRICE_RATE_INVALID: 'Đơn giá phải từ 0 trở lên và có tối đa hai chữ số thập phân.', ACCOUNTING_UNAVAILABLE: 'Chưa có người nhận ở phòng Kế toán.' };
  return messages[code] ?? 'Không hoàn tất được yêu cầu. Hãy thử lại.';
}
function formatRate(value: string) {
  const [whole, fraction = ''] = value.split('.');
  const grouped = BigInt(whole).toLocaleString('vi-VN');
  return fraction === '00' || !fraction ? grouped : grouped + ',' + fraction;
}
const root = (code: string) => '/price-lists/' + encodeURIComponent(code);
const getContext = (code: string, query = '') => apiRequest<Context>(root(code) + '/revision-context' + query);

function DateBasis({ basis, showRange = true }: { basis: Basis; showRange?: boolean }) {
  return <dl className="price-revision-dialog__grid">
    {showRange && <div><dt>Khoảng ngày bắt đầu cho phép</dt><dd>{formatDate(basis.earliest)} – {formatDate(basis.contractEnd)}</dd></div>}
    <div><dt>Bản nguồn có hiệu lực từ</dt><dd>{formatDate(basis.sourceStart)}</dd></div>
    <div><dt>Hợp đồng có hiệu lực từ</dt><dd>{formatDate(basis.contractStart)}</dd></div>
    {basis.appendixStart && <div><dt>Phụ lục có hiệu lực từ</dt><dd>{formatDate(basis.appendixStart)}</dd></div>}
    <div><dt>Kỳ tính phí gần nhất</dt><dd>{basis.lastPeriod || 'Chưa có'}</dd></div>
    {basis.periodEnd && <div><dt>Ngày cuối kỳ</dt><dd>{formatDate(basis.periodEnd)}</dd></div>}
  </dl>;
}

export function PriceVersionsPanel({ versions, customerCode, onReload, detail = false }: { versions: PriceVersion[]; customerCode: string; onReload: () => void; detail?: boolean }) {
  const navigate = useNavigate();
  const [editing, setEditing] = useState<Context>();
  const [review, setReview] = useState<{ version: PriceVersion; basis: Basis }>();
  const [recipient, setRecipient] = useState<PriceVersion>();
  const [people, setPeople] = useState<ContactPerson[]>([]);
  const [choice, setChoice] = useState('');
  const [error, setError] = useState('');
  const [term, setTerm] = useState('');
  const [date, setDate] = useState('');
  const visibleVersions = versions.filter(p => (!date || (p.appliedFrom && p.appliedFrom <= date && p.appliedTo && p.appliedTo >= date)) &&
      [p.contractCode,...p.items.map(l => l.name + ' ' + l.area)].join(' ').toLocaleLowerCase().includes(term.toLocaleLowerCase()));
  async function showBasis(version: PriceVersion) {
    setError('');
    try {
      const basis = await apiRequest<Basis>(root(version.code) + '/date-basis');
      setReview({ version, basis });
    } catch (e) { setError(errorText(e)); }
  }
  async function revise(code: string) {
    setError('');
    try {
      const context = await getContext(code);
      if (context.working) navigate('/bang-gia/' + encodeURIComponent(context.working.code));
      else setEditing(context);
    } catch (e) { setError(errorText(e)); }
  }
  async function select(p: PriceVersion) {
    setError('');
    try { const contacts = await currentContacts(customerCode);
      setPeople(contacts); setChoice(contacts.find(c => c.id === p.recipientContactId)?.id ?? ''); setRecipient(p);
    } catch (e) { setError(errorText(e)); }
  }
  async function saveRecipient() {
    if (!recipient || !choice) return;
    try { await apiRequest(root(recipient.code) + '/recipient/' + choice, { method: 'PUT' }); setRecipient(undefined); onReload(); }
    catch (e) { setError(errorText(e)); }
  }
  return <section className={detail ? 'price-actions-inline' : 'customer-card customer-form'}>
    {!detail && <div className="customer-card__heading"><h2>Bảng giá theo hợp đồng</h2></div>}
    {!detail && <div className="customer-form__grid"><InputField label="Hợp đồng, dịch vụ hoặc khu vực" value={term} onChange={e => setTerm(e.target.value)} />
      <InputField label="Tra giá đã áp dụng tại ngày" type="date" value={date} onChange={e => setDate(e.target.value)} /></div>}
    {error && <div className="price-actions-inline__alert"><Alert tone="warning" title={error} /></div>}
    {!detail && !visibleVersions.length && <p>Chưa có phiên bản phù hợp với điều kiện tra cứu.</p>}
    {visibleVersions
      .map(p => <article key={p.id} className={detail ? 'price-actions-inline' : 'directory-person'} aria-label={'Phiên bản ' + p.version}>{!detail && <div>
        <h3>{p.contractCode} · Phiên bản {p.version} · {priceStatusLabel(p.status)}</h3>
        <p>Thời hạn {p.from} – {p.to}{p.sourceVersion && ' · Nguồn từ phiên bản ' + p.sourceVersion}</p>
        {p.appliedFrom && <p>Khoảng áp dụng đã ghi nhận · {p.appliedFrom} – {p.appliedTo}</p>}
        {p.replacedByVersion && <p>Được thay thế bởi phiên bản {p.replacedByVersion}</p>}
        {p.reason && <p>Lý do điều chỉnh · {p.reason}</p>}
        {p.status === 'Approved' && <><p>{waits[p.readiness.code]}</p>{p.readiness.missing.length > 0 &&
          <p>Còn thiếu lượt gửi thành công · {p.readiness.missing.map(s => s === 'Customer' ? 'Khách hàng' : 'Kế toán').join(', ')}</p>}</>}
        {p.readiness.conflicts.map(c => <p key={c.priceId + c.service + c.area}>Trùng phiên bản {c.version} · {c.service} · {c.area} · {c.from} – {c.to}</p>)}
        {p.readiness.billingReviewPending && <p>Đang chờ nguồn Kế toán để rà các dòng thanh toán bị ảnh hưởng do gửi muộn.</p>}
        {p.readiness.customerNotice === 'Pending' && <p>Thông báo hiệu lực cho khách hàng đang chờ gửi.</p>}
        {p.readiness.customerNotice === 'Sent' && <p>Đã gửi thông báo hiệu lực cho khách hàng.</p>}
        {p.reselectRecipient && <p>Người nhận đã bị loại. Chọn lại trước khi gửi chính thức.</p>}
        {p.items.map(l => <p key={l.serviceId + l.areaId}>{[l.name, l.area].filter(Boolean).join(' · ')} · {formatRate(l.priceText)} / {l.unit}</p>)}
        {p.status === 'Draft' && <p>{p.confirmed ? 'Đã có xác nhận cho nội dung hiện tại. Chờ luồng trình duyệt.' : 'Chờ xác nhận của khách hàng cho đúng nội dung phiên bản.'}</p>}
      </div>}<div className={detail ? 'price-actions-inline' : 'directory-actions'}>
        {!detail && <Link to={'/bang-gia/' + encodeURIComponent(p.code)}>Mở chi tiết bảng giá {p.code}</Link>}
        {p.sourceVersion && <Button variant="ghost" onClick={() => void showBasis(p)}>Đối chiếu căn cứ ngày</Button>}
        {p.canManage && ['Approved','Effective'].includes(p.status) &&
          <Button variant="secondary" onClick={() => void revise(p.code)}>Tạo phiên bản mới</Button>}
        {p.canManage && p.status === 'Approved' && p.readiness.missing.includes('Customer') && !awaitingReceipt(p) &&
          <Button variant="secondary" onClick={() => void select(p)}>Chọn người nhận</Button>}
      </div></article>)}
    {review && <Dialog title={'Căn cứ ngày của phiên bản ' + review.version.version} onClose={() => setReview(undefined)}
      actions={<Button variant="secondary" onClick={() => setReview(undefined)}>Đóng</Button>}>
      <div className="directory-dialog"><p>{review.version.contractCode} · {priceStatusLabel(review.version.status)}</p>
        <p>Ngày bắt đầu đã ghi · {review.version.from}</p><DateBasis basis={review.basis} />
        {review.version.from < review.basis.earliest && <p>Đã phát sinh kỳ tính phí ảnh hưởng đến ngày đã chọn.</p>}
      </div></Dialog>}
    {editing && <RevisionDialog context={editing} onClose={() => setEditing(undefined)} onSaved={() => { setEditing(undefined); onReload(); }} />}
    {recipient && <Dialog title="Chọn người nhận bảng giá" onClose={() => setRecipient(undefined)} actions={<Button disabled={!choice} onClick={() => void saveRecipient()}>Xác nhận</Button>}>
      <div className="directory-dialog"><label>Người liên hệ hiện hành<select value={choice} onChange={e => setChoice(e.target.value)}><option value="">Chọn người nhận</option>
        {people.map(p => <option value={p.id} key={p.id}>{p.name} · {p.email || p.phone}</option>)}</select></label>
        {!people.length && <p>Bổ sung người nhận tại màn Chỉnh sửa khách hàng.</p>}{error && <p role="alert">{error}</p>}</div></Dialog>}
  </section>;
}

function RevisionDialog({ context, onClose, onSaved }: { context: Context; onClose: () => void; onSaved: () => void }) {
  const current = context.source;
  const defaults = { from: context.basis.earliest, to: current.to ?? '', appendix: '', reason: '', rates: current.items.map(i => i.priceText) };
  const fromDraft = (d: RevisionValues) => ({ from: d.from, to: d.to, appendix: d.appendix, reason: d.reason,
    rates: current.items.map(l => d.rates.find(r => r.serviceId === l.serviceId && (r.areaId ?? '') === (l.areaId ?? ''))?.price ?? '') });
  const [from, setFrom] = useState(defaults.from);
  const [to, setTo] = useState(defaults.to);
  const [appendix, setAppendix] = useState(defaults.appendix);
  const [rates, setRates] = useState(defaults.rates);
  const [reason, setReason] = useState(defaults.reason);
  const apply = (v: typeof defaults) => { setFrom(v.from); setTo(v.to); setAppendix(v.appendix); setReason(v.reason); setRates(v.rates); };
  const changed = JSON.stringify({ from, to, appendix, reason, rates }) !== JSON.stringify(defaults);
  const [basis, setBasis] = useState<Basis | null>(context.basis);
  const [refresh, setRefresh] = useState(0);
  const [error, setError] = useState('');
  const [attempted, setAttempted] = useState(false);
  const { touched, touch, reset: resetTouched } = useTouched<string>();
  const [busy, setBusy] = useState(false);
  const [refer, setRefer] = useState(false);
  const [period, setPeriod] = useState(context.basis.lastPeriod ?? '');
  const [service, setService] = useState(current.items[0]?.serviceId ?? '');
  const [reference, setReference] = useState('');
  const [referReason, setReferReason] = useState('');
  const [referralFeedback, setReferralFeedback] = useState<{ sent: true } | { sent: false; message: string }>();
  const feedbackElement = useRef<HTMLDivElement>(null);
  const [referKey, setReferKey] = useState(() => crypto.randomUUID());
  const [formStore] = useState(() => draftStore<RevisionValues>(draftKeys.revisePriceList(current.code)));
  const draft = useFormDraft({
    store: formStore,
    value: { from, to, appendix, reason,
      rates: current.items.map((l, i) => ({ serviceId: l.serviceId, areaId: l.areaId || null, price: rates[i] })) },
    dirty: changed,
    enabled: !busy,
    onRestore: (d) => apply(fromDraft(d)),
    onReset: () => { apply(defaults); setAttempted(false); resetTouched(); },
  });
  useEffect(() => {
    if (referralFeedback) feedbackElement.current?.scrollIntoView({ block: 'nearest' });
  }, [referralFeedback]);
  useEffect(() => {
    let active = true; setBasis(null);
    const search = new URLSearchParams({ useSelection: 'true' });
    if (from) search.set('proposed',from);
    if (appendix) search.set('appendix',appendix);
    const timer = setTimeout(() => getContext(current.code,'?' + search).then(v => { if (active) { setBasis(v.basis); setError(''); } })
      .catch(e => { if (active) setError(errorText(e)); }),150);
    return () => { active = false; clearTimeout(timer); };
  }, [current.id,from,appendix,refresh]);
  const found: Record<string, string | undefined> = {
    from: !from ? 'Chọn ngày bắt đầu.' : basis && from < basis.earliest ? `Ngày bắt đầu phải từ ${formatDate(basis.earliest)}.`
      : basis && from > basis.contractEnd ? `Ngày bắt đầu không được sau ${formatDate(basis.contractEnd)}.` : undefined,
    to: !to ? 'Chọn ngày kết thúc.' : from && to < from ? 'Ngày kết thúc phải từ ngày bắt đầu trở đi.'
      : basis && to > basis.contractEnd ? `Ngày kết thúc không được sau ${formatDate(basis.contractEnd)}.` : undefined,
    reason: reason.trim() ? undefined : 'Nhập lý do điều chỉnh.',
    ...Object.fromEntries(rates.map((v, i) => [`rate-${i}`, /^\d{1,17}([.,]\d{1,2})?$/.test(v.trim()) ? undefined : 'Nhập số, tối đa hai chữ số thập phân.'])),
  };
  const errorOf = (field: string) => attempted || touched.has(field) ? found[field] : undefined;
  const leave = (field: string) => (event: FocusEvent) => { if (leftField(event)) touch(field); };
  async function save() {
    if (!basis || busy) return;
    if (Object.values(found).some(Boolean)) { setAttempted(true); focusFirstError(); return; }
    await draft.flush();
    setBusy(true);
    try { await apiRequest(root(current.code) + '/revisions', {
      method: 'POST', body: JSON.stringify({ from,to,reason,appendixId: appendix || null,contentKey:current.contentKey,
        rates: current.items.map((l,i) => ({ serviceId:l.serviceId,areaId:l.areaId,price:rates[i].trim().replace(',', '.') })) }) });
      draft.done(); onSaved(); }
    catch(e) {
      if (e instanceof ApiError && e.detail.basis) setBasis(e.detail.basis as Basis);
      if (e instanceof ApiError && e.code === 'BILLING_SOURCE_UNAVAILABLE') setBasis(null);
      setError(errorText(e));
    }
    finally { setBusy(false); }
  }
  async function sendReferral() {
    if (busy) return;
    setBusy(true);
    setReferralFeedback(undefined);
    try {
      await apiRequest(root(current.code) + '/accounting-requests', {
        method: 'POST',
        headers: { 'Idempotency-Key': referKey },
        body: JSON.stringify({ period, serviceId: service, reason: referReason, basis: reference }),
      });
      setReferralFeedback({ sent: true });
      setRefer(false);
      setReferKey(crypto.randomUUID());
    } catch (e) {
      setReferralFeedback({ sent: false, message: errorText(e) });
    } finally {
      setBusy(false);
    }
  }
  const close = () => { if (busy) return; void draft.flush(); onClose(); };
  return <Dialog title="Tạo phiên bản mới" role="dialog" className="price-revision-dialog" width={960}
    onClose={close} actions={<><DraftNote draft={draft} />
    <Button variant="secondary" disabled={busy} onClick={close}>Đóng</Button>
    <Button disabled={!basis || busy} onClick={() => void save()}>Lưu dự thảo</Button></>}>
    <div className="price-revision-dialog__body">
      <DraftBanner draft={draft} disabled={busy} />
      <section className="price-revision-dialog__section">
        <h3>Nguồn và hiệu lực</h3>
        <dl className="price-revision-dialog__grid">
          <div><dt>Bảng giá nguồn</dt><dd>{context.source.code}</dd></div>
          <div><dt>Phiên bản nguồn</dt><dd>{context.source.version}</dd></div>
          <div><dt>Mã hợp đồng</dt><dd>{context.source.contractCode}</dd></div>
        </dl>
        <div className="price-revision-dialog__grid">
          <SelectField label="Phụ lục làm căn cứ" placeholder="Không dùng phụ lục" value={appendix} onChange={setAppendix}
            options={context.appendices.map(item => ({ value: item.id, label: `${item.code} · ${item.title}` }))} />
          <InputField label="Ngày bắt đầu" required type="date" value={from} error={errorOf('from')} onBlur={leave('from')} onChange={event => setFrom(event.target.value)} />
          <InputField label="Ngày kết thúc" required type="date" value={to} error={errorOf('to')} onBlur={leave('to')} onChange={event => setTo(event.target.value)} />
        </div>
        {basis ? <>
          <p className="price-revision-dialog__hint">Có thể bắt đầu từ {formatDate(basis.earliest)} đến {formatDate(basis.contractEnd)}.</p>
          <details><summary>Căn cứ ngày hiệu lực</summary><DateBasis basis={basis} showRange={false} /></details>
        </> : <div>Đang xác minh kỳ tính phí. <Button variant="ghost" onClick={() => setRefresh(n => n + 1)}>Kiểm tra lại</Button></div>}
      </section>
      <section className="price-revision-dialog__section">
        <h3>Đơn giá</h3>
        <p className="price-revision-dialog__hint">Lập bảng giá mới nếu cần đổi dịch vụ hoặc hợp đồng.</p>
        {current.items.map((line, index) => <div className="price-revision-dialog__rate" key={line.id ?? index}>
          <div><span>Dịch vụ</span><strong>{line.name}</strong></div>
          {line.area && <div><span>Khu vực</span><strong>{line.area}</strong></div>}
          <div><span>Đơn vị</span><strong>{line.unit || '—'}</strong></div>
          <InputField label="Đơn giá mới" inputMode="decimal" value={rates[index]} error={errorOf(`rate-${index}`)} onBlur={leave(`rate-${index}`)}
            onChange={event => setRates(rates.map((value, rateIndex) => rateIndex === index ? event.target.value : value))} />
        </div>)}
      </section>
      <section className="price-revision-dialog__section">
        <TextAreaField label="Lý do điều chỉnh" required value={reason} maxLength={5000} error={errorOf('reason')} onBlur={leave('reason')}
          onChange={event => setReason(event.target.value)} />
      </section>
      <section className="price-revision-dialog__section">
        <Button variant="secondary" disabled={busy} aria-expanded={refer} onClick={() => { setReferralFeedback(undefined); setRefer(v => !v); }}>Đề nghị Kế toán xử lý kỳ đã tính</Button>
        {refer && <>
          <div className="price-revision-dialog__grid">
            <SelectField label="Dịch vụ" placeholder="Chọn dịch vụ" disabled={busy} value={service} onChange={setService}
              options={[...new Map(current.items.map(line => [line.serviceId, { value: line.serviceId, label: line.name }])).values()]} />
            <InputField label="Kỳ tính phí" type="month" disabled={busy} value={period} onChange={event => setPeriod(event.target.value)} />
          </div>
          <TextAreaField label="Lý do đề nghị" disabled={busy} value={referReason} onChange={event => setReferReason(event.target.value)} />
          <TextAreaField label="Căn cứ đề nghị" disabled={busy} value={reference} onChange={event => setReference(event.target.value)} />
          <Button disabled={busy || !service || !period || !reference.trim() || !referReason.trim()} onClick={() => void sendReferral()}>Chuyển Kế toán</Button>
        </>}
        {referralFeedback && <div ref={feedbackElement}>
          {referralFeedback.sent
            ? <p role="status">Đã chuyển đề nghị đến Kế toán.</p>
            : <Alert tone="warning" title={referralFeedback.message} />}
        </div>}
      </section>
      {error && <Alert tone="warning" title={error} />}
    </div>
  </Dialog>;
}
