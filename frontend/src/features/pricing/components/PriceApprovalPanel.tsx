import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { Alert } from '@/components/feedback/Alert';
import { ApprovalTimeline } from '@/components/feedback/ApprovalTimeline';
import { TextAreaField } from '@/components/form/TextAreaField';
import { SelectField } from '@/components/form/SelectField';
import { Icon } from '@/components/icon/Icon';
import { documentRequest } from '@/features/contracts/api/documentApi';
import { ApiError, json } from '@/features/contracts/api/contractHttp';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListDetail, PriceListFull } from '../types/priceList';
import { priceConflicts, type PriceConflict } from '../utils/priceListPresentation';
import '@/components/feedback/ReviewDecision.css';

type Step = { id: string; order: number; name: string; assigneeId: string | null; assigneeName: string | null; assignedByName: string | null;
  assignedAt: string | null; status: string; decision: string | null; comment: string | null; decidedAt: string | null };
type Round = { id: string; no: number; version: number; result: string; submittedByName: string; submittedAt: string; endedAt: string | null; endReason: string | null;
  steps: Step[]; snapshot: { priceList?: PriceListDetail; confirmation?: { id: string; documentName: string }; basis?: {
    original?: { code: string; effectiveFrom: string; effectiveTo: string; lines: PriceListDetail['lines'] };
    appendix?: { code: string; attachments: { id: string; fileName: string }[] } } } };
type Progress = { code: string; status: string; version: number; asOf: string; canSubmit: boolean; canWithdraw: boolean; canDecide: boolean; canAssign: boolean;
  candidates: { id: string; name: string }[]; assignmentManagers: { id: string; name: string }[]; rounds: Round[] };
type PriceSubmitPreview = {
  version: number;
  roundNo: number;
  firstApprover: { id: string; name: string };
  confirmation: { id: string; documentName: string; recordedAt: string };
};
const DECISIONS = ['approve', 'revision', 'reject'] as const;
type Decision = typeof DECISIONS[number];
type ModalAction = 'submit' | 'withdraw' | 'assign';
type Action = ModalAction | Decision;
const LABEL: Record<string, string> = { Running: 'Đang xử lý', Completed: 'Đã phê duyệt', RevisionRequested: 'Yêu cầu chỉnh sửa', Rejected: 'Bị từ chối', Withdrawn: 'Đã kết thúc',
  Pending: 'Chờ xử lý', NotStarted: 'Chưa đến lượt', Reviewing: 'Đang xem xét', Skipped: 'Đã đóng', Approve: 'Phê duyệt', Reject: 'Từ chối', RequestRevision: 'Yêu cầu chỉnh sửa' };
const ACTION: Record<Action, string> = { submit: 'Trình duyệt', withdraw: 'Rút bảng giá', approve: 'Phê duyệt', revision: 'Yêu cầu chỉnh sửa', reject: 'Từ chối', assign: 'Phân công Ban Giám đốc' };
const DECISION_HINT: Record<Decision, string> = {
  approve: 'Ghi nhận kết quả tại bước hiện tại.',
  revision: 'Trả bảng giá để chỉnh sửa.',
  reject: 'Kết thúc lượt duyệt.',
};
// Stored snapshots may lack dates, which formatDate cannot render.
const snapshotDate = (value?: string | null) => value ? formatDate(value) : '—';

