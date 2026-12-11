import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatDateTime, todayIso } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { renewalsApi, type RenewalDecision, type RenewalProposal } from '../api/renewalsApi';
import { ContractPerformance } from '../components/ExpiringContractParts';
import { adjustmentSummary, PROPOSAL_STATUS_BADGE, RENEWAL_HISTORY_LABELS } from '../utils/renewal';
import './Contracts.css';
import './Renewal.css';

type Load = { kind: 'loading' } | { kind: 'ok'; proposal: RenewalProposal } | { kind: 'not-found' } | { kind: 'error' };
type Notice = { tone: 'success' | 'warning' | 'danger' | 'info'; title: string; body: string };
export type RenewalArrival = { saved?: 'draft' | 'submitted' };

const DECIDED: Partial<Record<RenewalDecision, Notice>> = {
  approve: { tone: 'success', title: 'Đã chấp thuận gia hạn', body: 'Người phụ trách được thông báo để lập phụ lục gia hạn. Hợp đồng gốc giữ nguyên ngày kết thúc.' },
  'require-payment': { tone: 'success', title: 'Đã yêu cầu thanh toán trước', body: 'Đề xuất chuyển Chờ khách hàng thanh toán; người phụ trách được thông báo.' },
  return: { tone: 'success', title: 'Đã yêu cầu bổ sung', body: 'Đề xuất trở về Nháp; người phụ trách được thông báo.' },
  reject: { tone: 'success', title: 'Đã ghi nhận không chấp thuận', body: 'Hợp đồng được ghi nhận Không gia hạn và thông báo kết thúc đã gửi Phòng Khai thác, Phòng Kế toán.' },
};

function failureOf(error: unknown): Notice {
  if (!(error instanceof ApiError)) return { tone: 'danger', title: 'Chưa nhận được kết quả', body: 'Mất kết nối. Đề xuất giữ nguyên trạng thái; hãy thử lại.' };
  if (error.code === 'CONFLICT') return { tone: 'warning', title: 'Đề xuất đã thay đổi', body: 'Đề xuất đã được quyết định, rút hoặc cập nhật bởi người khác. Tải lại để xem trạng thái mới nhất.' };
  if (error.code === 'CONTRACT_NOT_ACTIVE') return { tone: 'warning', title: 'Hợp đồng không còn Có hiệu lực', body: 'Không thể tiếp tục xử lý đề xuất.' };
  if (error.status === 403) return { tone: 'danger', title: 'Không đủ quyền', body: 'Trưởng phòng chỉ quyết định đề xuất của phòng mình quản lý.' };
  return { tone: 'danger', title: 'Không thể lưu', body: 'Hệ thống giữ nguyên trạng thái trước đó; hãy thử lại.' };
}

