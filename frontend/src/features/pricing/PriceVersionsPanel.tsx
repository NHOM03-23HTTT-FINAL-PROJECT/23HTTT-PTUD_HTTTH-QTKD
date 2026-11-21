import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError, apiRequest } from '@/lib/http/client';
import { currentContacts, type ContactPerson } from '@/features/customers/api/customerDirectoryApi';
import type { PriceListVersion } from '@/features/customers/types/customerRecords';

type Line = { id: string; name: string; area: string; serviceId: string; areaId: string; unit: string; price: number; priceText: string };
export type PriceVersion = Omit<PriceListVersion, 'items'> & {
  status: string; appliedFrom?: string; appliedTo?: string; sourceVersion?: number; replacedByVersion?: number; reason?: string; appendixId?: string;
  readiness: { code: string; billingReviewPending: boolean; customerNotice?: 'Pending' | 'Sent'; deliveries: { party: string; channel: string; state: string; at: string }[]; missing: string[]; conflicts: { priceId: string; version: number; service: string; area: string; from: string; to: string }[] };
  recipientContactId?: string; reselectRecipient: boolean; canManage: boolean; confirmed: boolean; contentKey: string; items: Line[];
};
type Basis = { sourceStart: string; contractStart: string; contractEnd: string; appendixStart?: string; lastPeriod?: string; periodEnd?: string; earliest: string };
type Context = { source: PriceVersion; working?: PriceVersion; basis: Basis; appendices: { id: string; code: string; title: string }[] };
const status: Record<string, string> = { Draft: 'Dự thảo', Approved: 'Đã duyệt', Effective: 'Đang áp dụng', Expired: 'Hết hiệu lực',
  Superseded: 'Bị thay thế', Submitted: 'Chờ duyệt', UnderReview: 'Đang duyệt', RevisionRequested: 'Yêu cầu chỉnh sửa', Rejected: 'Bị từ chối', Cancelled: 'Đã hủy' };
export const priceStatusLabel = (value: string) => status[value] ?? value;
const deliveryLabel: Record<string, string> = { Sent: 'Đã gửi', Failed: 'Gửi thất bại', Pending: 'Chờ đối soát gửi', Blocked: 'Chờ đối soát gửi', Cancelled: 'Đã hủy lượt gửi' };
const awaitingReceipt = (p: PriceVersion) => p.readiness.deliveries.some(d => d.party === 'customer' && ['Pending', 'Blocked'].includes(d.state));
const waits: Record<string, string> = { NOT_DUE: 'Chưa đến ngày bắt đầu.', WAIT_DELIVERY: 'Chờ kết quả gửi chính thức.',
  WAIT_CONTRACT: 'Chờ hợp đồng đủ điều kiện.', WAIT_PREDECESSOR: 'Chờ xác định khoảng áp dụng của bản liền trước.',
  NO_LINES: 'Bảng giá thiếu dòng giá.', SCOPE_CONFLICT: 'Trùng khoảng áp dụng.', SAME_DAY_APPLIED: 'Bản cũ cùng ngày đã áp dụng. Chờ quyết định nghiệp vụ.',
  READY: 'Đã đủ điều kiện. Đang chờ tác vụ áp dụng.' };
