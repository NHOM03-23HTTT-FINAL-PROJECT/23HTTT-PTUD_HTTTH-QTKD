import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { focusFirstError, leftField } from '@/hooks/useTouched';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import '@/features/customers/pages/CustomerPages.css';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import {
  PAYMENT_STATUS_LABEL, PAYMENT_STATUS_TONE, paymentCancellationApi, type CancellationRequestItem, type PaymentStatementDetail,
  type PaymentStatementItem,
} from '../api/paymentCancellationApi';
import './PaymentCancellation.css';

const MAX_TEXT = 2000;
const REQUEST_STATUS: Record<CancellationRequestItem['status'], { label: string; tone: 'warning' | 'success' | 'danger' }> = {
  Pending: { label: 'Chờ Ban Giám đốc', tone: 'warning' },
  Approved: { label: 'Đồng ý hủy', tone: 'success' },
  Rejected: { label: 'Không đồng ý', tone: 'danger' },
};
const ERRORS: Record<string, string> = {
  STATE_CHANGED: 'Trạng thái bảng thanh toán vừa thay đổi. Vui lòng tải lại và thử lại.',
  STEP_DONE: 'Đề nghị này đã được xử lý.',
  CANCELLATION_PENDING: 'Bảng đã có đề nghị hủy đang chờ duyệt.',
  REVISION_PENDING: 'Bảng đang có yêu cầu chỉnh sửa chờ duyệt, chưa thể đề nghị hủy.',
  STATEMENT_NOT_CANCELLABLE: 'Bảng đã phát hành, bị từ chối hoặc đã hủy nên không thể hủy.',
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
};
const STEP_STATUS = { Pending: 'Chờ xử lý', Reviewing: 'Đang xem xét' } as const;
const SIGNING_STATUS = { Signing: 'Đang ký', PendingSend: 'Chờ gửi ký' } as const;

type Action = 'request' | 'approve' | 'reject';
type State = { kind: 'loading' } | { kind: 'ok'; data: PaymentStatementDetail } | { kind: 'error'; message: string };
type ApiError = { status?: number; code?: string; detail?: { message?: string } };

const errorText = (error: unknown) => {
  const e = error as ApiError;
  return e?.detail?.message ?? (e?.code && ERRORS[e.code]) ?? 'Không thực hiện được. Vui lòng thử lại.';
};

