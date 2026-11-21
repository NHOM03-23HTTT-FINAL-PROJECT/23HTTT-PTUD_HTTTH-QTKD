import { Fragment, useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { Alert } from '@/components/feedback/Alert';
import { TextAreaField } from '@/components/form/TextAreaField';
import { documentRequest } from '@/features/contracts/api/documentApi';
import { ApiError, json } from '@/features/contracts/api/contractHttp';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListDetail } from '../types/priceList';
import { priceConflicts, type PriceConflict } from '../utils/priceListPresentation';

type Step = { id: string; order: number; name: string; assigneeId: string | null; assigneeName: string | null; assignedByName: string | null;
  assignedAt: string | null; status: string; decision: string | null; comment: string | null; decidedAt: string | null };
type Round = { id: string; no: number; version: number; result: string; submittedByName: string; submittedAt: string; endedAt: string | null; endReason: string | null;
  steps: Step[]; snapshot: { priceList?: PriceListDetail; confirmation?: { id: string; documentName: string }; basis?: {
    original?: { code: string; effectiveFrom: string; effectiveTo: string; lines: PriceListDetail['lines'] };
    appendix?: { code: string; attachments: { id: string; fileName: string }[] } } } };
type Progress = { code: string; status: string; version: number; asOf: string; canSubmit: boolean; canWithdraw: boolean; canDecide: boolean; canAssign: boolean;
  candidates: { id: string; name: string }[]; assignmentManagers: { id: string; name: string }[]; rounds: Round[] };
type Action = 'submit' | 'withdraw' | 'approve' | 'revision' | 'reject' | 'assign';
const LABEL: Record<string, string> = { Running: 'Đang xử lý', Completed: 'Đã phê duyệt', RevisionRequested: 'Yêu cầu chỉnh sửa', Rejected: 'Bị từ chối', Withdrawn: 'Đã kết thúc',
  Pending: 'Chờ xử lý', NotStarted: 'Chưa đến lượt', Reviewing: 'Đang xem xét', Skipped: 'Đã đóng', Approve: 'Phê duyệt', Reject: 'Từ chối', RequestRevision: 'Yêu cầu chỉnh sửa' };
