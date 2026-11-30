import { useEffect, useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { SelectField } from '@/components/form/SelectField';
import { Dialog } from '@/components/feedback/Dialog';
import { Icon } from '@/components/icon/Icon';
import { approvalApi, type ReviewCoordination, type ReviewDocument } from '../api/approvalApi';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { ApiError } from '@/lib/http/client';
import { formatDate } from '@/utils/format';
import { CustomerCoordinationInbox } from '@/features/customers/components/CustomerCoordinationPanels';
import './LegalCoordinationPanel.css';

const DEPARTMENTS = [
  { value: 'KT', label: 'Phòng Khai thác' },
  { value: 'KTOAN', label: 'Phòng Kế toán' },
  { value: 'KD', label: 'Phòng Kinh doanh' },
  { value: 'BGD', label: 'Ban Giám đốc' },
];

function dateInput(value: string): string {
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) return formatDate(value);
  const digits = value.replace(/\D/g, '').slice(0, 8);
  return [digits.slice(0, 2), digits.slice(2, 4), digits.slice(4)].filter(Boolean).join('/');
}

function parseDueDate(value: string): string {
  const [day, month, year] = value.split('/');
  if (value.length !== 10 || year === '0000') return '';
  const isoDate = `${year}-${month}-${day}`;
  const date = new Date(isoDate);
  return !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === isoDate ? isoDate : '';
}

function CoordinationDetails({ item }: { item: ReviewCoordination }) {
  return <>
    {item.responseDueDate && <p>Hạn phản hồi <time dateTime={item.responseDueDate}>{formatDate(item.responseDueDate)}</time></p>}
    {Boolean(item.relatedDocuments?.length) && <div>
      <p>Tài liệu liên quan</p>
      <ul className="coordination-details__documents">
        {item.relatedDocuments?.map((name, index) => <li key={`${index}:${name}`}>{name}</li>)}
      </ul>
    </div>}
  </>;
}