function errorText(error: unknown) {
  const code = error instanceof ApiError ? error.code : '';
  const messages: Record<string, string> = { BILLING_SOURCE_UNAVAILABLE: 'Chưa xác minh được nguồn kỳ tính phí. Hãy thử lại.',
    PRICE_DATE_OUTSIDE_RANGE: 'Ngày nằm ngoài khoảng cho phép. Đối chiếu lại căn cứ kỳ tính phí.',
    PRICE_NEW_SCOPE: 'Khi đổi dịch vụ hoặc khu vực, hãy lập bảng giá mới.', PRICE_SOURCE_INELIGIBLE: 'Bản nguồn đã hết hạn hoặc bị thay thế.',
    PRICE_CHANGED: 'Nội dung bảng giá đã thay đổi. Mở lại để đối chiếu bản mới nhất.',
    PRICE_RESELECT_CONTACT: 'Người nhận đã rời danh sách hiện hành. Hãy chọn lại.',
    PRICE_APPLICATION_PENDING: 'Đã ghi nhận việc gửi. Bảng giá đang chờ áp dụng. Có thể thử áp dụng lại.',
    PRICE_DELIVERY_UNCONFIRMED: 'Đang chờ đối soát kết quả gửi email. Kiểm tra nhật ký máy chủ thư trước khi xử lý tiếp.',
    PRICE_DELIVERY_FAILED: 'Gửi email chưa thành công. Kiểm tra người nhận rồi gửi lại.',
    PRICE_NOT_APPROVED: 'Chỉ gửi chính thức sau khi bảng giá đã duyệt.',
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
const root = (id: string) => '/prices/' + id;
const getContext = (id: string, query = '') => apiRequest<Context>(root(id) + '/revision-context' + query);

function DateBasis({ basis }: { basis: Basis }) {
  return <div className="directory-person"><div><strong>Khoảng ngày bắt đầu cho phép · {basis.earliest} đến {basis.contractEnd}</strong>
    <p>Bản nguồn từ {basis.sourceStart} · Hợp đồng từ {basis.contractStart}{basis.appendixStart && ' · Phụ lục từ ' + basis.appendixStart}</p>
    <p>{basis.lastPeriod ? 'Kỳ gần nhất ' + basis.lastPeriod + ' · Ngày cuối kỳ ' + basis.periodEnd : 'Đã đối chiếu, chưa có kỳ tính phí sử dụng các phiên bản liên quan.'}</p></div></div>;
}
export function PriceDetailVersions({ id, code, revision, onChange }: { id: string; code: string; revision: string; onChange: () => void }) {
  const { can } = useAuth();
  const allowed = can('prices.manage');
  const [rows, setRows] = useState<PriceVersion[]>([]);
  const [attempt, setAttempt] = useState(0);
  const [error, setError] = useState('');
  useEffect(() => {
    if (!allowed) return;
    let current = true;
    apiRequest<PriceVersion[]>('/customers/' + encodeURIComponent(code) + '/records/priceLists')
      .then(data => { if (current) { setRows(data.filter(p => p.id === id)); setError(''); } })
      .catch(e => { if (current) setError(errorText(e)); });
    return () => { current = false; };
  }, [allowed, code, id, attempt, revision]);
  if (!allowed) return null;
  return <div id="price-version-actions">{error && <Alert tone="warning" title={error} action={<Button onClick={() => setAttempt(a => a + 1)}>Thử lại</Button>} />}
    {!!rows.length && <PriceVersionsPanel versions={rows} customerCode={code} detail onReload={() => { setAttempt(a => a + 1); onChange(); }} />}</div>;
}

export function PriceVersionsPanel({ versions, customerCode, onReload, detail = false }: { versions: PriceVersion[]; customerCode: string; onReload: () => void; detail?: boolean }) {
  const [editing, setEditing] = useState<Context>();
  const [review, setReview] = useState<{ version: PriceVersion; basis: Basis }>();
  const [recipient, setRecipient] = useState<PriceVersion>();
  const [people, setPeople] = useState<ContactPerson[]>([]);
  const [choice, setChoice] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [cancel, setCancel] = useState<PriceVersion>();
  const [reason, setReason] = useState('');
  async function action(p: PriceVersion, command: string) {
    setError(''); setBusy(true);
    try {
      await apiRequest(root(p.id) + '/' + command, { method: 'POST', body: JSON.stringify({ contentKey: p.contentKey, reason }) });
      setCancel(undefined); setReason(''); onReload();
    } catch (e) { setError(errorText(e)); onReload(); }
    finally { setBusy(false); }
  }
  const [term, setTerm] = useState('');
  const [date, setDate] = useState('');
  const visibleVersions = versions.filter(p => (!date || (p.appliedFrom && p.appliedFrom <= date && p.appliedTo && p.appliedTo >= date)) &&
      [p.contractCode,...p.items.map(l => l.name + ' ' + l.area)].join(' ').toLocaleLowerCase().includes(term.toLocaleLowerCase()));
  async function showBasis(version: PriceVersion) {
    setError('');
    try {
      const basis = await apiRequest<Basis>('/customers/' + encodeURIComponent(customerCode) + '/prices/' + version.id + '/date-basis');
      setReview({ version, basis });
    } catch (e) { setError(errorText(e)); }
  }
  async function revise(id: string) {
    setError('');
    try { setEditing(await getContext(id)); } catch (e) { setError(errorText(e)); }
  }
  async function select(p: PriceVersion) {
    setError('');
    try { const contacts = await currentContacts(customerCode);
      setPeople(contacts); setChoice(contacts.find(c => c.id === p.recipientContactId)?.id ?? ''); setRecipient(p);
    } catch (e) { setError(errorText(e)); }
  }
  async function saveRecipient() {
    if (!recipient || !choice) return;
    try { await apiRequest(root(recipient.id) + '/recipient/' + choice, { method: 'PUT' }); setRecipient(undefined); onReload(); }
    catch (e) { setError(errorText(e)); }
  }
  return <section className="customer-card customer-form"><div className="customer-card__heading"><h2>Bảng giá theo hợp đồng</h2></div>
    <div className="customer-form__grid" hidden={detail}><InputField label="Hợp đồng, dịch vụ hoặc khu vực" value={term} onChange={e => setTerm(e.target.value)} />
      <InputField label="Tra giá đã áp dụng tại ngày" type="date" value={date} onChange={e => setDate(e.target.value)} /></div>
    {error && <Alert tone="warning" title={error} />}
    {!visibleVersions.length && <p>Chưa có phiên bản phù hợp với điều kiện tra cứu.</p>}
    {visibleVersions
      .map(p => <article key={p.id} className="directory-person" aria-label={'Phiên bản ' + p.version}><div>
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
        {p.readiness.deliveries?.map((d,i) => <p key={i}>{d.party === 'customer' ? 'Khách hàng · Email' : 'Kế toán · Nội bộ'} · {deliveryLabel[d.state] ?? d.state} · {new Date(d.at).toLocaleString('vi-VN')}</p>)}
        {p.items.map(l => <p key={l.serviceId + l.areaId}>{l.name} · {l.area} · {formatRate(l.priceText)} / {l.unit}</p>)}
        {p.status === 'Draft' && <p>{p.confirmed ? 'Đã có xác nhận cho nội dung hiện tại. Chờ luồng trình duyệt.' : 'Chờ xác nhận của khách hàng cho đúng nội dung phiên bản.'}</p>}
      </div><div className="directory-actions">
        {!detail && <Link to={'/bang-gia/' + encodeURIComponent(p.code)}>Mở chi tiết bảng giá {p.code}</Link>}
        {p.canManage && p.status === 'Approved' && <>
          {p.readiness.missing.includes('Customer') && !awaitingReceipt(p) && <Button disabled={busy} onClick={() => void action(p, 'official/customer')}>Gửi chính thức cho khách hàng</Button>}
          {p.readiness.code === 'READY' && <Button disabled={busy} onClick={() => void action(p, 'retry-application')}>Thử áp dụng lại</Button>}
          {p.readiness.missing.includes('Accounting') && <Button disabled={busy} onClick={() => void action(p, 'official/accounting')}>Gửi nội bộ cho Kế toán</Button>}
        </>}
        {p.canManage && ['Draft','Rejected','RevisionRequested'].includes(p.status) && <Button variant="ghost" onClick={() => { setReason(''); setCancel(p); }}>Hủy bảng giá</Button>}
        {p.sourceVersion && <Button variant="ghost" onClick={() => void showBasis(p)}>Đối chiếu căn cứ ngày</Button>}
        {p.canManage && (['Approved','Effective'].includes(p.status) || p.sourceVersion && ['Draft','Submitted','UnderReview','RevisionRequested','Rejected'].includes(p.status)) &&
          <Button variant="secondary" onClick={() => void revise(p.id)}>{['Approved','Effective'].includes(p.status) ? 'Tạo phiên bản mới' : 'Mở phiên bản'}</Button>}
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
    {cancel && <Dialog title="Hủy bảng giá" onClose={() => setCancel(undefined)} actions={<Button disabled={busy || !reason.trim()} onClick={() => void action(cancel,'cancel')}>Xác nhận hủy</Button>}>
      <TextAreaField label="Lý do hủy" value={reason} onChange={e => setReason(e.target.value)} />
      {error && <Alert tone="warning" title={error} />}
    </Dialog>}
    {recipient && <Dialog title="Chọn người nhận bảng giá" onClose={() => setRecipient(undefined)} actions={<Button disabled={!choice} onClick={() => void saveRecipient()}>Xác nhận</Button>}>
      <div className="directory-dialog"><label>Người liên hệ hiện hành<select value={choice} onChange={e => setChoice(e.target.value)}><option value="">Chọn người nhận</option>
        {people.map(p => <option value={p.id} key={p.id}>{p.name} · {p.email || p.phone}</option>)}</select></label>
        {!people.length && <p>Bổ sung người nhận tại màn Chỉnh sửa khách hàng.</p>}{error && <p role="alert">{error}</p>}</div></Dialog>}
  </section>;
}

function RevisionDialog({ context, onClose, onSaved }: { context: Context; onClose: () => void; onSaved: () => void }) {
  const current = context.working ?? context.source;
  const [from, setFrom] = useState(context.working?.from ?? context.basis.earliest);
  const [to, setTo] = useState(current.to ?? '');
  const [appendix, setAppendix] = useState(context.working?.appendixId ?? '');
  const [rates, setRates] = useState(current.items.map(i => i.priceText));
  const [reason, setReason] = useState(context.working?.reason ?? '');
  const [basis, setBasis] = useState<Basis | null>(context.basis);
  const [refresh, setRefresh] = useState(0);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [refer, setRefer] = useState(false);
  const [period, setPeriod] = useState(context.basis.lastPeriod ?? '');
  const [service, setService] = useState(current.items[0]?.serviceId ?? '');
  const [reference, setReference] = useState('');
  const [referReason, setReferReason] = useState('');
  const [referralFeedback, setReferralFeedback] = useState<{ sent: true } | { sent: false; message: string }>();
  const feedbackElement = useRef<HTMLDivElement>(null);
  const [referKey, setReferKey] = useState(() => crypto.randomUUID());
  useEffect(() => {
    if (referralFeedback) feedbackElement.current?.scrollIntoView({ block: 'nearest' });
  }, [referralFeedback]);
  const locked = !!context.working && !['Draft','RevisionRequested'].includes(context.working.status);
  useEffect(() => {
    let active = true; setBasis(null);
    const search = new URLSearchParams({ useSelection: 'true' });
    if (from) search.set('proposed',from);
    if (appendix) search.set('appendix',appendix);
    const timer = setTimeout(() => getContext(current.id,'?' + search).then(v => { if (active) { setBasis(v.basis); setError(''); } })
      .catch(e => { if (active) setError(errorText(e)); }),150);
    return () => { active = false; clearTimeout(timer); };
  }, [current.id,from,appendix,refresh]);
  async function save() {
    if (!basis || busy || locked) return;
    if (!from || from < basis.earliest || to < from || to > basis.contractEnd) { setError('Chọn ngày trong khoảng cho phép.'); return; }
    if (!reason.trim() || rates.some(v => !/^\d{1,17}([.,]\d{1,2})?$/.test(v.trim()))) { setError('Nhập lý do và đơn giá hợp lệ với tối đa hai chữ số thập phân.'); return; }
    setBusy(true);
    try { await apiRequest(root(current.id) + (context.working ? '/revision' : '/revisions'), {
      method: context.working ? 'PUT' : 'POST', body: JSON.stringify({ from,to,reason,appendixId: appendix || null,contentKey:current.contentKey,
        rates: current.items.map((l,i) => ({ serviceId:l.serviceId,areaId:l.areaId,price:rates[i].trim().replace(',', '.') })) }) }); onSaved(); }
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
      await apiRequest(root(current.id) + '/accounting-requests', {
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
  return <Dialog title={context.working ? 'Phiên bản điều chỉnh ' + current.version : 'Tạo phiên bản mới'} width={680}
    onClose={() => { if (!busy) onClose(); }} actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Đóng</Button>
    {!locked && <Button disabled={!basis || busy} onClick={() => void save()}>Lưu dự thảo</Button>}</>}>
    <div className="directory-dialog"><p>Bản nguồn · {context.source.contractCode} · Phiên bản {context.source.version}</p>
      {locked && <p>{status[current.status]} · Đối chiếu căn cứ trước quyết định duyệt.</p>}
      <TextAreaField label="Lý do điều chỉnh" required value={reason} disabled={locked} onChange={e => setReason(e.target.value)} />
      {current.items.map((l,i) => <InputField key={l.id ?? i} label={'Đơn giá · ' + l.name + ' · ' + l.area + ' / ' + l.unit} value={rates[i]} disabled={locked}
        onChange={e => setRates(rates.map((v,j) => i === j ? e.target.value : v))} />)}
      <p>Để thêm hoặc bỏ dịch vụ, thay đổi khu vực hoặc hợp đồng, hãy lập bảng giá mới.</p>
      <label>Phụ lục làm căn cứ<select disabled={locked} value={appendix} onChange={e => setAppendix(e.target.value)}><option value="">Không sử dụng phụ lục</option>
        {context.appendices.map(a => <option key={a.id} value={a.id}>{a.code} · {a.title}</option>)}</select></label>
      <InputField label="Ngày bắt đầu" required type="date" value={from} disabled={locked} onChange={e => setFrom(e.target.value)} />
      <InputField label="Ngày kết thúc" required type="date" value={to} disabled={locked} onChange={e => setTo(e.target.value)} />
      {basis ? <DateBasis basis={basis} /> : <div>Đang chờ xác minh kỳ tính phí. <Button variant="ghost" onClick={() => setRefresh(n => n + 1)}>Kiểm tra lại</Button></div>}
      {context.working && <p>{current.confirmed ? 'Đã xác nhận đúng nội dung phiên bản.' : 'Chờ xác nhận nội dung phiên bản.'} Trình và duyệt qua quy trình phê duyệt bảng giá.</p>}
      <Button variant="secondary" disabled={busy} onClick={() => { setReferralFeedback(undefined); setRefer(v => !v); }}>Đề nghị Kế toán xử lý kỳ đã tính</Button>
      {refer && <><InputField label="Kỳ tính phí" type="month" disabled={busy} value={period} onChange={e => setPeriod(e.target.value)} />
        <label>Dịch vụ<select disabled={busy} value={service} onChange={e => setService(e.target.value)}>{current.items.map(l => <option key={l.serviceId + l.areaId} value={l.serviceId}>{l.name}</option>)}</select></label>
        <TextAreaField label="Lý do đề nghị" disabled={busy} value={referReason} onChange={e => setReferReason(e.target.value)} />
        <TextAreaField label="Căn cứ đề nghị" disabled={busy} value={reference} onChange={e => setReference(e.target.value)} />
        <Button disabled={busy || !period || !reference.trim() || !referReason.trim()} onClick={() => void sendReferral()}>Chuyển Kế toán</Button></>}
      {referralFeedback && <div ref={feedbackElement}>
        {referralFeedback.sent
          ? <p role="status">Đã chuyển đề nghị đến Kế toán.</p>
          : <Alert tone="warning" title={referralFeedback.message} />}
      </div>}
      {error && <Alert tone="warning" title={error} />}
    </div>
  </Dialog>;
}
