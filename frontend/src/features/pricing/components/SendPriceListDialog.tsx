import { useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { currentContacts } from '@/features/customers/api/customerDirectoryApi';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { SendToCustomerDialog } from '@/components/customer-confirmation/SendToCustomerDialog';
import type { ErrorView } from '@/components/customer-confirmation/customerConfirmation';
import { leftField } from '@/hooks/useTouched';
import { EMAIL_MESSAGE, isEmail } from '@/utils/contactRules';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListFull } from '../types/priceList';
import { priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = { data: PriceListFull; onClose: () => void; onSent: (data: PriceListFull, channel: 'Email' | 'ExportFile') => void };
type Choice = { id: string; name: string; email: string };

function describeError(error: unknown): ErrorView {
  return {
    message: priceListErrorMessage(error),
    fields: priceListFieldErrors(error),
    restartHandover: error instanceof ApiError && error.code === 'HANDOVER_DOWNLOAD_REQUIRED',
  };
}

export function SendPriceListDialog({ data, onClose, onSent }: Props) {
  const p = data.priceList;
  const { user } = useAuth();
  const [contactId, setContactId] = useState(data.customerContact.id ?? '');
  const [choices, setChoices] = useState<Choice[] | null>(null);
  const [email, setEmail] = useState(data.customerContact.email ?? '');
  const [emailLeft, setEmailLeft] = useState(false);
  // Lỗi máy chủ chỉ đúng với địa chỉ của lần gửi đó.
  const [sentTo, setSentTo] = useState('');
  const [subject, setSubject] = useState(`[ABC Logistics] Bảng giá ${p.code} – đề nghị xác nhận`);
  const [body, setBody] = useState(`Kính gửi ${data.customerContact.name ?? 'Quý khách'}, ABC Logistics gửi bảng giá dịch vụ áp dụng từ ${formatDate(p.effectiveFrom)} đến ${formatDate(p.effectiveTo)} theo hợp đồng ${p.contractCode}. Đề nghị Quý công ty xem xét và phản hồi xác nhận.`);
  const [loading, setLoading] = useState(false);
  const [contactsError, setContactsError] = useState('');

  async function reloadContacts() {
    setLoading(true);
    setContactsError('');
    try {
      const latest = (await currentContacts(p.customerCode)).filter(c => c.email);
      setChoices(latest); setContactId('');
    } catch (e) { setContactsError(priceListErrorMessage(e)); }
    finally { setLoading(false); }
  }

  async function sendEmail() {
    const address = email.trim();
    setSentTo(address);
    if (!isEmail(address)) {
      throw new ApiError('VALIDATION', 422, { fieldErrors: { recipient: EMAIL_MESSAGE } });
    }
    const chosen = choices?.find(c => c.id === contactId) ?? (contactId && contactId === data.customerContact.id ? data.customerContact : undefined);
    const unchanged = chosen?.email?.toLowerCase() === address.toLowerCase();
    try {
      onSent(await priceListsApi.send(p.code, { channel: 'Email', recipient: address, recipientContactId: unchanged ? contactId : null, contentVersion: p.version, subject, body }), 'Email');
    } catch (e) {
      if (e instanceof ApiError && e.code === 'PRICE_RESELECT_CONTACT') {
        setChoices(Array.isArray(e.details.contacts) ? e.details.contacts as Choice[] : []);
        setContactId('');
      }
      throw e;
    }
  }

  return (
    <SendToCustomerDialog title={`Gửi bảng giá ${p.code} cho khách hàng`} storageKey={`price-handover:${user?.id}:${p.id}:${p.version}`}
      initialPerson={`${data.customerContact.name ?? ''} – ${p.customerName}`} maxPerson={254} attachment={`Word (.docx) · ${p.code}_v${p.version}.docx`}
      hints={{
        email: 'Email kèm liên kết riêng để khách hàng trả lời Đồng ý hoặc Không đồng ý. Kiểm tra người nhận và nội dung trước khi gửi.',
        export: 'Tải file Word, trao cho người nhận rồi xác nhận để lưu vào lịch sử.',
        emailCard: 'Gửi email kèm file bảng giá.',
        exportCard: 'Ghi nhận sau khi nhân viên xác nhận đã trao file.',
      }}
      errorTitles={{ email: 'Chưa gửi được bảng giá', download: 'Chưa tải được file Word', confirm: 'Chưa nhận được xác nhận từ hệ thống' }}
      width={820} emailBlocked={loading}
      renderEmail={({ busy, fields }) => <>
        <div className="price-dates">
          <SelectField label="Người liên hệ" value={contactId} placeholder="Chọn người liên hệ"
            options={(choices ?? (data.customerContact.id ? [{ id: data.customerContact.id, name: data.customerContact.name ?? "Người liên hệ", email: data.customerContact.email ?? "" }] : [])).map(c => ({ value: c.id, label: c.name }))}
            disabled={busy || loading} onChange={id => {
              const choice = choices?.find(c => c.id === id) ?? (id && id === data.customerContact.id ? data.customerContact : undefined);
              setContactId(id);
              if (choice?.email) setEmail(choice.email);
            }} />
          <InputField label="Email người nhận" type="email" required maxLength={254} value={email} disabled={busy}
            onChange={e => setEmail(e.target.value)} onBlur={e => { if (leftField(e)) setEmailLeft(true); }}
            error={isEmail(email.trim()) ? (email.trim() === sentTo ? fields.recipient : undefined) : emailLeft || fields.recipient ? EMAIL_MESSAGE : undefined} />
        </div>
        <div className="price-line-actions">
          {contactsError && <p role="status">{contactsError}</p>}
          <Button variant="ghost" className="btn--icon" aria-label="Làm mới danh sách người liên hệ" title="Làm mới danh sách người liên hệ"
            disabled={busy || loading} onClick={() => void reloadContacts()}><Icon name="refresh" size={16} /></Button>
        </div>
        <InputField label="Tiêu đề email" required value={subject} onChange={e => setSubject(e.target.value)} error={fields.subject} />
        <TextAreaField label="Nội dung email" value={body} onChange={e => setBody(e.target.value)} error={fields.body} />
        <p className="price-attach"><Icon name="file" /> {p.code}_v{p.version}.docx</p>
      </>}
      sendEmail={sendEmail}
      download={async (_, __) => {
        const token = await priceListsApi.exportFile(p.code, p.version, 'docx', true);
        if (!token) throw new ApiError('HANDOVER_DOWNLOAD_REQUIRED', 409);
        return { token };
      }}
      confirmHandover={async (h) => onSent(await priceListsApi.send(p.code, {
        channel: 'ExportFile', recipientName: h.person, handoverDate: h.date, format: 'docx', contentVersion: p.version, handoverToken: h.token,
      }), 'ExportFile')}
      describeError={describeError} onClose={onClose} />
  );
}
