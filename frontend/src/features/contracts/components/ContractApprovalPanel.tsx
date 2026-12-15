import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useUnsavedChanges } from '@/app/providers/SessionProvider';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import { approvalApi, type ReviewDocument, type ReviewRequest } from '../api/approvalApi';
import type { ApprovalDecision } from '../types/contract';
import { approvalError, approvalPermission, approvalStepFor, approvalView, ownStep, signsToApprove, stepLabel, type ApprovalRecord } from '../utils/approvalReview';
import { latestRound, STEP_LABELS } from '../utils/contractStatus';
import { LegalCoordinationPanel } from '../pages/LegalCoordinationPanel';
import { AppendixReviewComparison } from './AppendixReviewComparison';
import { ReviewPriceLists } from './ReviewPriceLists';
import '@/components/feedback/ReviewDecision.css';

const DECISIONS: ApprovalDecision[] = ['approve', 'revision', 'reject'];
const DECISION_HINT: Record<ApprovalDecision, string> = {
  approve: 'Ghi nhận kết quả và tiếp tục quy trình.',
  revision: 'Trả hồ sơ để người phụ trách chỉnh sửa.',
  reject: 'Kết thúc lượt duyệt hiện tại.',
};
const EXIT_HINT: Record<ApprovalDecision, string> = {
  approve: 'Duyệt văn bản; Kinh doanh tạo phiên ký với khách hàng.',
  revision: '',
  reject: 'Hồ sơ khép lại, hợp đồng giữ nguyên hiệu lực.',
};
const SIGN_HINT = 'Mở trang ký; hồ sơ được duyệt khi bạn ký và hệ thống gửi ký cho khách hàng.';
const label = (decision: ApprovalDecision, step: string, sign = false, forwards = false) => decision === 'revision' ? 'Yêu cầu chỉnh sửa'
  : decision === 'reject' ? 'Từ chối' : sign ? 'Ký duyệt' : forwards ? 'Duyệt và trình Tổng Giám đốc'
  : step === 'board' ? 'Phê duyệt' : step === 'legal' ? 'Chấp thuận và trình Ban Giám đốc' : 'Chấp thuận';

