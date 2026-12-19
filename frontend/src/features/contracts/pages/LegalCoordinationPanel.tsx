import { useEffect, useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { SelectField } from '@/components/form/SelectField';
import { Dialog } from '@/components/feedback/Dialog';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { approvalApi, type ReviewCoordination, type ReviewDocument } from '../api/approvalApi';
import { formatDate, formatDateTime } from '@/utils/format';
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

function CoordinationStatus({ item }: { item: ReviewCoordination }) {
  if (item.reply) return <StatusBadge label="Đã phản hồi" tone="success" />;
  if (item.isClosed) return <StatusBadge label="Đã đóng" />;
  return <StatusBadge label="Chờ phản hồi" tone="warning" />;
}

function CoordinationReply({ item }: { item: ReviewCoordination }) {
  if (!item.reply) return null;
  return <div className="coordination-reply">
    <strong>Phản hồi</strong>
    <p className="coordination-message">{item.reply}</p>
    <p className="coordination-meta">{[item.repliedBy, item.repliedAt && formatDateTime(item.repliedAt)].filter(Boolean).join(' · ')}</p>
  </div>;
}

function departmentLabel(code: string) {
  return DEPARTMENTS.find(d => d.value === code)?.label ?? (code === 'PC' ? 'Phòng Pháp chế' : code);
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
    const controller = new AbortController();
    approvalApi.coordinations(document.id, controller.signal)
      .then(v => { if (!controller.signal.aborted) { setItems(v); setError(''); } })
      .catch(() => { if (!controller.signal.aborted) setError('Không thể tải yêu cầu phối hợp. Hãy thử tải lại.'); });
    return () => controller.abort();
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
      setItems(current => [item, ...current.filter(existing => existing.id !== item.id)]);
      setReload(n => n + 1);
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
          <Button variant="secondary" disabled={busy} onClick={() => setReload(n => n + 1)}>Tải lại phản hồi</Button>
          {editable && <Button variant="secondary" disabled={busy} onClick={() => setRequestOpen(true)}>Yêu cầu phối hợp</Button>}
        </div>
      </div>
      {error && <Alert tone="danger" title="Chưa hoàn tất">{error}</Alert>}
      {!items.length && <p className="review-panel__text">Chưa có yêu cầu phối hợp trong lượt này.</p>}
      {items.map(item => <div className="review-coordination__item" key={item.id}>
        <div className="coordination-item__summary"><strong>{departmentLabel(item.department)}</strong><CoordinationStatus item={item} /></div>
        <p className="coordination-message">{item.content}</p>
        <p className="coordination-meta">{item.requestedBy} · {formatDateTime(item.requestedAt)}</p>
        <CoordinationDetails item={item} />
        <CoordinationReply item={item} />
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
