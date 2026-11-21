import { useEffect, useRef, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { TextAreaField } from '@/components/form/TextAreaField';
import { formatDateTime } from '@/utils/format';
import { documentRequest } from '../api/documentApi';
import { ApiError, json } from '../api/contractHttp';
import type { Contract } from '../types/contract';
import { CancellationPanel } from './CancellationPanel';

type Withdrawals = { roundId: string | null; version: number; canRequest: boolean; canConfirm: boolean;
  requests: { id: string; reason: string; requestedAt: string; status: string; approverComment: string | null; decidedAt: string | null }[] };
const LABEL: Record<string, string> = { Pending: 'Chờ Trưởng phòng ghi nhận', Approved: 'Đã hoàn trả', Rejected: 'Không chấp thuận' };
export function DocumentLifecyclePanel({ code, onChanged }: { code: string; onChanged: () => void }) {
  const { user } = useAuth();
  const [state, setState] = useState<{ contract: Contract; withdrawals: Withdrawals } | null>(null);
  const [revision, setRevision] = useState(0);
  const [error, setError] = useState('');
  const [modal, setModal] = useState<'request' | 'approve' | 'reject' | null>(null);
  const [comment, setComment] = useState('');
  const [busy, setBusy] = useState(false);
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
  function open(action: 'request' | 'approve' | 'reject') { setModal(action); setComment(''); setError(''); }
  async function save() {
    if (!state || !modal || locked.current) return;
    if (modal === 'reject' && !comment.trim()) { setError('Nhập lý do không chấp thuận.'); return; }
    const w = state.withdrawals;
    const pending = w.requests.find(r => r.status === 'Pending');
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
  return <>
    <section className="contract-card contract-section"><div className="page-header"><h2>Rút hồ sơ trước khi rà soát</h2><Button variant="secondary" onClick={() => setRevision(n => n + 1)} disabled={busy}>Làm mới</Button></div>
      {error && !modal && <Alert tone="danger" title="Chưa tải được kết quả">{error}</Alert>}
      {!state ? <p role="status">{error ? 'Có thể tải lại để thử.' : 'Đang tải trạng thái xử lý…'}</p> : <>
        <p>Nhân viên gửi yêu cầu; Trưởng phòng Kinh doanh ghi nhận và hoàn trả về Dự thảo trước khi bắt đầu rà soát.</p>
        {state.withdrawals.canRequest && user?.permissions.has('contracts.create') && <Button variant="secondary" onClick={() => open('request')}>Yêu cầu rút hồ sơ</Button>}
        {state.withdrawals.canConfirm && user?.permissions.has('approvals.approve') && <div className="page-header__actions"><Button onClick={() => open('approve')}>Ghi nhận rút và hoàn trả</Button><Button variant="secondary" onClick={() => open('reject')}>Không chấp thuận</Button></div>}
        {!state.withdrawals.requests.length && <p>Chưa có yêu cầu rút.</p>}
        {state.withdrawals.requests.map(r => <article key={r.id} className="side-card"><strong>{LABEL[r.status] ?? r.status}</strong><p>{formatDateTime(r.requestedAt)} · {r.reason}</p>
          {r.decidedAt && <p>{formatDateTime(r.decidedAt)} · {r.approverComment || 'Đã ghi nhận kết quả'}</p>}</article>)}
      </>}
    </section>
    {state && <CancellationPanel key={`${code}:${revision}`} contract={state.contract} onChange={() => changed()} />}
    {modal && <Dialog title={modal === 'request' ? 'Yêu cầu rút hồ sơ' : modal === 'approve' ? 'Ghi nhận rút và hoàn trả về Dự thảo' : 'Không chấp thuận yêu cầu rút'} onClose={() => { if (!busy) setModal(null); }}
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setModal(null)}>Đóng</Button><Button disabled={busy} onClick={() => void save()}>{busy ? 'Đang ghi nhận…' : 'Xác nhận'}</Button></>}>
      <div className="dialog__body"><TextAreaField label={modal === 'request' ? 'Lý do rút (không bắt buộc)' : 'Ý kiến / lý do'} required={modal === 'reject'} value={comment} maxLength={4000} disabled={busy} onChange={e => setComment(e.target.value)} />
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
