import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatDateTime, todayIso } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListFull, SendPriceListInput } from '../types/priceList';
import { priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = { data: PriceListFull; onClose: () => void; onSent: (data: PriceListFull, channel: 'Email' | 'ExportFile') => void };

const FORMAT = 'docx';

/** Frame 02.2 / 02.4 · gửi qua email hoặc export file khi gặp trực tiếp (A5). */
export function SendPriceListDialog({ data, onClose, onSent }: Props) {
  const p = data.priceList;
  const [channel, setChannel] = useState<'Email' | 'ExportFile'>('Email');
  const [recipient, setRecipient] = useState(data.customerContact.email ? `${data.customerContact.name ?? ''} <${data.customerContact.email}>`.trim() : '');
  const [subject, setSubject] = useState(`[ABC Logistics] Bảng giá ${p.code} – đề nghị xác nhận`);
  const [body, setBody] = useState(`Kính gửi ${data.customerContact.name ?? 'Quý khách'}, ABC Logistics gửi bảng giá dịch vụ áp dụng từ ${p.effectiveFrom} đến ${p.effectiveTo} theo hợp đồng ${p.contractCode}. Đề nghị Quý công ty xem xét và phản hồi xác nhận.`);
  const [person, setPerson] = useState(`${data.customerContact.name ?? ''} – ${p.customerName}`);
  const [date, setDate] = useState(todayIso());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const fields = priceListFieldErrors(error);

  async function submit() {
    // Địa chỉ thật nằm trong dấu <...> nếu có.
    const address = /<([^>]+)>/.exec(recipient)?.[1] ?? recipient;
    const input: SendPriceListInput = channel === 'Email'
      ? { channel, recipient: address.trim(), subject, body }
      : { channel, recipientName: person, format: FORMAT, handoverDate: date };
    setBusy(true);
    setError(null);
    try {
      const result = await priceListsApi.send(p.code, input);
      if (channel === 'ExportFile') await priceListsApi.exportFile(p.code, p.version, FORMAT);
      onSent(result, channel);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }

  const unknown = error != null && Object.keys(fields).length === 0;
  return (
    <Dialog title={`Gửi bảng giá ${p.code} cho khách hàng`} width={600} initialFocus="last" onClose={onClose}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
        <Button onClick={submit} disabled={busy}>{channel === 'Email' ? 'Gửi email' : 'Export và ghi nhận lần gửi'}</Button>
      </>}>
      <div className="dialog__body price-dialog">
        <p className="price-card__hint">
          {channel === 'Email'
            ? 'Kiểm tra nội dung trước khi gửi. Bảng giá giữ trạng thái hiện tại; lần gửi được lưu vào lịch sử kèm nội dung bảng giá tại thời điểm gửi.'
            : 'Gặp khách hàng trực tiếp: xuất bảng giá ra file để trao cho khách hàng xem. Hệ thống ghi nhận lần gửi với hình thức Export file.'}
        </p>
        <div className="scope-cards">
          {(['Email', 'ExportFile'] as const).map((c) => (
            <label key={c} className={`scope-card${channel === c ? ' scope-card--on' : ''}`}>
              <input type="radio" name="channel" checked={channel === c} onChange={() => setChannel(c)} />
              <span>
                <strong>{c === 'Email' ? 'Gửi qua email' : 'Export file (gặp trực tiếp)'}</strong>
                <small>{c === 'Email' ? 'Hệ thống gửi email kèm file bảng giá đến người nhận.' : 'Xuất file để trao cho khách hàng; hệ thống vẫn ghi nhận lần gửi.'}</small>
              </span>
            </label>
          ))}
        </div>
        {channel === 'Email' ? (
          <>
            <InputField label="Người nhận" required value={recipient} onChange={(e) => setRecipient(e.target.value)} error={fields.recipient} />
            <InputField label="Tiêu đề email" required value={subject} onChange={(e) => setSubject(e.target.value)} error={fields.subject} />
            <TextAreaField label="Nội dung email" value={body} onChange={(e) => setBody(e.target.value)} error={fields.body} />
            <p className="price-attach"><Icon name="file" /> {p.code}_v{p.version}.docx · {p.lines.length} dòng giá · nội dung bản {formatDateTime(p.updatedAt)}</p>
          </>
        ) : (
          <>
            <InputField label="Người nhận trực tiếp" required value={person} onChange={(e) => setPerson(e.target.value)} error={fields.recipientName} />
            <p className="price-attach"><Icon name="file" /> Định dạng file: Word (.docx) · {p.code}_v{p.version}.docx</p>
            <InputField label="Ngày trao" required type="date" max={todayIso()} value={date} onChange={(e) => setDate(e.target.value)} error={fields.handoverDate} />
            <p className="price-card__hint">File xuất ra mang mã bảng giá và thời điểm xuất để đối chiếu khi khách hàng phản hồi.</p>
          </>
        )}
        {unknown && <Alert tone="danger" title="Chưa gửi được bảng giá">{priceListErrorMessage(error instanceof ApiError ? error : new Error())}</Alert>}
      </div>
    </Dialog>
  );
}