/** Chi tiết bảng thanh toán: Kế toán gửi đề nghị hủy, Ban Giám đốc xem xét và quyết định đề nghị. */
export function PaymentCancellationDetailPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const { can } = useAuth();
  const { showToast } = useToast();
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [action, setAction] = useState<Action | null>(null);
  const [conflict, setConflict] = useState('');

  const load = useCallback((signal?: AbortSignal) => {
    paymentCancellationApi.get(id, signal)
      .then((data) => setState({ kind: 'ok', data }))
      .catch((error) => {
        if (signal?.aborted) return;
        setState({ kind: 'error', message: (error as ApiError)?.status === 404 ? 'Không tìm thấy bảng thanh toán.' : errorText(error) });
      });
  }, [id]);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    load(controller.signal);
    return () => controller.abort();
  }, [load]);

  const listPath = can('payments.cancel') ? ROUTES.paymentCancellations : ROUTES.paymentCancellationRequests;
  const crumbs = (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <Link to={listPath}>{can('payments.cancel') ? 'Đề nghị hủy bảng thanh toán' : 'Đề nghị hủy chờ duyệt'}</Link>
      <span className="breadcrumb__current" aria-current="page">{state.kind === 'ok' ? state.data.statement.code : 'Chi tiết'}</span>
    </nav>
  );
  if (state.kind === 'loading') return <>{crumbs}<p role="status">Đang tải bảng thanh toán…</p></>;
  if (state.kind === 'error') return (
    <>
      {crumbs}
      <Alert tone="danger" title="Không mở được bảng thanh toán">
        {state.message} <Button variant="secondary" onClick={() => { setState({ kind: 'loading' }); load(); }}>Thử lại</Button>
      </Alert>
    </>
  );

  const { statement: s, requests, runningStep, runningSigning, sentToCustomerAt, canRequestCancellation, canDecide } = state.data;
  const pending = requests.find((r) => r.status === 'Pending');

  const finish = (done: Action) => {
    setAction(null);
    setConflict('');
    if (done === 'request') {
      showToast({ title: 'Đã gửi đề nghị hủy', description: `Bảng thanh toán ${s.code} chờ Ban Giám đốc quyết định.` });
      load();
      return;
    }
    showToast(done === 'approve'
      ? { title: 'Đã đồng ý hủy', description: `Bảng thanh toán ${s.code} đã chuyển sang Đã hủy.` }
      : { title: 'Đã không đồng ý hủy', description: `Bảng thanh toán ${s.code} tiếp tục quy trình hiện tại.` });
    navigate(ROUTES.paymentCancellationRequests);
  };
  const onConflict = (message: string) => { setAction(null); setConflict(message); load(); };

  return (
    <>
      {crumbs}
      <div className="page-header">
        <div className="page-header__title">
          <h1>Bảng thanh toán {s.code}</h1>
          <p>{s.customerName}</p>
        </div>
        <div className="page-header__actions">
          {canRequestCancellation && <Button variant="danger" onClick={() => setAction('request')}>Đề nghị hủy</Button>}
          {canDecide && <>
            <Button variant="secondary" onClick={() => setAction('reject')}>Không đồng ý</Button>
            <Button variant="danger" onClick={() => setAction('approve')}>Đồng ý hủy</Button>
          </>}
        </div>
      </div>
      {conflict && <Alert tone="warning" title="Dữ liệu đã thay đổi">{conflict} Trang đã được tải lại.</Alert>}
      {s.status === 'Cancelled' && <Alert tone="info" title="Bảng đã hủy">Bảng được lưu lại cùng số liệu, lịch sử và lý do hủy.</Alert>}
      {pending && (
        <Alert tone="warning" title="Đề nghị hủy đang chờ Ban Giám đốc quyết định">
          Gửi lúc {formatDateTime(pending.requestedAt)} bởi {pending.requestedBy}. Bảng tạm dừng duyệt, ký và phát hành cho đến khi có quyết định.
        </Alert>
      )}
      <section className="price-card">
        <h2>Thông tin bảng</h2>
        <dl className="price-meta payment-cancel__facts">
          <div><dt>Hợp đồng</dt><dd>{s.contractCode}</dd></div>
          <div><dt>Kỳ tính phí</dt><dd>{s.billingPeriod}</dd></div>
          <div><dt>Tổng tiền</dt><dd>{formatMoney(s.totalAmount)}</dd></div>
          <div><dt>Ngày lập</dt><dd>{formatDate(s.createdAt)}</dd></div>
          <div><dt>Trạng thái</dt><dd><StatusBadge label={PAYMENT_STATUS_LABEL[s.status] ?? s.status} tone={PAYMENT_STATUS_TONE[s.status] ?? 'neutral'} /></dd></div>
          <div><dt>Số liệu đã gửi khách hàng</dt><dd>{sentToCustomerAt ? `Đã gửi lúc ${formatDateTime(sentToCustomerAt)}` : 'Chưa gửi'}</dd></div>
          <div><dt>Bước duyệt đang chạy</dt><dd>{runningStep
            ? `${runningStep.stepName} · ${runningStep.assignee ?? 'Chờ phân công'} · ${STEP_STATUS[runningStep.status]}`
            : 'Không có'}</dd></div>
          <div><dt>Phiên ký đang chạy</dt><dd>{runningSigning
            ? `${SIGNING_STATUS[runningSigning.status]} · gửi lúc ${formatDateTime(runningSigning.sentAt)} · ${runningSigning.companySignedAt
              ? 'công ty đã ký' : 'công ty chưa ký'}, chờ ${runningSigning.customerSignerName}`
            : 'Không có'}</dd></div>
        </dl>
      </section>
      <section className="price-card">
        <h2>Đề nghị hủy</h2>
        {requests.length === 0 ? <p className="price-empty">Chưa có đề nghị hủy.</p> : (
          <ol className="history-timeline">
            {requests.map((r, index) => (
              <li key={r.id} className={`history-timeline__item${index === 0 ? ' history-timeline__item--latest' : ''}`}>
                <span className="history-timeline__title"><StatusBadge label={REQUEST_STATUS[r.status].label} tone={REQUEST_STATUS[r.status].tone} /></span>
                <span className="history-timeline__meta">{r.requestedBy} đề nghị · {formatDateTime(r.requestedAt)}</span>
                <div className="history-timeline__detail">
                  <p>Lý do: {r.reason}</p>
                  {r.decidedAt && <p>{r.decidedBy} quyết định lúc {formatDateTime(r.decidedAt)}. Ý kiến: {r.comment}</p>}
                </div>
              </li>
            ))}
          </ol>
        )}
      </section>
      {action && (
        <ReasonDialog action={action} statement={s} sentToCustomer={sentToCustomerAt !== null} requestId={pending?.id ?? ''}
          onClose={() => setAction(null)} onDone={() => finish(action)} onConflict={onConflict} />
      )}
    </>
  );
}