function priceStep(step: Step, round: Round, managers: Progress['assignmentManagers']) {
  const needsAssignment = round.result === 'Running' && !step.assigneeId
    && step.order === 2 && round.steps.some(previous => previous.order === 1 && previous.decision === 'Approve');
  const state = step.decision === 'Approve' || step.status === 'Completed' && !step.decision ? 'done'
    : step.decision ? 'stopped'
      : step.status === 'Skipped' ? 'skipped'
        : needsAssignment ? 'unassigned'
          : step.status === 'Reviewing' ? 'reviewing'
            : step.status === 'Pending' ? 'pending-accept' : 'waiting';
  const label = step.decision ? LABEL[step.decision] ?? step.decision
    : needsAssignment ? 'Chờ phân công' : LABEL[step.status] ?? step.status;
  const tone = state === 'done' ? 'success' : step.decision === 'Reject' ? 'danger'
    : state === 'unassigned' || state === 'stopped' ? 'warning'
      : state === 'reviewing' || state === 'pending-accept' ? 'accent' : 'neutral';
  const at = step.decidedAt ?? step.assignedAt;
  const meta = step.assigneeName ? [step.assigneeName, at && formatDateTime(at)].filter(Boolean).join(' · ')
    : needsAssignment ? managers.map(manager => manager.name).join(', ') : undefined;
  return { id: step.id, label: step.name, state, badge: { label, tone }, meta } as const;
}
export function approvalError(error: unknown): string {
  const messages: Record<string, string> = {
    CUSTOMER_CONFIRMATION_REQUIRED: 'Cần khách hàng đồng ý nội dung hiện tại kèm tài liệu xác nhận.',
    PRICE_OVERLAP: 'Có bảng giá đã duyệt trùng thời gian và phạm vi. Không thể phê duyệt; ghi nhận từ chối kèm lý do xung đột.',
    PRICE_VERSION_DATE_INVALID: 'Ngày bắt đầu phiên bản không còn hợp lệ hoặc đã có bảng thanh toán. Yêu cầu chỉnh sửa và lấy lại xác nhận khách hàng.',
    WITHDRAWAL_TOO_LATE: 'Bước đầu đã được xử lý nên không thể rút.', NO_APPROVER: 'Chưa có Trưởng phòng Kinh doanh hợp lệ để nhận hồ sơ.',
    SUBMISSION_PREVIEW_CHANGED: 'Lượt duyệt, người nhận hoặc căn cứ xác nhận đã thay đổi. Kiểm tra lại trước khi trình.',
    ALREADY_SUBMITTED: 'Bảng giá đã có lượt duyệt đang xử lý. Tải lại bảng giá để xem kết quả.',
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
export function PriceApprovalPanel({ price, actionTarget, noticeTarget, onChanged, onCancel, submitRequest = 0, children }: {
  price: PriceListFull['priceList'];
  actionTarget: HTMLDivElement | null;
  noticeTarget: HTMLDivElement | null;
  onChanged: () => Promise<void>;
  /** Có khi người dùng được hủy bảng giá. */
  onCancel?: () => void;
  submitRequest?: number;
  children: ReactNode;
}) {
  const { code } = price;
  const { user } = useAuth();
  const choiceName = useId();
  const [data, setData] = useState<Progress | null>(null);
  const [error, setError] = useState('');
  const [conflicts, setConflicts] = useState<PriceConflict[]>([]);
  const [revision, setRevision] = useState(0);
  const [action, setAction] = useState<ModalAction | null>(null);
  const [preview, setPreview] = useState<PriceSubmitPreview | null>(null);
  const [previewRetry, setPreviewRetry] = useState(0);
  const [decision, setDecision] = useState<Decision>('approve');
  const [decisionNote, setDecisionNote] = useState('');
  const [decisionError, setDecisionError] = useState('');
  const [notice, setNotice] = useState('');
  const [comment, setComment] = useState('');
  const [assignee, setAssignee] = useState('');
  const [busy, setBusy] = useState(false);
  const keys = useRef(new Map<string, string>());
  const lock = useRef(false);
  useEffect(() => {
    const abort = new AbortController(); setError(''); setData(null);
    documentRequest<Progress>(`/price-lists/${encodeURIComponent(code)}/approval`, { signal: abort.signal })
      .then(next => { if (!abort.signal.aborted) setData(next); })
      .catch(e => { if (!abort.signal.aborted) setError(approvalError(e)); });
    return () => abort.abort();
  }, [code, price.version, revision, user?.id]);
  useEffect(() => {
    if (action !== 'submit') return;
    const controller = new AbortController();
    setPreview(null);
    setError('');
    setConflicts([]);
    documentRequest<PriceSubmitPreview>(
      `/price-lists/${encodeURIComponent(code)}/approval/submit-preview?version=${price.version}`,
      { signal: controller.signal },
    ).then(result => {
      if (!controller.signal.aborted) setPreview(result);
    }).catch(error => {
      if (controller.signal.aborted) return;
      setError(approvalError(error));
      setConflicts(priceConflicts(error));
    });
    return () => controller.abort();
  }, [action, code, price.version, previewRetry]);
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
    else setError('Bảng giá hiện tại chưa đủ điều kiện trình duyệt. Hãy tải lại và kiểm tra trạng thái.');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [submitRequest, data]);
  function open(next: ModalAction) { setAction(next); setPreview(null); setComment(''); setAssignee(''); setError(''); setConflicts([]); }
  const round = data?.rounds.find(r => r.result === 'Running');
  const step = round?.steps.find(s => s.decision === null && s.status !== 'Skipped');
  async function save(next: Action, note: string, inline = false) {
    if (!data || lock.current) return;
    const version = next === 'submit' ? preview?.version : data.version;
    if (version == null) return;
    const reportError = inline ? setDecisionError : setError;
    if (version !== price.version) { reportError('Bản nội dung đã thay đổi. Hãy tải lại bảng giá và kiểm tra trước khi xác nhận.'); return; }
    if ((next === 'withdraw' || inline) && !note.trim()) { reportError('Nhập ý kiến hoặc lý do.'); return; }
    if (next === 'assign' && !assignee) { reportError('Chọn người được giao.'); return; }
    const payload = next === 'submit' && preview ? {
      baseVersion: version,
      expected: { roundNo: preview.roundNo, firstApproverId: preview.firstApprover.id, confirmationId: preview.confirmation.id },
    } : {
      baseVersion: version, roundId: round?.id,
      ...(next === 'withdraw' ? { reason: note.trim() } : next === 'assign' ? { stepId: step?.id, assigneeId: assignee }
        : { stepId: step?.id, action: next, comment: note.trim() }),
    };
    const body = json(payload); const fingerprint = next + body;
    let key = keys.current.get(fingerprint); if (!key) { key = crypto.randomUUID(); keys.current.set(fingerprint, key); }
    const path = next === 'submit' || next === 'withdraw' || next === 'assign' ? next : 'decisions';
    lock.current = true; setBusy(true); reportError(''); setConflicts([]); setNotice('');
    try {
      await documentRequest(`/price-lists/${encodeURIComponent(code)}/approval/${path}`, { method: 'POST', body, headers: { 'Idempotency-Key': key } });
      keys.current.clear(); setAction(null); setDecisionNote(''); setDecision('approve'); setRevision(n => n + 1);
      setNotice(next === 'submit' ? `Đã trình duyệt bảng giá ${code}`
        : next === 'withdraw' ? `Đã rút bảng giá ${code}`
          : next === 'assign' ? 'Đã phân công người duyệt Ban Giám đốc'
            : next === 'approve' && step?.order === 1 ? 'Đã phê duyệt bước 1 và chuyển Ban Giám đốc'
              : next === 'approve' ? 'Đã duyệt nội bộ' : `Đã ghi nhận ${ACTION[next].toLocaleLowerCase('vi')}`);
      try { await onChanged(); } catch { setError('Quyết định đã lưu. Tải lại trang để xem trạng thái mới nhất.'); }
    } catch (e) {
      reportError(approvalError(e));
      setConflicts(priceConflicts(e));
      if (next === 'submit' && e instanceof ApiError && [400, 403, 404, 409, 422].includes(e.status)) setPreview(null);
    }
    finally { lock.current = false; setBusy(false); }
  }
  const latest = data?.rounds.reduce<Round | undefined>((a, r) => (!a || r.no > a.no ? r : a), undefined);
  const rejection = price.status === 'Rejected' && latest?.result === 'Rejected' ? latest.steps.find(s => s.decision === 'Reject') : undefined;
  const canDecide = Boolean(step && data?.version === price.version && data.canDecide && user?.permissions.has('approvals.approve'));
  const decisionLabel = decision === 'approve' && step?.order === 1 ? 'Phê duyệt và chuyển Ban Giám đốc' : ACTION[decision];
  const readyToSubmit = preview?.version === price.version;
  const actionButtons = <>
    {data?.canWithdraw && <Button variant="secondary" disabled={busy} onClick={() => open('withdraw')}>Rút bảng giá</Button>}
    {data?.canAssign && <Button disabled={busy} onClick={() => open('assign')}>Phân công người duyệt BGĐ</Button>}
  </>;
  return <>
    {actionTarget && createPortal(actionButtons, actionTarget)}
    {noticeTarget && createPortal(<>
      {notice && <Alert tone="success" title={notice} />}
      {!notice && rejection && <Alert tone="warning" title="Bảng giá bị từ chối"
        action={onCancel && <button type="button" className="price-link" onClick={onCancel}>Hủy bảng giá</button>}>
        Lý do từ chối: {rejection.comment || '—'} ({rejection.assigneeName ?? ''}{rejection.decidedAt ? ` · ${formatDateTime(rejection.decidedAt)}` : ''}).
        {onCancel && ' Nếu không trình lại, hủy bảng giá để đóng hồ sơ và lập bảng giá mới cho phạm vi này.'}
      </Alert>}
      {canDecide && !notice && <Alert tone="info" title={`Bảng giá được giao cho bạn tại bước ${step?.order}`}>
        Kiểm tra bản nội dung trình và tài liệu xác nhận trước khi ghi nhận quyết định.
      </Alert>}
    </>, noticeTarget)}
    {canDecide && <section className="review-panel price-decision" aria-labelledby="price-decision-title">
      <div className="review-panel__head">
        <h2 id="price-decision-title">Quyết định bước {step?.order}</h2>
        {round && <p>Lượt {round.no} · {step?.name} · Bản trình {round.version}</p>}
      </div>
      <div className="review-panel__decisions" role="radiogroup" aria-label="Quyết định duyệt bảng giá">
        {DECISIONS.map(value => <label key={value} className={`review-option review-option--${value}${decision === value ? ' review-option--selected' : ''}`}>
          <input type="radio" name={choiceName} checked={decision === value} disabled={busy} onChange={() => {
            setDecision(value); setDecisionError(''); setConflicts([]);
          }} />
          <span><strong>{ACTION[value]}</strong><small>{DECISION_HINT[value]}</small></span>
        </label>)}
      </div>
      <TextAreaField label={decision === 'approve' ? 'Ý kiến phê duyệt' : decision === 'revision' ? 'Nội dung cần chỉnh sửa và lý do' : 'Lý do từ chối'}
        required value={decisionNote} disabled={busy} maxLength={4000}
        onChange={event => { setDecisionNote(event.target.value); setDecisionError(''); setConflicts([]); }} />
      {decisionError && <Alert tone="danger" title="Chưa hoàn tất quyết định">{decisionError}</Alert>}
      {conflicts.length > 0 && <ul className="price-approval__conflicts">
        {conflicts.map((c, i) => <li key={i}>{c.priceListCode} · {c.service} · {c.area ?? 'Không gắn khu vực'} · {formatDate(c.from)} – {formatDate(c.to)}</li>)}
      </ul>}
      <Button block variant={decision === 'reject' ? 'danger' : 'primary'} disabled={busy}
        onClick={() => void save(decision, decisionNote, true)}>{busy ? 'Đang ghi nhận…' : decisionLabel}</Button>
    </section>}
    {children}
    <section id="price-approval" className="price-card" aria-labelledby="price-approval-title">
    <h2 id="price-approval-title">Tiến độ phê duyệt</h2>
    {data && <p className="price-card__hint">Cập nhật {formatDateTime(data.asOf)} · <button type="button" className="price-link" disabled={busy} onClick={() => setRevision(n => n + 1)}>Làm mới</button></p>}
    {error && !action && <Alert tone="danger" title="Chưa tải được kết quả">{error}</Alert>}
    {!data ? <p role="status">{error ? 'Có thể thử tải lại.' : 'Đang tải tiến độ…'}</p> : <>
      {!latest && <StatusBadge label="Chưa gửi trình duyệt" />}
      {latest && <>
        <p className="price-card__hint">Lượt {latest.no} · {LABEL[latest.result] ?? latest.result} · trình {formatDateTime(latest.submittedAt)}</p>
        <ApprovalTimeline compact steps={latest.steps.map(step => priceStep(step, latest, data.assignmentManagers))} />
      </>}
      {!!data.rounds.length && <details className="price-rounds"><summary>Chi tiết các lượt, nội dung và căn cứ đã trình</summary>
      {data.rounds.map(r => <article key={r.id} className="side-card">
        <h3>Lượt {r.no} · {LABEL[r.result] ?? r.result}</h3><p>{r.submittedByName} · {formatDateTime(r.submittedAt)} · bản nội dung {r.version}</p>
        {r.endReason && <p>{r.endReason === 'RequesterWithdrawal' ? 'Người trình đã rút bảng giá.' : r.endReason === 'DocumentCancelled' ? 'Lượt dừng do hồ sơ bị hủy.' : r.endReason}</p>}
        <ol>{r.steps.map(s => <li key={s.id}><strong>{s.name}</strong>: {s.status === 'Completed' ? 'Đã xử lý' : LABEL[s.status] ?? s.status} · {s.assigneeName ?? (r.result === 'Running' && s.order === 2 ? `Chờ phân công: ${data.assignmentManagers.map(m => m.name).join(', ') || 'Đầu mối Ban Giám đốc chưa được cấu hình'}` : 'Chưa phân công')}
          {s.assignedByName && <p>Phân công: {s.assignedByName} · {s.assignedAt && formatDateTime(s.assignedAt)}</p>}
          {s.decision && <p>{LABEL[s.decision]} · {s.decidedAt && formatDateTime(s.decidedAt)} · {s.comment}</p>}</li>)}</ol>
        <details><summary>Nội dung và căn cứ đã trình</summary>
          {r.snapshot.priceList && <><p>{r.snapshot.priceList.code} · {snapshotDate(r.snapshot.priceList.effectiveFrom)} – {snapshotDate(r.snapshot.priceList.effectiveTo)}</p>
            <ul>{r.snapshot.priceList.lines.map((l, i) => <li key={i}>{l.serviceName} · {l.areaName ?? 'Không gắn khu vực'} · {formatMoney(l.unitPrice)} / {l.unit} · thuế {l.taxRate}%</li>)}</ul></>}
          {r.snapshot.confirmation && <Button variant="secondary" onClick={() => void priceListsApi.downloadResponseDocument(code, r.snapshot.confirmation!.id, r.snapshot.confirmation!.documentName).catch(e => setError(approvalError(e)))}>Tải căn cứ xác nhận khách hàng</Button>}
          {r.snapshot.basis?.original && <div><h4>Bảng giá gốc {r.snapshot.basis.original.code}</h4><p>{snapshotDate(r.snapshot.basis.original.effectiveFrom)} – {snapshotDate(r.snapshot.basis.original.effectiveTo)}</p>
            <ul>{r.snapshot.basis.original.lines.map((l, i) => <li key={i}>{r.snapshot.priceList?.lines.find(x => x.serviceId === l.serviceId && x.areaId === l.areaId)?.serviceName ?? l.serviceId} · {formatMoney(l.unitPrice)} / {l.unit} · thuế {l.taxRate}%</li>)}</ul></div>}
          {r.snapshot.basis?.appendix && <div><p>Phụ lục căn cứ: {r.snapshot.basis.appendix.code}</p>{r.snapshot.basis.appendix.attachments.map(f => <Button key={f.id} variant="secondary" onClick={() => void priceListsApi.downloadBasis(code, r.id, f.id, f.fileName).catch(e => setError(approvalError(e)))}>{f.fileName}</Button>)}</div>}
        </details>
      </article>)}
      </details>}
    </>}
    {action && <Dialog title={`${ACTION[action]}${action === 'submit' ? ' bảng giá' : ''} ${code}?`}
      width={action === 'submit' ? 640 : 520} initialFocus="first" onClose={() => { if (!busy) setAction(null); }}
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setAction(null)}>{action === 'submit' ? 'Không' : 'Đóng'}</Button>
        <Button disabled={busy || !data || (action === 'submit' && !readyToSubmit)} onClick={() => void save(action, comment)}>{busy ? 'Đang ghi nhận…' : action === 'submit' ? 'Xác nhận trình' : 'Xác nhận'}</Button></>}>
      <div className="price-approval__dialog">{action === 'submit' ? <>
        <p>Kiểm tra bản nội dung, căn cứ và tuyến duyệt. Sau khi trình, bản này được cố định cho lượt duyệt.</p>
        <section className="price-approval__dialog-group">
          <h3><Icon name="lock" size={16} /> Bản nội dung trình</h3>
          <dl>
            <div><dt>Mã bảng giá</dt><dd>{code}</dd></div>
            <div><dt>Lượt duyệt</dt><dd>{preview ? `Lượt ${preview.roundNo} (mới)` : '—'}</dd></div>
            <div><dt>Khách hàng</dt><dd>{price.customerCode} · {price.customerName}</dd></div>
            <div><dt>Hợp đồng</dt><dd>{price.contractCode} · {price.contractTitle}</dd></div>
            <div><dt>Phạm vi áp dụng</dt><dd>{[...new Set(price.lines.map(line => line.serviceName))].join(' · ')}</dd></div>
            <div><dt>Thời gian hiệu lực</dt><dd>{formatDate(price.effectiveFrom)} – {formatDate(price.effectiveTo)}</dd></div>
            <div>
              <dt>Dòng giá</dt>
              <dd>
                <strong>{price.lines.length} dòng</strong>
                <ul className="price-approval__lines">
                  {price.lines.map(line => <li key={`${line.serviceId}:${line.areaId ?? ''}`}>
                    {line.serviceName}{line.areaName ? ` · ${line.areaName}` : ''} · {formatMoney(line.unitPrice)} / {line.unit} · thuế {line.taxRate}%
                  </li>)}
                </ul>
              </dd>
            </div>
            <div><dt>Kiểm tra trùng thời gian</dt><dd>{readyToSubmit ? 'Không trùng bảng giá nào cùng hợp đồng, dịch vụ và khu vực.' : '—'}</dd></div>
          </dl>
        </section>
        <section className="price-approval__dialog-group">
          <h3><Icon name="file" size={16} /> Căn cứ</h3>
          <dl>
            <div><dt>Xác nhận của khách hàng</dt><dd>{preview ? `Đồng ý · ${formatDateTime(preview.confirmation.recordedAt)} · khớp nội dung hiện tại` : '—'}</dd></div>
            <div><dt>Tài liệu xác nhận</dt><dd>{preview?.confirmation.documentName ?? '—'}</dd></div>
            <div><dt>Bản nội dung</dt><dd>Bản {price.version} · {formatDateTime(price.updatedAt)}</dd></div>
          </dl>
        </section>
        <section className="price-approval__dialog-group">
          <h3><Icon name="workflow" size={16} /> Tuyến duyệt</h3>
          <dl>
            <div><dt>Bước 1 · Trưởng phòng Kinh doanh</dt><dd>{preview ? `${preview.firstApprover.name} · nhận nhiệm vụ ngay khi trình` : '—'}</dd></div>
            <div><dt>Bước 2 · Ban Giám đốc</dt><dd>Phân công sau bước 1</dd></div>
          </dl>
        </section>
        {!preview && !error && <p role="status">Đang kiểm tra nội dung và người nhận bước đầu…</p>}
      </> : action === 'assign' ? <SelectField label="Người được giao" required value={assignee} disabled={busy}
        placeholder="Chọn người duyệt" onChange={setAssignee} options={data?.candidates.map(c => ({ value: c.id, label: c.name })) ?? []} />
        : <><p>Bảng giá được trả về Dự thảo nếu bước đầu vẫn chưa xử lý.</p>
          <TextAreaField label="Lý do rút" required value={comment} disabled={busy} maxLength={4000} onChange={e => setComment(e.target.value)} /></>}
        {error && <Alert tone="danger" title="Chưa hoàn tất" action={action === 'submit' && !preview
          ? <Button variant="secondary" disabled={busy} onClick={() => setPreviewRetry(value => value + 1)}>Kiểm tra lại</Button> : undefined}>
          {error}
        </Alert>}
        {conflicts.length > 0 && <ul>{conflicts.map((c, i) => <li key={i}>{c.priceListCode} · {c.service} · {c.area ?? 'Không gắn khu vực'} · {formatDate(c.from)} – {formatDate(c.to)}</li>)}</ul>}
      </div></Dialog>}
    </section>
  </>;
}