/** Review panel shared by the contract and appendix detail pages. */
export function ContractApprovalPanel({ contract, user, onRefresh, children }: {
  contract: ApprovalRecord;
  user: CurrentUser;
  onRefresh: () => Promise<void>;
  children: (slots: { reviewAction?: ReactNode; reviewNotice?: ReactNode; reviewCard?: ReactNode }) => ReactNode;
}) {
  const choiceName = useId();
  const step = approvalStepFor(user);
  const round = latestRound(contract);
  const assigned = Boolean(step && user.permissions.has(approvalPermission(step))
    && round?.steps.some(s => s.key === step && s.assigneeId === user.id));
  const [doc, setDoc] = useState<ReviewDocument | null>(null);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [comment, setComment] = useState('');
  const [decision, setDecision] = useState<ApprovalDecision>('approve');
  const [commentError, setCommentError] = useState('');
  const [confirm, setConfirm] = useState(false);
  const [error, setError] = useState('');
  const [blocked, setBlocked] = useState(false);
  const [notice, setNotice] = useState('');
  const [signUrl, setSignUrl] = useState('');
  const [reload, setReload] = useState(0);
  const keys = useRef(new Map<string, string>());
  const inFlight = useRef(false);
  const mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  const target = `${contract.id}|${round?.id ?? round?.no}|${user.id}`;
  const currentTarget = useRef(target); currentTarget.current = target;
  useUnsavedChanges(comment.trim() ? `Nhận xét rà soát ${contract.code}` : null);
  useEffect(() => { setComment(''); setDecision('approve'); setConfirm(false); setNotice(''); setSignUrl(''); keys.current.clear(); }, [target]);
  useEffect(() => {
    const abort = new AbortController();
    setDoc(null); setError('');
    if (!contract.id || !step || !assigned || !round) { setLoading(false); return; }
    setLoading(true);
    approvalApi.read(contract.id, step, abort.signal).then(next => { if (!abort.signal.aborted) { setDoc(next); setBlocked(false); } })
      .catch(e => { if (!abort.signal.aborted) setError(approvalError(e)); })
      .finally(() => { if (!abort.signal.aborted) setLoading(false); });
    return () => abort.abort();
  }, [contract.id, contract.version, round?.id, round?.no, round?.result, assigned, step, user.id, reload]);
  const notificationPending = Boolean(doc?.pendingTask?.toLowerCase().includes('thông báo'));
  useEffect(() => {
    if (!notificationPending || !contract.id || !step || !assigned || busy) return;
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout>;
    const checkDelivery = async () => {
      try {
        if (!inFlight.current) {
          const next = await approvalApi.read(contract.id!, step, abort.signal);
          if (!abort.signal.aborted && !inFlight.current) setDoc(next);
        }
      } catch { /* Retain the truthful pending state and manual retry if the API is unavailable. */ }
      if (!abort.signal.aborted) timer = setTimeout(() => void checkDelivery(), 5000);
    };
    timer = setTimeout(() => void checkDelivery(), 5000);
    return () => { abort.abort(); clearTimeout(timer); };
  }, [notificationPending, contract.id, step, assigned, target, busy]);
  const view = approvalView(contract, user, doc);
  if (!step) return children({});
  const mine = doc && step ? ownStep(doc.steps, step, user.id) : undefined;
  const own = mine?.assigneeId === user.id ? mine : undefined;
  const sign = Boolean(doc && own && signsToApprove(doc, own.id));
  const forwards = Boolean(own?.key === 'board' && doc?.steps.some(s => s.key === 'board' && s.order > own.order));
  const signing = sign && decision === 'approve';
  const disabled = busy || loading;
  const actionDisabled = disabled || blocked;
  const appendixMissing = doc?.documentType === 'appendix' && !doc.appendix;
  const decisionBlocked = appendixMissing && (step === 'sales' || decision === 'approve');
  async function refresh() {
    if (inFlight.current) return;
    setLoading(true); setError('');
    try { await onRefresh(); setReload(n => n + 1); }
    catch (e) { setError(approvalError(e)); }
    finally { setLoading(false); }
  }
  async function act(action: 'accept' | 'decide' | 'retry') {
    if (!doc || !own || !step || inFlight.current || blocked || view.kind === 'stale') return;
    if (action === 'decide' && !signing && !comment.trim()) { setConfirm(false); setCommentError('Nhập ý kiến/kết luận hoặc lý do bắt buộc.'); return; }
    const expected: ReviewRequest = { roundId: doc.roundId, stepId: own.id, viewedVersion: contract.version, step };
    const body = { ...expected, decision, comment: comment.trim() };
    const signature = JSON.stringify([doc.id, action, action === 'decide' ? body : expected]);
    let key = keys.current.get(signature);
    if (!key) { key = crypto.randomUUID(); keys.current.set(signature, key); }
    const requestedTarget = target;
    inFlight.current = true; setBusy(true); setError(''); setNotice('');
    if (action === 'decide' && signing) {
      // Opened before the request so the browser does not block it as a pop-up.
      const page = window.open('', '_blank');
      try {
        const { url } = await approvalApi.signApproval(doc.id, expected, key);
        if (page) { page.opener = null; page.location.href = url; }
        if (!mounted.current || currentTarget.current !== requestedTarget) return;
        setConfirm(false); setSignUrl(url);
        setNotice('Đã mở trang ký duyệt. Hồ sơ chuyển sang Đã duyệt khi bạn ký; sau đó hệ thống gửi ký cho khách hàng.');
      } catch (e) {
        page?.close();
        if (!mounted.current || currentTarget.current !== requestedTarget) return;
        setConfirm(false); setError(approvalError(e));
        if (e instanceof ApiError && [403, 409].includes(e.status)) setBlocked(true);
      } finally { inFlight.current = false; setBusy(false); }
      return;
    }
    try {
      const result = action === 'accept' ? await approvalApi.accept(doc.id, expected, key)
        : action === 'retry' ? await approvalApi.retry(doc.id, step, key) : await approvalApi.decide(doc.id, body, key);
      if (!mounted.current || currentTarget.current !== requestedTarget) return;
      setDoc(result.document); setConfirm(false);
      if (action === 'decide') setComment('');
      keys.current.delete(signature);
      const saved = action === 'accept' ? 'Đã tiếp nhận rà soát. Hồ sơ chuyển sang Đang rà soát.'
        : action === 'retry' ? 'Đã xử lý lại thông báo. Kết quả duyệt đã lưu được giữ nguyên.'
        : decision === 'revision' ? 'Đã yêu cầu chỉnh sửa. Lượt duyệt dừng lại; hồ sơ phải được trình lại từ Trưởng phòng Kinh doanh.'
        : decision === 'reject' ? 'Đã từ chối hồ sơ và kết thúc lượt duyệt.'
        : step === 'legal' ? 'Đã chấp thuận và trình hồ sơ lên Ban Giám đốc. Kết luận Pháp chế đã được lưu; hồ sơ được giao thẳng cho Phó Giám đốc.'
        : forwards ? 'Đã duyệt và trình Tổng Giám đốc ký duyệt.'
        : step === 'board' ? 'Phê duyệt thành công. Hồ sơ chuyển sang Đã duyệt; phiên bản được duyệt bị khóa chỉnh sửa.'
        : 'Đã chấp thuận tại Trưởng phòng Kinh doanh. Hồ sơ tiếp tục ở bước Pháp chế; nếu chưa có người nhận thì cần phân công.';
      setNotice(saved);
      try { await onRefresh(); } catch { setNotice(`${saved} Chưa tải lại được phần chi tiết; hãy tải lại hồ sơ để kiểm tra trạng thái mới nhất.`); }
    } catch (e) {
      if (!mounted.current || currentTarget.current !== requestedTarget) return;
      setConfirm(false); setError(approvalError(e));
      if (e instanceof ApiError && [403, 409].includes(e.status)) setBlocked(true);
      if (e instanceof ApiError && e.status === 409) setDoc(null);
    } finally { inFlight.current = false; setBusy(false); }
  }
  const reviewTitle = step === 'board' ? 'Quyết định phê duyệt' : step === 'legal' ? 'Kết luận rà soát pháp lý' : 'Quyết định rà soát';
  const commentLabel = decision === 'revision' ? 'Nội dung cần chỉnh sửa và lý do' : decision === 'reject' ? 'Lý do từ chối'
    : step === 'legal' ? 'Kết luận rà soát pháp lý' : step === 'board' ? 'Ý kiến phê duyệt' : 'Ý kiến rà soát';
  const confirmationEffect = decision === 'revision' ? 'Hồ sơ được trả về để chỉnh sửa và trình lại.'
    : decision === 'reject' ? 'Lượt duyệt hiện tại sẽ kết thúc.'
    : doc?.documentType === 'exit' ? EXIT_HINT.approve
    : signing ? 'Trang ký mở ở thẻ mới. Hồ sơ và bảng giá kèm theo chuyển sang Đã duyệt khi bạn ký; sau đó hệ thống gửi ký cho khách hàng.'
    : forwards ? 'Hồ sơ sẽ chuyển đến Tổng Giám đốc ký duyệt.'
    : step === 'board' ? 'Hồ sơ sẽ chuyển sang Đã duyệt.'
    : step === 'legal' ? 'Hồ sơ sẽ chuyển đến Ban Giám đốc.'
    : 'Hồ sơ sẽ chuyển sang bước rà soát pháp lý.';
  const reviewAction = doc && view.kind === 'accept'
    ? <Button disabled={actionDisabled} onClick={() => void act('accept')}>Tiếp nhận rà soát</Button>
    : null;
  const reloadButton = <Button variant="secondary" disabled={disabled} onClick={() => void refresh()}>Tải lại hồ sơ</Button>;
  const reviewNotice = <>
    {error && <Alert tone="danger" title="Chưa hoàn tất thao tác" action={reloadButton}>{error}</Alert>}
    {notice && <Alert tone="success" title="Kết quả xử lý" action={signUrl
      ? <a className="contract-link" href={signUrl} target="_blank" rel="noopener noreferrer">Mở trang ký duyệt</a> : undefined}>{notice}</Alert>}
    {loading && !notice && <p className="review-panel__text" role="status">Đang kiểm tra lượt duyệt và phân công…</p>}
    {!loading && !error && round?.result === 'in-progress' && <Alert
      tone={view.kind === 'stale' ? 'warning' : 'info'}
      title={view.kind === 'accept' ? 'Hồ sơ chờ bạn tiếp nhận' : view.kind === 'decide' ? 'Đang xử lý hồ sơ được giao' : STEP_LABELS[step]}
      action={view.kind === 'stale' ? reloadButton : !assigned && user.permissions.has('approvals.assign')
        ? <Link className="contract-link" to={ROUTES.approvalAssignments}>Mở Phân công người duyệt</Link> : undefined}>
      {view.message}
    </Alert>}
    {assigned && !contract.id && <Alert tone="warning" title="Chưa tải đủ thông tin xử lý">Hồ sơ chưa có định danh phục vụ phê duyệt. Hãy tải lại sau khi cập nhật API.</Alert>}
    {doc?.pendingTask && <Alert tone="warning" title="Có phần việc chờ xử lý" action={notificationPending
      ? <Button variant="secondary" disabled={actionDisabled} onClick={() => void act('retry')}>Gửi lại thông báo</Button> : undefined}>
      {doc.pendingTask}
    </Alert>}
    {appendixMissing && <Alert tone="warning" title="Chưa tải được hợp đồng gốc">{step === 'sales'
      ? 'Chưa thể ghi nhận quyết định cho đến khi xem được hợp đồng gốc và nội dung điều chỉnh của phụ lục.'
      : 'Chưa thể chấp thuận khi chưa đối chiếu được với hợp đồng gốc; vẫn có thể yêu cầu chỉnh sửa hoặc từ chối.'}</Alert>}
    {doc?.appendix && <AppendixReviewComparison appendix={doc.appendix} showRelated={step !== 'sales'} />}
    {doc?.priceLists?.length ? <ReviewPriceLists lists={doc.priceLists} /> : null}
  </>;
  const reviewCard = doc && (view.kind === 'decide' || (step === 'legal' && view.kind !== 'accept')) ? <section
    className={step === 'sales' ? 'review-panel review-panel--manager' : 'review-panel'}
    aria-label={`Rà soát ${own && doc ? stepLabel(own, doc.steps) : STEP_LABELS[step]}`} aria-busy={disabled}>
    {doc && view.kind === 'decide' && <>
      <div className="review-panel__head"><div><h2>{reviewTitle}</h2><p>Lượt {round?.no} · Bản trình {round?.contractVersion}</p></div></div>
      {doc.steps.some(s => s.order < (own?.order ?? 0)) && <details className="review-panel__previous">
        <summary>Kết quả các bước trước</summary>
        {doc.steps.filter(s => s.order < (own?.order ?? 0)).map(s =>
          <div key={s.id}>
            <strong>{stepLabel(s, doc.steps)}</strong>
            {s.assigneeName && <span>{s.assigneeName}</span>}
            {s.decidedAt && <time dateTime={s.decidedAt}>{formatDateTime(s.decidedAt)}</time>}
            {s.comment && <p>{s.comment}</p>}
          </div>)}
      </details>}
      <div className="review-panel__decisions" role="radiogroup" aria-label="Chọn quyết định">{DECISIONS.filter(d => d !== 'revision' || doc?.documentType !== 'exit').map(d =>
        <label key={d}
          className={`review-option review-option--${d}${decision === d ? ' review-option--selected' : ''}`}
        >
          <input type="radio" name={choiceName} checked={decision === d} disabled={disabled}
            aria-label={label(d, step, sign, forwards)} onChange={() => { setDecision(d); setCommentError(''); }} />
          <span><strong>{label(d, step, sign, forwards)}</strong><small>{doc?.documentType === 'exit' ? EXIT_HINT[d] : sign && d === 'approve' ? SIGN_HINT : DECISION_HINT[d]}</small></span>
        </label>)}</div>
      {!signing && <TextAreaField label={commentLabel} required maxLength={4000} value={comment} error={commentError} disabled={disabled}
        hint={doc.appendix && step === 'legal' && decision === 'approve' ? 'Ghi rõ kết quả đối chiếu với hợp đồng gốc và các phụ lục liên quan, kể cả phụ lục chồng lấn thời gian áp dụng.' : undefined}
        onChange={e => { setComment(e.target.value); setCommentError(''); }} />}
      <div className="review-panel__actions"><Button block variant={decision === 'reject' ? 'danger' : 'primary'} disabled={actionDisabled || decisionBlocked} onClick={() => {
        if (!signing && !comment.trim()) { setCommentError('Nhập ý kiến/kết luận hoặc lý do bắt buộc.'); requestAnimationFrame(() => document.querySelector<HTMLElement>('.review-panel [aria-invalid="true"]')?.focus()); return; } setConfirm(true);
      }}>{label(decision, step, sign, forwards)}</Button></div>
    </>}
    {doc && step === 'legal' && <LegalCoordinationPanel key={doc.roundId} document={doc} editable={view.kind === 'decide' && !actionDisabled} />}
  </section> : null;
  return <>
    {children({ reviewAction, reviewNotice, reviewCard })}
    {confirm && <Dialog title={`${label(decision, step, sign, forwards)} hồ sơ?`} className="approval-confirm-dialog" width={640}
      initialFocus="first" onClose={() => { if (!busy) setConfirm(false); }} actions={<><Button variant="secondary" disabled={busy} onClick={() => setConfirm(false)}>Quay lại</Button>
        <Button variant={decision === 'reject' ? 'danger' : 'primary'} disabled={busy} onClick={() => void act('decide')}>{busy ? 'Đang lưu…' : 'Xác nhận'}</Button></>}>
      <div className="approval-confirm-dialog__body">
        <dl className="approval-confirm-dialog__summary">
          <div><dt>Mã hồ sơ</dt><dd>{contract.code}</dd></div>
          <div><dt>Lượt duyệt</dt><dd>{round?.no ?? '—'}</dd></div>
          <div><dt>Phiên bản</dt><dd>{contract.version}</dd></div>
        </dl>
        {!signing && <section className="approval-confirm-dialog__comment">
          <h3>{commentLabel}</h3>
          <p>{comment.trim()}</p>
        </section>}
        <p className="review-panel__text">{confirmationEffect}</p>
      </div>
    </Dialog>}
  </>;
}