export function LegalCoordinationPanel({ document, editable }: { document: ReviewDocument; editable: boolean }) {
  const [items, setItems] = useState<ReviewCoordination[]>([]);
  const [department, setDepartment] = useState('KT');
  const [dueDateInput, setDueDateInput] = useState('');
  const [content, setContent] = useState('');
  const [attachmentIds, setAttachmentIds] = useState<string[]>([]);
  const [includeDocumentSection, setIncludeDocumentSection] = useState(false);
  const [error, setError] = useState('');
  const [requestError, setRequestError] = useState('');
  const [busy, setBusy] = useState(false);
  const [reload, setReload] = useState(0);
  const [requestOpen, setRequestOpen] = useState(false);
  const inFlight = useRef(false);
  useAutoRefresh(() => setReload(n => n + 1));
  const responseDueDate = parseDueDate(dueDateInput);
  const canSend = Boolean(department && responseDueDate && content.trim());
  const attachments = document.attachments.flatMap(({ id, name }) => id ? [{ id, name }] : []);
  const documentSection = document.documentType === 'appendix'
    ? 'Mục 4 – Nội dung điều chỉnh'
    : 'Phạm vi dịch vụ & khu vực thực hiện';
  useEffect(() => {
    let active = true;
    approvalApi.coordinations(document.id).then(v => { if (active) { setItems(v); setError(''); } })
      .catch(() => { if (active) setError('Không thể tải yêu cầu phối hợp. Hệ thống sẽ tự thử lại.'); });
    return () => { active = false; };
  }, [document.id, document.roundId, reload]);

  async function send() {
    if (inFlight.current || !canSend) return;
    const step = document.steps.find(s => s.key === 'legal');
    if (!step) return;
    inFlight.current = true;
    setBusy(true);
    setRequestError('');
    try {
      const item = await approvalApi.coordinate(
        document.id,
        { roundId: document.roundId, stepId: step.id, step: 'legal', viewedVersion: document.version },
        { department, responseDueDate, content: content.trim(), attachmentIds, includeDocumentSection },
        crypto.randomUUID(),
      );
      setItems(current => [...current, item]);
      setContent('');
      setDueDateInput('');
      setAttachmentIds([]);
      setIncludeDocumentSection(false);
      setError('');
      setRequestOpen(false);
    } catch {
      setRequestError('Chưa gửi được yêu cầu phối hợp. Kiểm tra hồ sơ và thử lại.');
      setReload(n => n + 1);
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }

  function closeRequest() {
    if (inFlight.current) return;
    setRequestError('');
    setRequestOpen(false);
  }

  return (
    <section className="review-coordination">
      <div className="review-coordination__head">
        <strong>Phối hợp phòng ban chuyên môn</strong>
        <div className="review-panel__actions">
          {editable && <Button variant="secondary" disabled={busy} onClick={() => setRequestOpen(true)}>Yêu cầu phối hợp</Button>}
        </div>
      </div>
      {error && <Alert tone="danger" title="Chưa hoàn tất">{error}</Alert>}
      {!items.length && <p className="review-panel__text">Chưa có yêu cầu phối hợp trong lượt này.</p>}
      {items.map(item => <div className="review-coordination__item" key={item.id}>
        <strong>{item.department} · {item.reply ? 'Đã phản hồi' : 'Chờ phản hồi'}</strong>
        <p>{item.content}</p>
        <p>{item.requestedBy}</p>
        <CoordinationDetails item={item} />
        {item.reply && <p>Phản hồi: {item.reply} · {item.repliedBy}</p>}
      </div>)}
      {editable && requestOpen && <Dialog
        title="Yêu cầu phối hợp xác minh"
        description={`${document.code || 'Hồ sơ'} · bước Pháp chế · lượt duyệt #${document.roundNo}`}
        icon="users"
        tone="info"
        className="coordination-dialog"
        width={580}
        hideCloseButton
        initialFocus="first"
        onClose={closeRequest}
        actions={<>
          <Button variant="secondary" disabled={busy} onClick={closeRequest}>Hủy</Button>
          <Button disabled={busy || !canSend} onClick={() => void send()}>{busy ? 'Đang gửi…' : 'Gửi yêu cầu phối hợp'}</Button>
        </>}
      >
        <div className="dialog__body contract-dialog-form">
          {requestError && <Alert tone="danger" title="Chưa gửi được yêu cầu">{requestError}</Alert>}
          <div className="coordination-dialog__fields">
            <SelectField label="Phòng ban phối hợp" placeholder="Chọn phòng ban" required nativeRequired value={department}
              disabled={busy} onChange={setDepartment} options={DEPARTMENTS} />
            <InputField label="Hạn phản hồi" required aria-required="true" inputMode="numeric" placeholder="dd/mm/yyyy"
              value={dueDateInput} disabled={busy} onChange={e => setDueDateInput(dateInput(e.target.value))}
              error={dueDateInput.length === 10 && !responseDueDate ? 'Nhập ngày hợp lệ theo định dạng dd/mm/yyyy.' : undefined} />
          </div>
          <TextAreaField label="Nội dung cần xác minh" required aria-required="true" maxLength={4000} value={content}
            disabled={busy} onChange={e => setContent(e.target.value)} />
          <fieldset className="coordination-dialog__documents" disabled={busy}>
            <legend>Tài liệu liên quan</legend>
            {attachments.map(attachment => <label key={attachment.id}>
              <input type="checkbox" checked={attachmentIds.includes(attachment.id)} onChange={e => {
                const checked = e.target.checked;
                setAttachmentIds(current => checked ? [...current, attachment.id] : current.filter(id => id !== attachment.id));
              }} />
              <Icon name="check" size={18} />
              <span>{attachment.name}</span>
            </label>)}
            <label>
              <input type="checkbox" checked={includeDocumentSection} onChange={e => setIncludeDocumentSection(e.target.checked)} />
              <Icon name="check" size={18} />
              <span>{documentSection}</span>
            </label>
          </fieldset>
          <p className="coordination-dialog__hint">
            Trạng thái {document.documentType === 'appendix' ? 'phụ lục' : 'hợp đồng'} và bước duyệt không thay đổi trong lúc chờ phản hồi.
          </p>
        </div>
      </Dialog>}
    </section>
  );
}

export function CoordinationInboxPage() {
  const [items, setItems] = useState<ReviewCoordination[]>([]);
  const [replies, setReplies] = useState<Record<string, string>>({});
  const [loadError, setLoadError] = useState('');
  const [replyError, setReplyError] = useState('');
  const [reload, setReload] = useState(0);
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);
  useAutoRefresh(() => setReload(n => n + 1));
  useEffect(() => {
    let active = true;
    approvalApi.coordinationInbox().then(v => { if (active) { setItems(v); setLoadError(''); } })
      .catch(() => { if (active) setLoadError('Không thể tải yêu cầu phối hợp của phòng ban. Hệ thống sẽ tự thử lại.'); });
    return () => { active = false; };
  }, [reload]);
  const error = replyError || loadError;
  async function reply(item: ReviewCoordination) {
    if (inFlight.current || !replies[item.id]?.trim()) return;
    inFlight.current = true; setBusy(true);
    try {
      const saved = await approvalApi.reply(item.documentId, item.id, replies[item.id].trim(), crypto.randomUUID());
      setItems(v => v.map(i => i.id === saved.id ? saved : i)); setReplyError('');
    } catch (e) {
      setReplyError(e instanceof ApiError && e.status === 409 ? 'Yêu cầu đã được trả lời hoặc bước Pháp chế đã kết thúc. Danh sách đã được làm mới.' : 'Không thể ghi nhận phản hồi.');
      setReload(n => n + 1);
    }
    finally { inFlight.current = false; setBusy(false); }
  }
  return <><h1>Yêu cầu phối hợp của phòng ban</h1>
    <CustomerCoordinationInbox />
    {error && <Alert tone="danger" title="Chưa hoàn tất">{error}</Alert>}
    {items.map(item => <section className="side-card" key={item.id}><h2>Hồ sơ {item.documentCode}</h2><p>{item.content} · {item.requestedBy}</p>
      <CoordinationDetails item={item} />
      {item.reply ? <p>Phản hồi: {item.reply} · {item.repliedBy}</p> : <><TextAreaField label="Thông tin / ý kiến phản hồi" required value={replies[item.id] ?? ''} disabled={busy} onChange={e => setReplies(v => ({ ...v, [item.id]: e.target.value }))} />
        <Button disabled={busy || !replies[item.id]?.trim()} onClick={() => void reply(item)}>Gửi phản hồi</Button></>}
    </section>)}
  </>;
}
