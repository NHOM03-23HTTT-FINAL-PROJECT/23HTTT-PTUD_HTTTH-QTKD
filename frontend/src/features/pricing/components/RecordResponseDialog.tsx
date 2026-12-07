import { useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { formatFileSize } from '@/components/file-upload/FileUploadField';
import { formatDateTime, todayIso } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListFull } from '../types/priceList';
import { CHANNEL_LABEL, priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = { data: PriceListFull; onClose: () => void; onSaved: (data: PriceListFull, result: 'Agreed' | 'Disagreed') => void };

/** Frame 02.5 / 02.6 / 02.8 · ghi nhận phản hồi của khách hàng, bắt buộc đính kèm tài liệu xác nhận. */
export function RecordResponseDialog({ data, onClose, onSaved }: Props) {
  const p = data.priceList;
  const lastSend = [...data.history].reverse().find((h) => h.kind === 'Send' && h.version === p.version);
  const [result, setResult] = useState<'Agreed' | 'Disagreed'>('Agreed');
  const [date, setDate] = useState(todayIso());
  const [note, setNote] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const input = useRef<HTMLInputElement>(null);
  const fields = priceListFieldErrors(error);
  const missingDocument = Boolean(fields.document);

  async function submit() {
    setBusy(true);
    setError(null);
    try {
      onSaved(await priceListsApi.respond(p.code, { result, responseDate: date, note, file }), result);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title="Ghi nhận phản hồi của khách hàng" width={600} initialFocus="last" onClose={onClose}
      actions={<><Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button><Button onClick={submit} disabled={busy}>Lưu phản hồi</Button></>}>
      <div className="dialog__body price-dialog">
        <p className="price-card__hint">Ghi nhận ý kiến khách hàng cho lần gửi gần nhất. Bắt buộc đính kèm tài liệu xác nhận (email hoặc văn bản có chữ ký).</p>
        {error != null && (
          <Alert tone="danger" title="Chưa lưu phản hồi">
            {missingDocument ? 'Cần đính kèm tài liệu xác nhận trước khi lưu. Quy tắc này áp dụng cho cả phản hồi Đồng ý và Không đồng ý.' : priceListErrorMessage(error)}
          </Alert>
        )}
        <div className="contract-info">
          <p className="contract-info__title"><Icon name="lock" /> Lịch sử gửi, phản hồi</p>
          <dl>
            <div><dt>Lần gửi {lastSend?.round} · {lastSend && CHANNEL_LABEL[lastSend.channel ?? 'Email']}</dt>
              <dd>{lastSend && `${formatDateTime(lastSend.at)} · ${lastSend.by} · ${lastSend.detail}`}</dd></div>
            <div><dt>Phản hồi</dt><dd>Chưa có</dd></div>
          </dl>
        </div>
        <div className="scope-cards">
          {([['Agreed', 'Đồng ý', 'Khách hàng chấp nhận nội dung bảng giá đã gửi.'], ['Disagreed', 'Không đồng ý', 'Khách hàng đề nghị điều chỉnh; cần chỉnh sửa và gửi lại.']] as const).map(([value, label, hint]) => (
            <label key={value} className={`scope-card${result === value ? ' scope-card--on' : ''}`}>
              <input type="radio" name="result" checked={result === value} onChange={() => setResult(value)} />
              <span><strong>{label}</strong><small>{hint}</small></span>
            </label>
          ))}
        </div>
        <InputField label="Ngày phản hồi" required type="date" max={todayIso()} value={date} onChange={(e) => setDate(e.target.value)} error={fields.responseDate} />
        <div className="field">
          <span className="field__label">Tài liệu xác nhận<span className="field__required">*</span></span>
          {file && (
            <p className="price-attach">
              <Icon name="file" /> {file.name} · {formatFileSize(file.size)}
              <button type="button" className="price-remove" aria-label="Bỏ tệp" onClick={() => setFile(null)}><Icon name="x" /></button>
            </p>
          )}
          <input ref={input} type="file" hidden accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png,.eml,.msg"
            onChange={(e) => { setFile(e.target.files?.[0] ?? null); e.target.value = ''; }} />
          <Button variant="secondary" onClick={() => input.current?.click()}>Tải tài liệu lên</Button>
          {fields.document && <span className="price-field-error">{fields.document}</span>}
        </div>
        <TextAreaField label={result === 'Agreed' ? 'Ghi chú' : 'Lý do không đồng ý'} required={result === 'Disagreed'} value={note} onChange={(e) => setNote(e.target.value)} error={fields.note} />
        <p className="price-card__hint">Nội dung bảng giá tại thời điểm xác nhận được lưu cùng phản hồi; các lần gửi và phản hồi trước giữ nguyên.</p>
      </div>
    </Dialog>
  );
}
