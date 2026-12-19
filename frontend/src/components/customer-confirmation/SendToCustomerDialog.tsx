import { useEffect, useState, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { Icon } from '@/components/icon/Icon';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { focusFirstError } from '@/hooks/useTouched';
import { todayIso } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import type { ConfirmationChannel, ErrorView } from './customerConfirmation';

export type Handover = { token: string; stamp?: number; person: string; date: string };

type Props = {
  title: string;
  width?: number;
  /** sessionStorage key that keeps a downloaded handover across a reload. */
  storageKey: string;
  initialPerson: string;
  maxPerson: number;
  attachment: string;
  hints: { email: string; export: string; emailCard: string; exportCard: string };
  errorTitles: { email: string; download: string; confirm: string };
  emailBlocked?: boolean;
  /** Email-specific inputs; the dialog owns the channel, handover and busy state. */
  renderEmail: (context: { busy: boolean; fields: Record<string, string> }) => ReactNode;
  sendEmail: () => Promise<void>;
  /** Downloads the file to hand over and returns the proof that it was downloaded. */
  download: (person: string, date: string) => Promise<{ token: string; stamp?: number }>;
  confirmHandover: (handover: Handover) => Promise<void>;
  describeError: (error: unknown) => ErrorView;
  onClose: () => void;
};

function pendingHandover(key: string): Handover | null {
  const saved = sessionStorage.getItem(key);
  if (!saved) return null;
  try { return JSON.parse(saved) as Handover; } catch { return null; }
}

/** Gửi cho khách hàng qua email (kèm liên kết trả lời) hoặc trao file trực tiếp rồi xác nhận đã trao. */
export function SendToCustomerDialog(props: Props) {
  const { title, storageKey, maxPerson, attachment, hints, errorTitles, emailBlocked, renderEmail, describeError, onClose } = props;
  const [handover, setHandover] = useState<Handover | null>(() => pendingHandover(storageKey));
  const [channel, setChannel] = useState<ConfirmationChannel>(handover ? 'ExportFile' : 'Email');
  const [person, setPerson] = useState(handover?.person ?? props.initialPerson);
  const [date, setDate] = useState(handover?.date ?? todayIso());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  // Các ô bị khóa trong lúc gửi nên chỉ đưa con trỏ về ô lỗi sau khi gửi xong.
  useEffect(() => { if (!busy && error != null) focusFirstError(); }, [busy, error]);
  const view = error == null ? null : describeError(error);
  const fields = view?.fields ?? {};
  const unknown = view !== null && !Object.keys(fields).length;

  async function submit() {
    setBusy(true);
    setError(null);
    try {
      if (channel === 'Email') {
        await props.sendEmail();
      } else if (!handover) {
        const fieldErrors: Record<string, string> = {};
        if (!person.trim() || person.trim().length > maxPerson) fieldErrors.recipientName = `Nhập tên người nhận trực tiếp, tối đa ${maxPerson} ký tự.`;
        if (!date || date > todayIso()) fieldErrors.handoverDate = 'Chọn ngày trao từ hôm nay trở về trước.';
        if (Object.keys(fieldErrors).length) throw new ApiError('VALIDATION', 422, { fieldErrors });
        setHandover({ ...(await props.download(person.trim(), date)), person: person.trim(), date });
      } else {
        // Keep the confirmation across a lost HTTP response or a page reload in this tab.
        sessionStorage.setItem(storageKey, JSON.stringify(handover));
        await props.confirmHandover(handover);
        sessionStorage.removeItem(storageKey);
      }
    } catch (e) {
      if (describeError(e).restartHandover) { sessionStorage.removeItem(storageKey); setHandover(null); }
      setError(e);
    } finally { setBusy(false); }
  }

  const buttonText = channel === 'Email' ? 'Gửi email' : handover ? 'Xác nhận đã trao file' : 'Tải file Word';
  return (
    <Dialog title={title} width={props.width ?? 600} className="customer-confirmation-dialog" initialFocus="last" onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
        <Button onClick={submit} disabled={busy || (channel === 'Email' && !!emailBlocked)}>{busy ? (channel === 'ExportFile' && !handover ? 'Đang tải…' : 'Đang xử lý…') : buttonText}</Button>
      </>}>
      <div className="dialog__body price-dialog">
        <p className="price-card__hint">{channel === 'Email' ? hints.email : hints.export}</p>
        <div className="customer-confirmation-options">
          {(['Email', 'ExportFile'] as const).map(c => (
            <label key={c} className={`customer-confirmation-option${channel === c ? ' customer-confirmation-option--on' : ''}`}>
              <input type="radio" name="channel" disabled={busy || !!handover} checked={channel === c} onChange={() => { setChannel(c); setError(null); }} />
              <span><strong>{c === 'Email' ? 'Gửi qua email' : 'Trao trực tiếp'}</strong>
                <small>{c === 'Email' ? hints.emailCard : hints.exportCard}</small></span>
            </label>
          ))}
        </div>
        {channel === 'Email' ? renderEmail({ busy, fields }) : <>
          <InputField label="Người nhận trực tiếp" disabled={!!handover} required value={person} onChange={e => setPerson(e.target.value)} error={fields.recipientName ?? fields.name} />
          <p className="price-attach"><Icon name="file" /> {attachment}</p>
          <InputField label="Ngày trao" disabled={!!handover} required type="date" max={todayIso()} value={date} onChange={e => setDate(e.target.value)} error={fields.handoverDate} />
          {handover && <Alert tone="info" title="File Word đã tải xong">Bấm “Xác nhận đã trao file” sau khi trao cho người nhận.</Alert>}
        </>}
        {unknown && <Alert tone="danger" title={channel === 'Email' ? errorTitles.email : handover ? errorTitles.confirm : errorTitles.download}>{view.message}</Alert>}
      </div>
    </Dialog>
  );
}
