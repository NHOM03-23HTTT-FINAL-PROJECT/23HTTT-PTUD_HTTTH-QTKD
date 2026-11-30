import { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import { documentRequest } from '../api/documentApi';
import { ApiError, json } from '../api/contractHttp';
import type { Contract } from '../types/contract';
import { CancellationPanel } from './CancellationPanel';
import './DocumentLifecyclePanel.css';

type Withdrawals = { roundId: string | null; version: number; canRequest: boolean; canConfirm: boolean;
  requests: { id: string; reason: string; requestedAt: string; status: string; approverComment: string | null; decidedAt: string | null }[] };
const LABEL: Record<string, string> = { Pending: 'Chờ Trưởng phòng ghi nhận', Approved: 'Đã hoàn trả', Rejected: 'Không chấp thuận' };
export function DocumentLifecyclePanel({ code, actionTarget, noticeTarget, onChanged }: {
  code: string;
  actionTarget: HTMLDivElement | null;
  noticeTarget?: HTMLDivElement | null;
  onChanged: () => void;
}) {
  const { user } = useAuth();
  const [state, setState] = useState<{ contract: Contract; withdrawals: Withdrawals } | null>(null);
  const [revision, setRevision] = useState(0);
  const [error, setError] = useState('');
  const [modal, setModal] = useState<'request' | 'approve' | 'reject' | null>(null);
  const [comment, setComment] = useState('');
  const [busy, setBusy] = useState(false);
  const [reasonError, setReasonError] = useState('');
  const locked = useRef(false);
  const keys = useRef(new Map<string, string>());
  useEffect(() => {
    const abort = new AbortController(); setError(''); setState(null);
    Promise.all([
      documentRequest<Contract>(`/documents/${encodeURIComponent(code)}/lifecycle`, { signal: abort.signal }),
      documentRequest<Withdrawals>(`/documents/${encodeURIComponent(code)}/withdrawals`, { signal: abort.signal }),
    ]).then(([contract, withdrawals]) => setState({ contract, withdrawals })).catch(e => { if (!abort.signal.aborted) setError(message(e)); });
    return () => abort.abort();
  }, [code, revision, user?.id]);
  function changed() { keys.current.clear(); setRevision(n => n + 1); onChanged(); }
  function open(action: 'request' | 'approve' | 'reject') { setModal(action); setComment(''); setError(''); setReasonError(''); }
  async function save() {
    if (!state || !modal || locked.current) return;
    if (modal === 'reject' && !comment.trim()) { setReasonError('Nhập lý do không chấp thuận.'); return; }
    const w = state.withdrawals;
    const pending = w.requests.find(r => r.status === 'Pending');
    if (modal !== 'request' && !pending) { setError('Yêu cầu không còn chờ xử lý. Hãy tải lại hồ sơ.'); return; }
    const payload = modal === 'request' ? { baseVersion: w.version, reason: comment.trim() }
      : { roundId: w.roundId, baseVersion: w.version, approve: modal === 'approve', comment: comment.trim() };
    const body = json(payload); const fingerprint = modal + body;
    let key = keys.current.get(fingerprint); if (!key) { key = crypto.randomUUID(); keys.current.set(fingerprint, key); }
    const path = `/documents/${encodeURIComponent(code)}/withdrawals${modal === 'request' ? '' : `/${pending?.id}/decision`}`;
    locked.current = true; setBusy(true); setError('');
    try { await documentRequest(path, { method: 'POST', body, headers: { 'Idempotency-Key': key } }); setModal(null); changed(); }
    catch (e) { setError(message(e)); }
    finally { locked.current = false; setBusy(false); }
  }
  const requests = state?.withdrawals.requests ?? [];
  const pending = requests.find(request => request.status === 'Pending');
  const canRequest = state?.withdrawals.canRequest && user?.permissions.has('contracts.create');
  const canConfirm = state?.withdrawals.canConfirm && user?.permissions.has('approvals.approve');
  const notices = <>
    {error && !modal && <Alert tone="danger" title="Chưa tải được trạng thái rút và hủy"
      action={<Button variant="secondary" onClick={() => setRevision(n => n + 1)}>Tải lại</Button>}>{error}</Alert>}
    {requests.length > 0 && <details className="document-lifecycle__history" open>
      <summary>Lịch sử yêu cầu rút</summary>
      {requests.map(r => <article key={r.id} className="document-lifecycle__entry">
        <div><StatusBadge label={LABEL[r.status] ?? r.status} tone={r.status === 'Approved' ? 'success' : r.status === 'Rejected' ? 'danger' : 'warning'} />
          <time dateTime={r.requestedAt}>{formatDateTime(r.requestedAt)}</time></div>
        {r.reason && <p>{r.reason}</p>}
        {r.decidedAt && <p>{formatDateTime(r.decidedAt)} · {r.approverComment || 'Đã ghi nhận kết quả'}</p>}
        {r.id === pending?.id && state?.withdrawals.roundId && <>
          <p className="document-lifecycle__note">Hồ sơ vẫn Đã trình cho đến khi Trưởng phòng Kinh doanh xác nhận hoàn trả.</p>
          {canConfirm && <div className="document-lifecycle__actions">
            <Button onClick={() => open('approve')}>Ghi nhận rút và hoàn trả</Button>
            <Button variant="secondary" onClick={() => open('reject')}>Không chấp thuận</Button>
          </div>}
        </>}
      </article>)}
    </details>}
  </>;
  return <>
    {canRequest && actionTarget && createPortal(
      <Button variant="secondary" onClick={() => open('request')}>Yêu cầu rút hồ sơ</Button>, actionTarget)}
    {noticeTarget ? createPortal(notices, noticeTarget) : notices}
    {state && <CancellationPanel key={`${code}:${revision}`} contract={state.contract}
      actionTarget={actionTarget} noticeTarget={noticeTarget} onChange={() => changed()} />}
    {modal && <Dialog title={modal === 'request' ? 'Yêu cầu rút hồ sơ' : modal === 'approve' ? 'Ghi nhận rút và hoàn trả về Dự thảo' : 'Không chấp thuận yêu cầu rút'} onClose={() => { if (!busy) setModal(null); }}
      icon="history" tone="info" width={600} initialFocus="first"
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setModal(null)}>Đóng</Button><Button disabled={busy} onClick={() => void save()}>{busy ? 'Đang ghi nhận…' : 'Xác nhận'}</Button></>}>
      <div className="contract-dialog-form">
        <dl className="document-lifecycle__summary">
          <div><dt>Mã hồ sơ</dt><dd>{code}</dd></div>
          <div><dt>Tên hồ sơ</dt><dd>{state?.contract.title}</dd></div>
          <div><dt>Khách hàng</dt><dd>{state?.contract.customerName}</dd></div>
          <div><dt>Người phụ trách</dt><dd>{state?.contract.ownerName}</dd></div>
        </dl>
        {modal !== 'request' && pending?.reason && <p>Lý do rút: {pending.reason}</p>}
        <TextAreaField label={modal === 'request' ? 'Lý do rút (không bắt buộc)' : 'Ý kiến / lý do'} required={modal === 'reject'}
          value={comment} error={reasonError} maxLength={4000} disabled={busy} onChange={event => { setComment(event.target.value); setReasonError(''); }} />
        {modal === 'request' && <p>Khi Trưởng phòng Kinh doanh xác nhận hoàn trả, hồ sơ trở về Nháp để bạn sửa và trình lại.</p>}
        {error && <Alert tone="danger" title="Chưa hoàn tất">{error}</Alert>}</div>
    </Dialog>}
  </>;
}
function message(error: unknown): string {
  const messages: Record<string, string> = { WITHDRAWAL_TOO_LATE: 'Hồ sơ đã bắt đầu rà soát nên không thể rút.', WITHDRAWAL_PENDING: 'Đã có yêu cầu rút đang chờ ghi nhận.',
    CANCELLATION_PENDING: 'Hồ sơ đang có đề nghị hủy cần xử lý trước.', CONFLICT: 'Dữ liệu đã thay đổi. Tải lại hồ sơ trước khi thao tác.',
    NOT_ASSIGNEE: 'Bạn không phải Trưởng phòng được giao bước hiện tại.', STEP_DONE: 'Yêu cầu hoặc lượt đã được xử lý.', NOT_OWNER: 'Chỉ người phụ trách được yêu cầu rút.',
    FORBIDDEN: 'Bạn không có quyền thao tác.', NOT_FOUND: 'Hồ sơ không tồn tại hoặc ngoài phạm vi truy cập.' };
  return error instanceof ApiError ? messages[error.code] ?? 'Chưa hoàn tất thao tác. Kiểm tra và thử lại.' : 'Không kết nối được máy chủ.';
}
