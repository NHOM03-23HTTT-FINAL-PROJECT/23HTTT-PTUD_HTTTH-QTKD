import { useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { currentContacts } from '@/features/customers/api/customerDirectoryApi';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatDateTime, todayIso } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListFull } from '../types/priceList';
import { priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = { data: PriceListFull; onClose: () => void; onSent: (data: PriceListFull, channel: 'Email' | 'ExportFile') => void };
type Choice = { id: string; name: string; email: string };
type Handover = { token: string; person: string; date: string };

function pendingHandover(key: string): Handover | null {
  const saved = sessionStorage.getItem(key);
  if (!saved) return null;
  try { return JSON.parse(saved) as Handover; } catch { return null; }
}

export function SendPriceListDialog({ data, onClose, onSent }: Props) {
  const p = data.priceList;
  const { user } = useAuth();
  const storageKey = `price-handover:${user?.id}:${p.id}:${p.version}`;
  const [handover, setHandover] = useState<Handover | null>(() => pendingHandover(storageKey));
  const [channel, setChannel] = useState<'Email' | 'ExportFile'>(handover ? 'ExportFile' : 'Email');
  const [contactId, setContactId] = useState(data.customerContact.id ?? '');
  const [choices, setChoices] = useState<Choice[] | null>(null);
  const [recipient, setRecipient] = useState(data.customerContact.email ? `${data.customerContact.name ?? ''} <${data.customerContact.email}>`.trim() : '');
  const [subject, setSubject] = useState(`[ABC Logistics] Bảng giá ${p.code} – đề nghị xác nhận`);
  const [body, setBody] = useState(`Kính gửi ${data.customerContact.name ?? 'Quý khách'}, ABC Logistics gửi bảng giá dịch vụ áp dụng từ ${p.effectiveFrom} đến ${p.effectiveTo} theo hợp đồng ${p.contractCode}. Đề nghị Quý công ty xem xét và phản hồi xác nhận.`);
  const [person, setPerson] = useState(handover?.person ?? `${data.customerContact.name ?? ''} – ${p.customerName}`);
  const [date, setDate] = useState(handover?.date ?? todayIso());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const fields = priceListFieldErrors(error);

  async function reloadContacts() {
    setBusy(true);
    try {
      const latest = (await currentContacts(p.customerCode)).filter(c => c.email);
      setChoices(latest); setContactId(''); setRecipient(''); setError(null);
    } catch {
      setError(new ApiError('CONTACTS_UNAVAILABLE', 503));
    } finally { setBusy(false); }
  }

  async function submit() {
    setBusy(true);
    setError(null);
    try {
      if (channel === 'Email') {
        const address = /<([^>]+)>/.exec(recipient)?.[1] ?? recipient;
        const result = await priceListsApi.send(p.code, { channel, recipient: address.trim(), recipientContactId: contactId || null,
          contentVersion: p.version, subject, body });
        onSent(result, channel);
      } else if (!handover) {
        const fieldErrors: Record<string, string> = {};
        if (!person.trim() || person.trim().length > 254) fieldErrors.recipientName = 'Nhập tên người nhận trực tiếp, tối đa 254 ký tự.';
        if (!date || date > todayIso()) fieldErrors.handoverDate = 'Chọn ngày trao từ hôm nay trở về trước.';
        if (Object.keys(fieldErrors).length) throw new ApiError('VALIDATION', 422, { fieldErrors });
        const token = await priceListsApi.exportFile(p.code, p.version, 'docx', true);
        if (token) setHandover({ token, person: person.trim(), date });
      } else {
        // Keep the confirmation across a lost HTTP response or a page reload in this tab.
        sessionStorage.setItem(storageKey, JSON.stringify(handover));
        const result = await priceListsApi.send(p.code, { channel, recipientName: handover.person, handoverDate: handover.date,
          format: 'docx', contentVersion: p.version, handoverToken: handover.token });
        sessionStorage.removeItem(storageKey);
        onSent(result, channel);
      }
    } catch (e) {
      if (e instanceof ApiError && e.code === 'PRICE_RESELECT_CONTACT') {
        setChoices(Array.isArray(e.details.contacts) ? e.details.contacts as Choice[] : []);
        setRecipient(''); setContactId('');
      }
      if (e instanceof ApiError && e.code === 'HANDOVER_DOWNLOAD_REQUIRED') {
        sessionStorage.removeItem(storageKey); setHandover(null);
      }
      setError(e);
    } finally { setBusy(false); }
  }

  const unknown = error != null && !Object.keys(fields).length;
  const buttonText = channel === 'Email' ? 'Gửi email' : handover ? 'Xác nhận đã trao file' : 'Tải file Word';
  return (
    <Dialog title={`Gửi bảng giá ${p.code} cho khách hàng`} width={600} initialFocus="last" onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
        <Button onClick={submit} disabled={busy || (channel === 'Email' && choices !== null && !contactId)}>{buttonText}</Button>
      </>}>
      <div className="dialog__body price-dialog">
        <p className="price-card__hint">{channel === 'Email' ? 'Email kèm liên kết riêng để khách hàng trả lời Đồng ý hoặc Không đồng ý. Kiểm tra người nhận và nội dung trước khi gửi.' : 'Tải file Word, trao cho người nhận rồi xác nhận để lưu vào lịch sử.'}</p>
        <div className="scope-cards">
          {(['Email', 'ExportFile'] as const).map(c => (
            <label key={c} className={`scope-card${channel === c ? ' scope-card--on' : ''}`}>
              <input type="radio" name="channel" disabled={busy || !!handover} checked={channel === c} onChange={() => { setChannel(c); setError(null); }} />
              <span><strong>{c === 'Email' ? 'Gửi qua email' : 'Export file (gặp trực tiếp)'}</strong>
                <small>{c === 'Email' ? 'Gửi email kèm file bảng giá.' : 'Ghi nhận sau khi nhân viên xác nhận đã trao file.'}</small></span>
            </label>
          ))}
        </div>
        {channel === 'Email' ? <>
          {choices === null
            ? <InputField label="Người nhận" required value={recipient} onChange={e => { setRecipient(e.target.value); setContactId(''); }} error={fields.recipient} />
            : <div><SelectField label="Người liên hệ hiện hành" required value={contactId} placeholder="Chọn người nhận"
                options={choices.map(c => ({ value: c.id, label: c.name + ' · ' + c.email }))} onChange={id => {
                  const choice = choices.find(c => c.id === id);
                  setContactId(choice?.id ?? ''); setRecipient(choice?.email ?? ''); setError(null);
                }} />
                {!choices.length && <p>Bổ sung email trong hồ sơ khách hàng rồi cập nhật danh sách tại đây.</p>}
                <Button variant="ghost" disabled={busy} onClick={() => void reloadContacts()}>Cập nhật danh sách người nhận</Button>
              </div>}
          <InputField label="Tiêu đề email" required value={subject} onChange={e => setSubject(e.target.value)} error={fields.subject} />
          <TextAreaField label="Nội dung email" value={body} onChange={e => setBody(e.target.value)} error={fields.body} />
          <p className="price-attach"><Icon name="file" /> {p.code}_v{p.version}.docx · {p.lines.length} dòng giá · nội dung bản {formatDateTime(p.updatedAt)}</p>
        </> : <>
          <InputField label="Người nhận trực tiếp" disabled={!!handover} required value={person} onChange={e => setPerson(e.target.value)} error={fields.recipientName} />
          <p className="price-attach"><Icon name="file" /> Word (.docx) · {p.code}_v{p.version}.docx</p>
          <InputField label="Ngày trao" disabled={!!handover} required type="date" max={todayIso()} value={date} onChange={e => setDate(e.target.value)} error={fields.handoverDate} />
          {handover && <Alert tone="info" title="File Word đã tải xong">Sau khi trao file cho {handover.person}, bấm “Xác nhận đã trao file”.</Alert>}
        </>}
        {unknown && <Alert tone="danger" title={channel === 'Email' ? 'Chưa gửi được bảng giá' : handover ? 'Chưa nhận được xác nhận từ hệ thống' : 'Chưa tải được file Word'}>{priceListErrorMessage(error)}</Alert>}
      </div>
    </Dialog>
  );
}