const ACTION: Record<Action, string> = { submit: 'Trình duyệt', withdraw: 'Rút bảng giá', approve: 'Phê duyệt', revision: 'Yêu cầu chỉnh sửa', reject: 'Từ chối', assign: 'Phân công Ban Giám đốc' };
export function approvalError(error: unknown): string {
  const messages: Record<string, string> = {
    CUSTOMER_CONFIRMATION_REQUIRED: 'Cần khách hàng đồng ý nội dung hiện tại kèm tài liệu xác nhận.',
    PRICE_OVERLAP: 'Có bảng giá đã duyệt trùng thời gian và phạm vi. Không thể phê duyệt; ghi nhận từ chối kèm lý do xung đột.',
    PRICE_VERSION_DATE_INVALID: 'Ngày bắt đầu phiên bản không còn hợp lệ hoặc đã có bảng thanh toán. Yêu cầu chỉnh sửa và lấy lại xác nhận khách hàng.',
    WITHDRAWAL_TOO_LATE: 'Bước đầu đã được xử lý nên không thể rút.', NO_APPROVER: 'Chưa có Trưởng phòng Kinh doanh hợp lệ để nhận hồ sơ.',
    NOT_ASSIGNEE: 'Bạn không phải người được giao ở bước hiện tại.', STEP_DONE: 'Lượt hoặc bước đã được xử lý. Tải lại để xem kết quả.',
    CONFLICT: 'Dữ liệu đã thay đổi. Tải lại trước khi thao tác.', PRICE_LIST_STATUS: 'Trạng thái bảng giá không còn cho phép thao tác này.',
    PRICE_DATES_INVALID: 'Thời gian hiệu lực không hợp lệ hoặc vượt thời hạn hợp đồng.', PRICE_LINES_INVALID: 'Dòng giá, dịch vụ hoặc khu vực không còn hợp lệ.',
    CONTRACT_STATUS: 'Hợp đồng không còn đủ điều kiện xử lý bảng giá.', CUSTOMER_SUSPENDED: 'Khách hàng đang tạm ngưng.',
    INVALID_ASSIGNEE: 'Người được chọn không còn đủ quyền duyệt.', FORBIDDEN: 'Bạn không có quyền thực hiện thao tác.',
    APPENDIX_NOT_APPROVED: 'Phụ lục căn cứ chưa được phê duyệt.', IDEMPOTENCY_CONFLICT: 'Yêu cầu trước dùng cùng mã nhưng khác nội dung. Tải lại để kiểm tra.',
  };
  return error instanceof ApiError ? messages[error.code] ?? 'Chưa hoàn tất thao tác. Kiểm tra dữ liệu và thử lại.' : 'Không kết nối được máy chủ.';
}
/** `submitRequest` tăng lên khi người dùng bấm "Trình duyệt" ở đầu trang; panel mở hộp thoại trình duyệt tương ứng. */
export function PriceApprovalPanel({ code, onChanged, submitRequest = 0 }: { code: string; onChanged: () => Promise<void>; submitRequest?: number }) {
  const { user } = useAuth();
  const [data, setData] = useState<Progress | null>(null);
  const [error, setError] = useState('');
  const [conflicts, setConflicts] = useState<PriceConflict[]>([]);
  const [revision, setRevision] = useState(0);
  const [action, setAction] = useState<Action | null>(null);
  const [comment, setComment] = useState('');
  const [assignee, setAssignee] = useState('');
  const [busy, setBusy] = useState(false);
  const keys = useRef(new Map<string, string>());
  const lock = useRef(false);
  useEffect(() => {
    const abort = new AbortController(); setError(''); setData(null);
    documentRequest<Progress>(`/price-lists/${encodeURIComponent(code)}/approval`, { signal: abort.signal })
      .then(setData).catch(e => { if (!abort.signal.aborted) setError(approvalError(e)); });
    return () => abort.abort();
  }, [code, revision, user?.id]);
  const [params, setParams] = useSearchParams();
  // Liên kết từ dashboard (?action=assign) mở thẳng hộp thoại phân công khi người dùng có quyền.
  useEffect(() => {
    if (params.get('action') !== 'assign' || !data) return;
    if (data.canAssign) open('assign');
    setParams((p) => { p.delete('action'); return p; }, { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [params, data]);
  const handled = useRef(submitRequest);
  useEffect(() => {
    if (submitRequest === handled.current || !data) return;
    handled.current = submitRequest;
    if (data.canSubmit && user?.permissions.has('contracts.create')) open('submit');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [submitRequest, data]);
  function open(next: Action) { setAction(next); setComment(''); setAssignee(''); setError(''); setConflicts([]); }
  async function save() {
    if (!data || !action || lock.current) return;
    if (['withdraw', 'approve', 'revision', 'reject'].includes(action) && !comment.trim()) { setError('Nhập ý kiến hoặc lý do.'); return; }
    if (action === 'assign' && !assignee) { setError('Chọn người được giao.'); return; }
    const round = data.rounds.find(r => r.result === 'Running');
    const step = round?.steps.find(s => s.decision === null && s.status !== 'Skipped');
    const payload = { baseVersion: data.version, ...(action === 'submit' ? {} : { roundId: round?.id }),
      ...(action === 'withdraw' ? { reason: comment.trim() } : action === 'assign' ? { stepId: step?.id, assigneeId: assignee }
        : action === 'submit' ? {} : { stepId: step?.id, action, comment: comment.trim() }) };
    const body = json(payload); const fingerprint = action + body;
    let key = keys.current.get(fingerprint); if (!key) { key = crypto.randomUUID(); keys.current.set(fingerprint, key); }
    const path = action === 'submit' || action === 'withdraw' || action === 'assign' ? action : 'decisions';
    lock.current = true; setBusy(true); setError('');
    try {
      await documentRequest(`/price-lists/${encodeURIComponent(code)}/approval/${path}`, { method: 'POST', body, headers: { 'Idempotency-Key': key } });
      keys.current.clear(); setAction(null); setRevision(n => n + 1); await onChanged();
    } catch (e) { setError(approvalError(e)); setConflicts(priceConflicts(e)); }
    finally { lock.current = false; setBusy(false); }
  }
  const latest = data?.rounds.reduce<Round | undefined>((a, r) => (!a || r.no > a.no ? r : a), undefined);
  const stepText = (r: Round, s: Step) => s.decision ? `${LABEL[s.decision]} · ${s.assigneeName ?? ''}${s.decidedAt ? ' · ' + formatDateTime(s.decidedAt) : ''}`
    : s.assigneeName ? `${s.status === 'Completed' ? 'Đã xử lý' : LABEL[s.status] ?? s.status} · ${s.assigneeName}`
      : r.result === 'Running' && s.order === 2 ? `Chờ phân công: ${data?.assignmentManagers.map(m => m.name).join(', ') || 'Đầu mối Ban Giám đốc chưa được cấu hình'}` : 'Chưa phân công';
  return <section id="price-approval" className="price-card" aria-labelledby="price-approval-title">
    <h2 id="price-approval-title">Lượt duyệt</h2>
    <p className="price-card__hint">Hệ thống ghi nhận khi trình; bản nội dung trình không sửa được. {data && <>Cập nhật {formatDateTime(data.asOf)} · <button type="button" className="price-link" disabled={busy} onClick={() => setRevision(n => n + 1)}>Làm mới</button></>}</p>
    {error && !action && <Alert tone="danger" title="Chưa tải được kết quả">{error}</Alert>}
    {!data ? <p role="status">{error ? 'Có thể thử tải lại.' : 'Đang tải tiến độ…'}</p> : <>
      {(data.canWithdraw || data.canDecide || data.canAssign) && <div className="price-official__actions">
        {data.canWithdraw && <Button variant="secondary" onClick={() => open('withdraw')}>Rút bảng giá</Button>}
        {data.canDecide && user?.permissions.has('approvals.approve') && <>{(['approve', 'revision', 'reject'] as Action[]).map(a => <Button key={a} variant="secondary" onClick={() => open(a)}>{ACTION[a]}</Button>)}</>}
        {data.canAssign && <Button onClick={() => open('assign')}>Phân công người duyệt BGĐ</Button>}
      </div>}
      {!latest && <p>Chưa có lượt trình duyệt.</p>}
      {latest && <dl className="price-meta">
        <dt>Lượt</dt><dd>Lượt {latest.no} · {LABEL[latest.result] ?? latest.result}</dd>
        <dt>Người trình</dt><dd>{latest.submittedByName} · {formatDateTime(latest.submittedAt)}</dd>
        {latest.steps.map(s => <Fragment key={s.id}><dt>Bước {s.order} · {s.name}</dt>
          <dd><StatusBadge label={stepText(latest, s)} tone={s.decision === 'Approve' ? 'success' : s.decision === 'Reject' ? 'danger' : s.decision ? 'warning' : 'neutral'} />
            {s.comment && <span className="price-table__sub"> {s.comment}</span>}</dd></Fragment>)}
        <dt>Bản nội dung trình</dt><dd>Đã cố định · nội dung bản {latest.version}</dd>
      </dl>}
      {!!data.rounds.length && <details className="price-rounds"><summary>Chi tiết các lượt, nội dung và căn cứ đã trình</summary>
      {data.rounds.map(r => <article key={r.id} className="side-card">
        <h3>Lượt {r.no} · {LABEL[r.result] ?? r.result}</h3><p>{r.submittedByName} · {formatDateTime(r.submittedAt)} · bản nội dung {r.version}</p>
        {r.endReason && <p>{r.endReason === 'RequesterWithdrawal' ? 'Người trình đã rút bảng giá.' : r.endReason === 'DocumentCancelled' ? 'Lượt dừng do hồ sơ bị hủy.' : r.endReason}</p>}
        <ol>{r.steps.map(s => <li key={s.id}><strong>{s.name}</strong>: {s.status === 'Completed' ? 'Đã xử lý' : LABEL[s.status] ?? s.status} · {s.assigneeName ?? (r.result === 'Running' && s.order === 2 ? `Chờ phân công: ${data.assignmentManagers.map(m => m.name).join(', ') || 'Đầu mối Ban Giám đốc chưa được cấu hình'}` : 'Chưa phân công')}
          {s.assignedByName && <p>Phân công: {s.assignedByName} · {s.assignedAt && formatDateTime(s.assignedAt)}</p>}
          {s.decision && <p>{LABEL[s.decision]} · {s.decidedAt && formatDateTime(s.decidedAt)} · {s.comment}</p>}</li>)}</ol>
        <details><summary>Nội dung và căn cứ đã trình</summary>
          {r.snapshot.priceList && <><p>{r.snapshot.priceList.code} · {formatDate(r.snapshot.priceList.effectiveFrom)} – {formatDate(r.snapshot.priceList.effectiveTo)}</p>
            <ul>{r.snapshot.priceList.lines.map((l, i) => <li key={i}>{l.serviceName} · {l.areaName ?? 'Không gắn khu vực'} · {formatMoney(l.unitPrice)} / {l.unit} · thuế {l.taxRate}%</li>)}</ul></>}
          {r.snapshot.confirmation && <Button variant="secondary" onClick={() => void priceListsApi.downloadResponseDocument(code, r.snapshot.confirmation!.id, r.snapshot.confirmation!.documentName).catch(e => setError(approvalError(e)))}>Tải căn cứ xác nhận khách hàng</Button>}
          {r.snapshot.basis?.original && <div><h4>Bảng giá gốc {r.snapshot.basis.original.code}</h4><p>{formatDate(r.snapshot.basis.original.effectiveFrom)} – {formatDate(r.snapshot.basis.original.effectiveTo)}</p>
            <ul>{r.snapshot.basis.original.lines.map((l, i) => <li key={i}>{r.snapshot.priceList?.lines.find(x => x.serviceId === l.serviceId && x.areaId === l.areaId)?.serviceName ?? l.serviceId} · {formatMoney(l.unitPrice)} / {l.unit} · thuế {l.taxRate}%</li>)}</ul></div>}
          {r.snapshot.basis?.appendix && <div><p>Phụ lục căn cứ: {r.snapshot.basis.appendix.code}</p>{r.snapshot.basis.appendix.attachments.map(f => <Button key={f.id} variant="secondary" onClick={() => void priceListsApi.downloadBasis(code, r.id, f.id, f.fileName).catch(e => setError(approvalError(e)))}>{f.fileName}</Button>)}</div>}
        </details>
      </article>)}
      </details>}
    </>}
    {action && <Dialog title={`${ACTION[action]} ${code}`} onClose={() => { if (!busy) setAction(null); }} actions={<><Button variant="secondary" disabled={busy} onClick={() => setAction(null)}>Đóng</Button><Button disabled={busy} onClick={() => void save()}>{busy ? 'Đang ghi nhận…' : 'Xác nhận'}</Button></>}>
      <div className="dialog__body">{action === 'submit' ? <p>Trình đúng nội dung hiện tại và tài liệu xác nhận khách hàng theo tuyến Trưởng phòng Kinh doanh → Ban Giám đốc. Nội dung bị khóa trong thời gian chờ duyệt.</p>
        : action === 'assign' ? <label>Người được giao<select value={assignee} disabled={busy} onChange={e => setAssignee(e.target.value)}><option value="">Chọn người duyệt</option>{data?.candidates.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
          : <TextAreaField label={action === 'withdraw' ? 'Lý do rút' : 'Ý kiến / lý do'} required value={comment} disabled={busy} maxLength={4000} onChange={e => setComment(e.target.value)} />}
        {error && <Alert tone="danger" title="Chưa hoàn tất">{error}</Alert>}
        {conflicts.length > 0 && <ul>{conflicts.map((c, i) => <li key={i}>{c.priceListCode} · {c.service} · {c.area ?? 'Không gắn khu vực'} · {formatDate(c.from)} – {formatDate(c.to)}</li>)}</ul>}
      </div></Dialog>}
  </section>;
}