const DIALOG: Record<Action, { title: string; label: string; button: string; tone: 'warning' | 'danger' | 'info' }> = {
  request: { title: 'Đề nghị hủy bảng thanh toán', label: 'Lý do hủy', button: 'Gửi đề nghị', tone: 'warning' },
  approve: { title: 'Đồng ý hủy bảng thanh toán', label: 'Ý kiến', button: 'Đồng ý hủy', tone: 'danger' },
  reject: { title: 'Không đồng ý hủy bảng thanh toán', label: 'Ý kiến', button: 'Không đồng ý', tone: 'info' },
};

function ReasonDialog({ action, statement: s, sentToCustomer, requestId, onClose, onDone, onConflict }: {
  action: Action; statement: PaymentStatementItem; sentToCustomer: boolean; requestId: string;
  onClose: () => void; onDone: () => void; onConflict: (message: string) => void;
}) {
  const config = DIALOG[action];
  const required = `Vui lòng nhập ${config.label.toLowerCase()}.`;
  const [text, setText] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    const value = text.trim();
    if (!value) { setError(required); focusFirstError(); return; }
    setBusy(true); setError('');
    try {
      if (action === 'request') await paymentCancellationApi.requestCancellation(s.id, value);
      else await paymentCancellationApi.decide(s.id, requestId, action === 'approve', value);
      onDone();
    }
    catch (e) {
      if (action !== 'request' && (e as ApiError)?.status === 409) onConflict(errorText(e));
      else setError(errorText(e));
    }
    finally { setBusy(false); }
  };
  const warning = action === 'request'
    ? 'Bảng sẽ tạm dừng duyệt, ký và phát hành cho đến khi Ban Giám đốc quyết định. Nếu được đồng ý, bảng chuyển sang Đã hủy và vẫn được lưu để truy vết.'
    : action === 'approve'
      ? `Bảng sẽ chuyển sang Đã hủy; lượt duyệt và phiên ký đang chạy (nếu có) sẽ kết thúc.${sentToCustomer ? ' Số liệu đã gửi khách hàng, cần báo khách hàng về việc hủy.' : ''}`
      : 'Đề nghị bị từ chối, bảng tiếp tục quy trình hiện tại.';
  return (
    <Dialog title={config.title} tone={config.tone} icon="alert" width={560} initialFocus="first" onClose={onClose}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Đóng</Button>
        <Button variant={action === 'reject' ? 'primary' : 'danger'} onClick={submit} disabled={busy}>{busy ? 'Đang gửi…' : config.button}</Button>
      </>}>
      <dl className="price-meta payment-dialog__facts">
        <div><dt>Bảng thanh toán</dt><dd>{s.code}</dd></div>
        <div><dt>Khách hàng</dt><dd>{s.customerName}</dd></div>
        <div><dt>Kỳ tính phí</dt><dd>{s.billingPeriod}</dd></div>
        <div><dt>Trạng thái</dt><dd>{PAYMENT_STATUS_LABEL[s.status] ?? s.status}</dd></div>
      </dl>
      <Alert tone="warning" title="Lưu ý">{warning}</Alert>
      <TextAreaField label={config.label} required rows={4} maxLength={MAX_TEXT} value={text}
        error={error || undefined} hint={`${text.length}/${MAX_TEXT} ký tự`} onChange={(e) => { setText(e.target.value); setError(''); }}
        onBlur={(e) => { if (leftField(e) && !text.trim()) setError(required); }} />
    </Dialog>
  );
}
