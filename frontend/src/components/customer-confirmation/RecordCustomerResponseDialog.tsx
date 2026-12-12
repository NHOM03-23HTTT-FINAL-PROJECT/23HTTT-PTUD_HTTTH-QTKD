import { useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { formatFileSize } from '@/components/file-upload/FileUploadField';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Icon } from '@/components/icon/Icon';
import { formatDateTime, todayIso } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { ACCEPTED_DOCUMENTS, type ErrorView } from './customerConfirmation';

export type ResponseInput = { result: 'Agreed' | 'Disagreed'; responseDate: string; note: string; file: File | null };

type Props = {
  hint: string;
  width?: number;
  lastSend: { label: string; detail?: string; at: string; actor?: string; recipient?: string; channel?: string } | null;
  agreedHint: string;
  footer: string;
  save: (input: ResponseInput) => Promise<void>;
  describeError: (error: unknown) => ErrorView;
  onClose: () => void;
};

/** Ghi nhận phản hồi của khách hàng; bắt buộc đính kèm tài liệu xác nhận cho cả Đồng ý và Không đồng ý. */
export function RecordCustomerResponseDialog({ hint, width = 600, lastSend, agreedHint, footer, save, describeError, onClose }: Props) {
  const [result, setResult] = useState<'Agreed' | 'Disagreed'>('Agreed');
  const [date, setDate] = useState(todayIso());
  const [note, setNote] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const input = useRef<HTMLInputElement>(null);
  const view = error == null ? null : describeError(error);
  const fields = view?.fields ?? {};

  async function submit() {
    setBusy(true);
    setError(null);
    try {
      await save({ result, responseDate: date, note, file });
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title="Ghi nhận phản hồi của khách hàng" width={width} className="customer-confirmation-dialog" initialFocus="last" onClose={() => { if (!busy) onClose(); }}
      actions={<><Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button><Button onClick={submit} disabled={busy}>Lưu phản hồi</Button></>}>
      <div className="dialog__body price-dialog">
        <p className="price-card__hint">{hint}</p>
        {view && (
          <Alert tone="danger" title="Chưa lưu phản hồi">
            {fields.document ? 'Cần đính kèm tài liệu xác nhận trước khi lưu. Quy tắc này áp dụng cho cả phản hồi Đồng ý và Không đồng ý.' : view.message}
          </Alert>
        )}
        {lastSend && (
          <div className="contract-info">
            <p className="contract-info__title"><Icon name="lock" /> Lần gửi gần nhất</p>
            <dl>
              <div><dt>Lần gửi</dt><dd>{lastSend.label}</dd></div>
              <div><dt>Thời điểm gửi</dt><dd>{formatDateTime(lastSend.at)}</dd></div>
              {lastSend.actor && <div><dt>Người gửi</dt><dd>{lastSend.actor}</dd></div>}
              {lastSend.channel && <div><dt>Kênh gửi</dt><dd>{lastSend.channel}</dd></div>}
              {lastSend.recipient && <div><dt>Người nhận</dt><dd>{lastSend.recipient}</dd></div>}
              {lastSend.detail && <div><dt>Chi tiết</dt><dd>{lastSend.detail}</dd></div>}
              <div><dt>Phản hồi</dt><dd>Chưa có</dd></div>
            </dl>
          </div>
        )}
        <div className="customer-confirmation-options">
          {([['Agreed', 'Đồng ý', agreedHint], ['Disagreed', 'Không đồng ý', 'Khách hàng đề nghị điều chỉnh; cần chỉnh sửa và gửi lại.']] as const).map(([value, label, text]) => (
            <label key={value} className={`customer-confirmation-option${result === value ? ' customer-confirmation-option--on' : ''}`}>
              <input type="radio" name="result" disabled={busy} checked={result === value} onChange={() => setResult(value)} />
              <span><strong>{label}</strong><small>{text}</small></span>
            </label>
          ))}
        </div>
        <InputField label="Ngày phản hồi" required type="date" max={todayIso()} value={date} onChange={(e) => setDate(e.target.value)} error={fields.responseDate} />
        <div className="field">
          <span className="field__label">Tài liệu xác nhận<span className="field__required">*</span></span>
          {file && (
            <p className="price-attach">
              <Icon name="file" /> <span className="customer-confirmation-file"><strong>{file.name}</strong><small>{formatFileSize(file.size)}</small></span>
              <button type="button" className="price-remove" aria-label="Bỏ tệp" onClick={() => setFile(null)}><Icon name="x" /></button>
            </p>
          )}
          <input ref={input} type="file" hidden accept={ACCEPTED_DOCUMENTS}
            onChange={(e) => { setFile(e.target.files?.[0] ?? null); e.target.value = ''; }} />
          <Button variant="secondary" onClick={() => input.current?.click()}>Tải tài liệu lên</Button>
          {fields.document && <span className="price-field-error">{fields.document}</span>}
        </div>
        <TextAreaField label={result === 'Agreed' ? 'Ghi chú' : 'Lý do không đồng ý'} required={result === 'Disagreed'} value={note} onChange={(e) => setNote(e.target.value)} error={fields.note} />
        <p className="price-card__hint">{footer}</p>
      </div>
    </Dialog>
  );
}
