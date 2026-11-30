import { useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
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
import { APPROVALS_CHANGED } from '../api/approvalEvents';
import { ApiError } from '@/lib/http/client';
import { formatDate, formatDateTime } from '@/utils/format';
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

export function CoordinationInboxPage() {
  const [params, setParams] = useSearchParams();
  const view = params.get('hop');
  const [items, setItems] = useState<ReviewCoordination[]>([]);
  const [replies, setReplies] = useState<Record<string, string>>({});
  const [error, setError] = useState('');
  const [replyError, setReplyError] = useState<{ id: string; message: string } | null>(null);
  const [reload, setReload] = useState(0);
  const [customerReload, setCustomerReload] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState<string | null>(null);
  const inFlight = useRef(false);
  useAutoRefresh(() => setReload(n => n + 1));
  useEffect(() => {
    const controller = new AbortController();
    approvalApi.coordinationInbox(controller.signal)
      .then(v => { if (!controller.signal.aborted) { setItems(v); setError(''); } })
      .catch(() => { if (!controller.signal.aborted) setError('Không thể tải yêu cầu phối hợp của hồ sơ.'); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [reload]);
  useEffect(() => {
    const refresh = () => setReload(n => n + 1);
    window.addEventListener(APPROVALS_CHANGED, refresh);
    return () => {
      window.removeEventListener(APPROVALS_CHANGED, refresh);
    };
  }, []);
  async function reply(item: ReviewCoordination) {
    const value = replies[item.id]?.trim();
    if (inFlight.current || !item.canReply || !value) return;
    inFlight.current = true;
    setBusyId(item.id);
    setReplyError(null);
    try {
      const saved = await approvalApi.reply(item.documentId, item.id, value, crypto.randomUUID());
      setItems(current => current.map(i => i.id === saved.id ? saved : i));
      setReplies(current => ({ ...current, [item.id]: '' }));
      setReload(n => n + 1);
    } catch (e) {
      setReplyError({ id: item.id, message: e instanceof ApiError && e.status === 409
        ? 'Yêu cầu đã được trả lời hoặc bước Pháp chế đã kết thúc.'
        : 'Không thể ghi nhận phản hồi. Hãy thử lại.' });
      if (e instanceof ApiError && e.status === 409) setReload(n => n + 1);
    } finally {
      inFlight.current = false;
      setBusyId(null);
    }
  }
  const received = items.filter(item => !item.isOutgoing);
  const sent = items.filter(item => item.isOutgoing);
  function renderGroup(list: ReviewCoordination[], title: string, empty: string) {
    return <section className="coordination-inbox__group" aria-label={title}>
      <h2>{title}</h2>
      {!list.length && !loading && !error && <p className="coordination-meta">{empty}</p>}
      {list.map(item => <article className="side-card coordination-inbox__item" key={item.id}>
        <div className="coordination-item__summary">
          <h3>Hồ sơ {item.documentCode}</h3>
          <CoordinationStatus item={item} />
        </div>
        <p className="coordination-meta">
          {item.isOutgoing ? `Gửi đến ${departmentLabel(item.department)}` : `Gửi bởi ${item.requestedBy}`}
          {' · '}{formatDateTime(item.requestedAt)}
        </p>
        <p className="coordination-message">{item.content}</p>
        <CoordinationDetails item={item} />
        <CoordinationReply item={item} />
        {replyError?.id === item.id && <Alert tone="danger" title={replyError.message} />}
        {item.canReply && <form className="coordination-inbox__form" onSubmit={e => { e.preventDefault(); void reply(item); }}>
          <TextAreaField label="Thông tin / ý kiến phản hồi" required maxLength={4000} value={replies[item.id] ?? ''}
            disabled={busyId === item.id} onChange={e => setReplies(v => ({ ...v, [item.id]: e.target.value }))} />
          <Button type="submit" disabled={busyId !== null || !replies[item.id]?.trim()}>
            {busyId === item.id ? 'Đang gửi…' : 'Gửi phản hồi'}
          </Button>
        </form>}
      </article>)}
    </section>;
  }
  return <div className="coordination-inbox">
    <div className="page-header">
      <div className="page-header__title"><h1>Yêu cầu phối hợp của phòng ban</h1></div>
      <div className="page-header__actions">
        <Button variant="secondary" disabled={loading} onClick={() => {
          setLoading(true);
          setReload(n => n + 1);
          setCustomerReload(n => n + 1);
        }}><Icon name="refresh" size={16} /> Tải lại</Button>
      </div>
    </div>
    <div className="coordination-inbox__filters" role="group" aria-label="Lọc yêu cầu phối hợp">
      {[[null, 'Tất cả'], ['nhan-duoc', 'Nhận được'], ['da-gui', 'Đã gửi']].map(([value, label]) => (
        <Button key={label} aria-pressed={view === value} variant={view === value ? 'primary' : 'secondary'}
          onClick={() => setParams(value ? { hop: value } : {})}>{label}</Button>
      ))}
    </div>
    {loading && <p role="status" className="coordination-meta">Đang tải yêu cầu phối hợp…</p>}
    {error && <Alert tone="danger" title={error} />}
    {view !== 'da-gui' && renderGroup(received, 'Yêu cầu nhận được', 'Chưa có yêu cầu phối hợp hồ sơ gửi đến phòng ban của bạn.')}
    {view !== 'nhan-duoc' && renderGroup(sent, 'Yêu cầu đã gửi', 'Bạn chưa gửi yêu cầu phối hợp hồ sơ.')}
    {view !== 'da-gui' && <CustomerCoordinationInbox key={customerReload} />}
  </div>;
}