/** Xem đề xuất gia hạn; người phụ trách hủy hoặc lập phụ lục, Trưởng phòng quyết định. */
export function RenewalProposalPage() {
  const { code = '' } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const arrival = location.state as RenewalArrival | null;
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const [notice, setNotice] = useState<Notice | null>(null);
  const [busy, setBusy] = useState(false);
  const [comment, setComment] = useState('');
  const [commentError, setCommentError] = useState('');
  const [choice, setChoice] = useState<RenewalDecision>('approve');
  const [dueDate, setDueDate] = useState('');
  const [dueError, setDueError] = useState('');
  const [dialog, setDialog] = useState<'reject' | 'cancel' | null>(null);
  const [reason, setReason] = useState('');
  const [reasonError, setReasonError] = useState('');

  useEffect(() => {
    let active = true;
    setLoad({ kind: 'loading' });
    renewalsApi.get(code)
      .then((proposal) => active && setLoad({ kind: 'ok', proposal }))
      .catch((error) => active && setLoad({ kind: error instanceof ApiError && error.status === 404 ? 'not-found' : 'error' }));
    return () => { active = false; };
  }, [code, retry]);

  const contractCode = load.kind === 'ok' ? load.proposal.contractCode : '';
  const breadcrumb = (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <Link to={ROUTES.contracts}>Hợp đồng</Link><span className="breadcrumb__separator">/</span>
      {contractCode && <><Link to={ROUTES.contractDetail(contractCode)}>{contractCode}</Link><span className="breadcrumb__separator">/</span></>}
      <span className="breadcrumb__current" aria-current="page">{code}</span>
    </nav>
  );
  if (load.kind === 'loading') return <>{breadcrumb}<p className="contract-loading" role="status">Đang tải đề xuất…</p></>;
  if (load.kind === 'not-found') return <>{breadcrumb}<Alert tone="warning" title="Không tìm thấy đề xuất">Đề xuất không tồn tại hoặc bạn không có quyền xem.</Alert></>;
  if (load.kind === 'error')
    return <>{breadcrumb}<Alert tone="danger" title="Không tải được đề xuất" action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>Hãy thử lại.</Alert></>;

  const p = load.proposal;
  const badge = PROPOSAL_STATUS_BADGE[p.status];

  async function run(task: () => Promise<RenewalProposal>, done: Notice) {
    setBusy(true);
    setNotice(null);
    try {
      setLoad({ kind: 'ok', proposal: await task() });
      setNotice(done);
      setDialog(null);
      setComment('');
    } catch (error) {
      setNotice(failureOf(error));
      if (error instanceof ApiError && error.code === 'VALIDATION') {
        const fields = (error.details.fieldErrors ?? {}) as Record<string, string>;
        setCommentError(fields.comment ?? '');
        setDueError(fields.paymentDueDate ?? '');
        setReasonError(fields.reason ?? '');
        setNotice({ tone: 'danger', title: 'Thông tin chưa hợp lệ', body: Object.values(fields).join(' ') });
      }
    } finally {
      setBusy(false);
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  function decide(decision: RenewalDecision) {
    const text = (decision === 'reject' ? reason : comment).trim();
    if (decision === 'reject' && !text) { setReasonError('Nhập lý do không chấp thuận.'); return; }
    if (decision !== 'approve' && decision !== 'reject' && !text) { setCommentError('Nhập ý kiến.'); return; }
    if (decision === 'approve' && p.overdueDebt && !text) { setCommentError('Nhập ý kiến khi khách hàng có công nợ quá hạn.'); return; }
    if (decision === 'require-payment' && (!dueDate || dueDate < todayIso())) { setDueError('Chọn hạn thanh toán từ hôm nay trở đi.'); return; }
    void run(() => renewalsApi.decide(p.code, p.version, decision, text, decision === 'require-payment' ? dueDate : null), DECIDED[decision]!);
  }

  const arrivalNotice: Notice | null = arrival?.saved === 'submitted' && p.status === 'PendingDecision'
    ? { tone: 'success', title: 'Đã gửi đề xuất cho Trưởng phòng Kinh doanh', body: `Trưởng phòng đã nhận thông báo. Hợp đồng gốc giữ nguyên ngày kết thúc ${formatDate(p.currentEnd)}.` }
    : arrival?.saved === 'draft' && p.status === 'Draft'
      ? { tone: 'success', title: 'Đã lưu nháp', body: 'Trưởng phòng chưa nhận thông báo. Bạn có thể sửa, gửi hoặc hủy nháp sau.' }
      : null;
  const shown = notice ?? arrivalNotice;

  return (
    <>
      {breadcrumb}
      <div className="page-header">
        <div className="page-header__title contract-detail-title">
          <div><h1>Đề xuất gia hạn {p.code}</h1><StatusBadge label={badge.label} tone={badge.tone} /></div>
          <p>{p.contractCode} · {p.customerName} · Người phụ trách: {p.ownerName}</p>
        </div>
        <div className="page-header__actions">
          {!p.actions.decide && <ButtonLink to={ROUTES.contractDetail(p.contractCode)} variant="secondary">Về hợp đồng</ButtonLink>}
          {p.actions.cancel && <Button variant="danger-outline" disabled={busy} onClick={() => { setReason(''); setReasonError(''); setDialog('cancel'); }}>Hủy đề xuất</Button>}
          {p.actions.edit && <ButtonLink to={ROUTES.renewalEdit(p.code)}>{p.status === 'AwaitingPayment' ? 'Ghi nhận thanh toán và gửi lại' : 'Sửa và gửi'}</ButtonLink>}
          {p.actions.createAppendix && (
            <Button disabled={busy} onClick={() => navigate(ROUTES.appendixCreate(p.contractCode), {
              state: { renewal: { code: p.code, version: p.version, newEndDate: p.newEndDate, adjustPrice: p.adjustPrice, adjustTerms: p.adjustTerms, note: p.adjustmentNote } },
            })}>Lập phụ lục gia hạn</Button>
          )}
        </div>
      </div>

      {shown && <Alert tone={shown.tone} title={shown.title} action={shown.tone === 'warning' && notice ? <button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button> : undefined}>{shown.body}</Alert>}
      {!notice && p.status === 'Approved' && p.actions.createAppendix && (
        <Alert tone="success" title="Trưởng phòng đã chấp thuận gia hạn">Tình trạng gia hạn: Được chấp thuận, chưa có phụ lục gia hạn. Lập phụ lục để hoàn tất.</Alert>
      )}
      {!notice && p.status === 'Approved' && p.appendixCode && (
        <Alert tone="info" title={`Đã lập phụ lục gia hạn ${p.appendixCode}`} action={<Link className="alert__link" to={ROUTES.appendixDetail(p.appendixCode)}>Mở phụ lục</Link>}>
          Ngày kết thúc hợp đồng chỉ cập nhật khi phụ lục ký xong và Có hiệu lực.
        </Alert>
      )}
      {!notice && p.status === 'AwaitingPayment' && (
        <Alert tone="warning" title="Chờ khách hàng thanh toán">Hạn thanh toán {p.paymentDueDate ? formatDate(p.paymentDueDate) : '—'}. {p.decisionComment}</Alert>
      )}
      {!notice && p.status === 'Draft' && p.decisionComment && (
        <Alert tone="warning" title="Trưởng phòng yêu cầu bổ sung">{p.decisionComment}</Alert>
      )}
      {!notice && ['Rejected', 'Cancelled', 'Closed'].includes(p.status) && (
        <Alert tone="info" title={`Đề xuất ${badge.label.toLowerCase()}`}>{p.status === 'Rejected' ? p.decisionComment : p.closeReason}</Alert>
      )}
      {p.actions.decide && p.overdueDebt && (
        <Alert tone="warning" title="Khách hàng có công nợ quá hạn">{p.debtNote || 'Theo xác nhận của Phòng Kế toán.'}</Alert>
      )}

      <div className="contract-layout contract-detail-layout renewal-detail">
        <div className="contract-detail-main">
          <section className="contract-card contract-section">
            <h2 className="renewal-card__title">Nội dung đề xuất</h2>
            <dl className="contract-summary">
              <div><dt>Hiệu lực hiện hành</dt><dd>{formatDate(p.startDate)} – {formatDate(p.currentEnd)}</dd></div>
              <div><dt>Ngày kết thúc mới dự kiến</dt><dd>{formatDate(p.newEndDate)}</dd></div>
              <div><dt>Điều chỉnh kèm theo</dt><dd>{adjustmentSummary(p)}</dd></div>
              <div><dt>Trao đổi với khách hàng</dt><dd>{formatDate(p.discussedOn)} · {p.contactName} · {p.discussionNote}</dd></div>
              <div><dt>Công nợ</dt><dd><StatusBadge label={p.overdueDebt ? 'Có công nợ quá hạn' : 'Không có công nợ quá hạn'} tone={p.overdueDebt ? 'danger' : 'success'} /></dd></div>
              <div><dt>Gửi lúc</dt><dd>{p.submittedAt ? formatDateTime(p.submittedAt) : 'Chưa gửi'}</dd></div>
            </dl>
          </section>
          <ContractPerformance code={p.contractCode} />
        </div>
        <aside className="contract-layout__side">
          {p.actions.decide && (
            <section className="side-card renewal-decision">
              <h2 className="side-card__title">Quyết định của Trưởng phòng</h2>
              {p.overdueDebt && (
                <div className="renewal-choices" role="radiogroup" aria-label="Quyết định">
                  {([['approve', 'Tiếp tục gia hạn'], ['require-payment', 'Yêu cầu thanh toán trước'], ['reject', 'Không gia hạn']] as const).map(([value, label]) => (
                    <label key={value}><input type="radio" name="decision" checked={choice === value} onChange={() => setChoice(value)} />{label}</label>
                  ))}
                </div>
              )}
              {p.overdueDebt && choice === 'require-payment' && (
                <InputField label="Hạn thanh toán" required type="date" min={todayIso()} value={dueDate} error={dueError}
                  onChange={(e) => { setDueDate(e.target.value); setDueError(''); }} />
              )}
              <TextAreaField label="Ý kiến" required={p.overdueDebt} rows={4} maxLength={4000} value={p.overdueDebt && choice === 'reject' ? reason : comment}
                error={p.overdueDebt && choice === 'reject' ? reasonError : commentError} hint={p.overdueDebt ? undefined : 'Không bắt buộc khi chấp thuận'}
                onChange={(e) => {
                  if (p.overdueDebt && choice === 'reject') { setReason(e.target.value); setReasonError(''); }
                  else { setComment(e.target.value); setCommentError(''); }
                }} />
            </section>
          )}
          {p.files.length > 0 && (
            <section className="side-card">
              <h2 className="side-card__title">Tài liệu đính kèm</h2>
              {p.files.map((f) => (
                <div key={f.id} className="renewal-file">
                  <button type="button" className="contract-link" onClick={() => void renewalsApi.download(p.code, f.id, f.name)}>{f.name}</button>
                </div>
              ))}
            </section>
          )}
          <section className="side-card">
            <h2 className="side-card__title">Lịch sử đề xuất</h2>
            <ul className="renewal-history">
              {p.history.map((h, i) => (
                <li key={i}>
                  <strong>{RENEWAL_HISTORY_LABELS[h.action] ?? h.action}</strong>
                  <span>{h.actorName ?? 'Hệ thống'} · {formatDateTime(h.at)}{h.note ? ` · “${h.note}”` : ''}</span>
                </li>
              ))}
            </ul>
          </section>
        </aside>
      </div>

      {p.actions.decide && (
        <div className="renewal-actions-bar">
          {p.overdueDebt ? (
            <>
              <ButtonLink to={ROUTES.contractDetail(p.contractCode)} variant="secondary">Hủy</ButtonLink>
              <Button disabled={busy} onClick={() => decide(choice)}>{busy ? 'Đang lưu…' : 'Ghi nhận quyết định'}</Button>
            </>
          ) : (
            <>
              <Button variant="secondary" disabled={busy} onClick={() => decide('return')}>Yêu cầu bổ sung</Button>
              <Button variant="danger-outline" disabled={busy} onClick={() => { setReason(''); setReasonError(''); setDialog('reject'); }}>Không chấp thuận</Button>
              <Button disabled={busy} onClick={() => decide('approve')}>{busy ? 'Đang lưu…' : 'Chấp thuận gia hạn'}</Button>
            </>
          )}
        </div>
      )}

      {dialog && (
        <Dialog
          title={dialog === 'reject' ? 'Không chấp thuận gia hạn?' : 'Hủy đề xuất gia hạn?'}
          description={dialog === 'reject'
            ? `${p.code} · ${p.contractCode} · Hợp đồng sẽ được ghi nhận Không gia hạn và hết hiệu lực sau ${formatDate(p.currentEnd)}.`
            : `${p.code} · Tình trạng gia hạn của ${p.contractCode} trở về Chưa có đề xuất.`}
          tone="danger"
          width={560}
          hideCloseButton
          onClose={busy ? () => undefined : () => setDialog(null)}
          actions={<>
            <Button variant="secondary" disabled={busy} onClick={() => setDialog(null)}>Hủy</Button>
            <Button variant="danger" disabled={busy} onClick={() => {
              if (dialog === 'reject') { decide('reject'); return; }
              if (!reason.trim()) { setReasonError('Nhập lý do hủy đề xuất.'); return; }
              void run(() => renewalsApi.cancel(p.code, p.version, reason.trim()), { tone: 'success', title: 'Đã hủy đề xuất', body: 'Tình trạng gia hạn trở về Chưa có đề xuất.' });
            }}>{dialog === 'reject' ? 'Không chấp thuận' : 'Hủy đề xuất'}</Button>
          </>}
        >
          <TextAreaField label={dialog === 'reject' ? 'Lý do không chấp thuận' : 'Lý do hủy'} required rows={3} maxLength={4000} value={reason} error={reasonError}
            onChange={(e) => { setReason(e.target.value); setReasonError(''); }} />
        </Dialog>
      )}
    </>
  );
}
