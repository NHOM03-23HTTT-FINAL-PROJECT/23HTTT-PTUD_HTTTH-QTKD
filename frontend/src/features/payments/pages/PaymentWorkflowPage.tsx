import { useEffect, useState } from 'react';
import { Link, Navigate, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { PaymentAlert as Alert } from '@/features/payments/components/PaymentFeedback';
import { Dialog } from '@/components/feedback/Dialog';
import { usePaymentToast as useToast } from '@/features/payments/components/PaymentFeedback';
import type { IconName } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentWorkflowApi, type PaymentRound, type PaymentSession, type WorkflowPayment } from '../api/paymentWorkflowApi';
import { PaymentFacts, PaymentStatusBadge, PaymentSummary, PaymentTotals } from '../components/PaymentParts';
import { PaymentAssignmentDialog, PaymentSendSigningDialog } from '../components/PaymentWorkflowActions';
import { ActivityTimeline, DetailLayout, RequestState, WorkflowCard, WorkflowHeader, WorkflowTable } from '@/components/workflow/WorkflowUi';
import { workflowError } from '@/features/payments/utils/paymentWorkflowError';
import { formatMoney, formatQuantity, PAYMENT_STATUS } from '../utils/paymentFormat';

const outcomes: Record<string, string> = {
  Running: 'Đang duyệt', Completed: 'Hoàn tất', Rejected: 'Bị từ chối', Withdrawn: 'Đã rút',
  RevisionRequested: 'Yêu cầu chỉnh sửa', NotStarted: 'Chưa bắt đầu', Pending: 'Đang chờ',
  Reviewing: 'Đang duyệt', Skipped: 'Bỏ qua', Signing: 'Đang ký', Succeeded: 'Ký hoàn tất',
  Declined: 'Khách hàng từ chối ký', Cancelled: 'Đã hủy', Failed: 'Thất bại', PendingSend: 'Chờ gửi',
  Blocked: 'Chưa gửi', Sent: 'Đã gửi', Approve: 'Đồng ý', Approved: 'Đã chấp thuận',
  Reject: 'Từ chối', RequestRevision: 'Yêu cầu chỉnh sửa', Revision: 'Chỉnh sửa',
  Cancellation: 'Hủy bảng', Withdrawal: 'Rút hồ sơ', WaitingCompany: 'Chờ Giám đốc ký',
  WaitingCustomer: 'Chờ khách hàng ký', Agreed: 'Đồng ý', Disagreed: 'Không đồng ý',
};
const events: Record<string, string> = {
  PAYMENT_APPROVER_ASSIGNED: 'Phân công người duyệt', PAYMENT_SIGNING_STARTED: 'Gửi ký',
  PAYMENT_COMPANY_SIGNED: 'Giám đốc đã ký', PAYMENT_INVITATION_SENT: 'Đã gửi lời mời ký',
  PAYMENT_INVITATION_FAILED: 'Gửi lời mời thất bại', PAYMENT_INVITATION_RETRIED: 'Gửi lại lời mời',
  PAYMENT_SIGNING_COMPLETED: 'Hoàn tất ký', PAYMENT_SIGNING_ENDED: 'Kết thúc phiên ký',
};
const eventIcons: Record<string, IconName> = {
  PAYMENT_APPROVER_ASSIGNED: 'user', PAYMENT_SIGNING_STARTED: 'arrow-right', PAYMENT_COMPANY_SIGNED: 'check',
  PAYMENT_INVITATION_FAILED: 'x-circle', PAYMENT_SIGNING_COMPLETED: 'check', PAYMENT_SIGNING_ENDED: 'file',
};
const label = (value?: string | null) => value ? outcomes[value] ?? value : '—';
const date = (value?: string | null) => value ? formatDateTime(value) : '—';
const state = (value?: string | null) => value ? PAYMENT_STATUS[value as keyof typeof PAYMENT_STATUS]?.label ?? label(value) : '—';

const lines: Column<WorkflowPayment['lines'][number]>[] = [
  { key: 'service', header: 'Dịch vụ', render: (line) => <span className="sprint-cell">{line.service}<span className="sprint-subline">{line.area}</span></span> },
  { key: 'quantity', header: 'Sản lượng', align: 'end', render: (line) => `${formatQuantity(line.quantity)} ${line.unit}` },
  { key: 'price', header: 'Đơn giá (₫)', align: 'end', render: (line) => line.unitPrice === null ? '—' : formatMoney(line.unitPrice) },
  { key: 'tax', header: 'Thuế suất', align: 'end', render: (line) => line.taxRate === null ? '—' : `${formatQuantity(line.taxRate)}%` },
  { key: 'amount', header: 'Thành tiền (₫)', align: 'end', render: (line) => formatMoney(line.amount) },
];

export function PaymentWorkflowPage() {
  const id = useParams().id ?? '';
  const [params] = useSearchParams();
  const { can } = useAuth();
  const request = useOutputRequest((signal) => paymentWorkflowApi.detail(id, signal), id);
  useEffect(() => {
    const refreshOnReturn = () => {
      if (document.visibilityState === 'visible' && !request.pending) request.retry();
    };
    window.addEventListener('focus', refreshOnReturn);
    document.addEventListener('visibilitychange', refreshOnReturn);
    return () => {
      window.removeEventListener('focus', refreshOnReturn);
      document.removeEventListener('visibilitychange', refreshOnReturn);
    };
  }, [request.pending, request.retry]);
  const header = request.result?.header;
  const target = params.get('mo');
  if (header && (target === 'record' || target === 'reconcile')) {
    return <Navigate replace to={target === 'reconcile' && can('payments.reconcile')
      ? ROUTES.paymentReconcile(header.code) : ROUTES.paymentDetail(header.code)} />;
  }
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.paymentLookup} section="Bảng thanh toán" current="Chi tiết" title={header?.code ?? 'Chi tiết bảng thanh toán'}
      badges={header && <PaymentStatusBadge status={header.status} />}
      actions={<><Button variant="secondary" onClick={request.retry} disabled={request.pending}>Tải lại</Button>
        <ButtonLink variant="secondary" to={ROUTES.paymentLookup}>Về tra cứu</ButtonLink></>} />
    <RequestState {...request} />
    {request.result && <PaymentWorkflow key={id} data={request.result} reload={request.retry} />}
  </div>;
}

function PaymentWorkflow({ data, reload }: { data: WorkflowPayment; reload: () => void }) {
  const { user, can } = useAuth();
  const { showToast } = useToast();
  const [dialog, setDialog] = useState<'assign' | 'send' | null>(null);
  const [round, setRound] = useState<PaymentRound | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { header } = data;
  const session = data.signing.find((run) => run.status === 'Signing') ?? data.signing[0];
  const active = header.status === 'Signing' && session?.status === 'Signing';
  const paused = header.hasPendingRequest;
  const role = user?.primaryRole.code;
  const accountingCreator = can('payments.view') &&
    (role === 'NV_KTOAN' || role === 'TP_KTOAN') && user?.id === header.createdById;
  const companySign = active && !paused && !session.companySignedAt && session.companySignerId === user?.id;
  const retryInvitation = active && !paused && accountingCreator &&
    (session.invitationStatus === 'Failed' || session.invitationStatus === 'Sent');
  const reloadAfter = () => { setDialog(null); reload(); };

  async function openSigning(sessionId: string) {
    if (busy) return;
    setBusy(true);
    setError('');
    try {
      const { url } = await paymentWorkflowApi.companyLink(header.id, sessionId);
      window.location.assign(url);
    } catch (failure) {
      setError(workflowError(failure));
    } finally {
      setBusy(false);
    }
  }

  async function act(action: () => Promise<unknown>, message: string) {
    if (busy) return;
    setBusy(true);
    setError('');
    try {
      await action();
      showToast({ title: message });
      reloadAfter();
    } catch (failure) {
      setError(workflowError(failure));
    } finally {
      setBusy(false);
    }
  }

  const approvedAt = data.rounds.find((entry) => entry.result === 'Completed')?.endedAt;
  const signedAt = data.signing.find((entry) => entry.status === 'Succeeded')?.resultAt;
  const statusAt = (status: string) => data.history.filter((event) => event.after === status).map((event) => event.at).sort().at(-1);
  const times = [data.reconciliation.map((item) => item.completedAt).filter(Boolean).sort().at(-1) ?? statusAt('Reconciled'),
    approvedAt ?? statusAt('Approved'), signedAt ?? statusAt('Signed'), statusAt('Issued')];
  const contract = can('contracts.view')
    ? <Link className="sprint-link" to={ROUTES.contractDetail(header.contractCode)}>{header.contractCode}</Link> : header.contractCode;
  const customer = can('customers.view')
    ? <Link className="sprint-link" to={ROUTES.customerDetail(header.customerCode)}>{header.customerName} · {header.customerCode}</Link>
    : `${header.customerName} · ${header.customerCode}`;

  return <>
    {paused && <Alert tone="warning" title="Bảng thanh toán có cảnh báo">Kiểm tra đề nghị liên quan và dữ liệu nguồn trước khi tiếp tục ký.</Alert>}
    {error && !dialog && <Alert tone="danger" title="Chưa hoàn tất thao tác">{error}</Alert>}
    <PaymentSummary total={header.total} period={formatPeriod(header.billingPeriod)} contract={contract} status={header.status} times={times} />
    <DetailLayout
      main={<>
        <WorkflowCard title="Thông tin khách hàng & nguồn dữ liệu">
          <PaymentFacts columns={2} values={[[ 'Khách hàng', customer ], [ 'Mã số thuế', data.taxCode ],
            [ 'Đại diện khách hàng', data.representative ], [ 'Địa chỉ', data.address ]]} />
          <hr className="detail-divider" />
          <PaymentFacts columns={2} values={[
            [ 'Bảng giá áp dụng', can('prices.view') ? <Link className="sprint-link" to={ROUTES.priceListHistory(data.priceList)}>{data.priceList} · v{data.priceVersion}</Link> : data.priceList ],
            [ 'Phiên bản sản lượng', data.volumeRevision ]]} />
        </WorkflowCard>
        <WorkflowCard title="Chi tiết thanh toán" aside={<span className="sprint-muted">{data.lines.length} dòng dịch vụ · VND</span>}>
          <WorkflowTable label="Dòng dịch vụ" columns={lines} rows={data.lines} rowKey={(line) => line.id} emptyText="Chưa có dòng dịch vụ." />
          <PaymentTotals subtotal={data.subtotal} tax={data.taxAmount} total={header.total} />
        </WorkflowCard>
      </>}
      side={<>
        <WorkflowCard title="Phê duyệt & ký kết"
          aside={data.canAssign ? <Button variant="secondary" onClick={() => setDialog('assign')}>Phân công</Button>
            : header.status === 'Approved' && accountingCreator && !paused && session?.status !== 'Declined'
              ? <Button onClick={() => setDialog('send')}>Gửi ký</Button> : undefined}>
          {header.progress && <div className="sprint-entry">
            <strong>{header.progress.step}</strong>
            <p>{header.progress.assignee ?? (header.progress.assigningDepartment === 'KTOAN' ? 'Chờ Phòng Kế toán phân công' : 'Chờ Ban Giám đốc phân công')}</p>
            <span className="sprint-subline">Chờ từ {date(header.progress.waitingSince)}</span>
          </div>}
          {data.rounds.length === 0 && <p className="sprint-muted">Bảng thanh toán chưa có lượt phê duyệt.</p>}
          {data.rounds.map((entry) => <button className="sprint-entry sprint-entry__head sprint-link" type="button" key={entry.id} onClick={() => setRound(entry)}>
            <span>Lượt {entry.number} · {label(entry.result)}</span><span>{date(entry.submittedAt)}</span>
          </button>)}
          <hr className="detail-divider" />
          {session ? <SigningSummary session={session} /> : <p className="sprint-muted">Chưa có phiên ký.</p>}
          {data.canAssign && header.status === 'Approved' && accountingCreator && !paused && session?.status !== 'Declined' &&
            <div className="sprint-actions"><Button onClick={() => setDialog('send')}>Gửi ký</Button></div>}
          {(companySign || retryInvitation) && session && <div className="sprint-actions">
            {companySign && <Button disabled={busy} onClick={() => void openSigning(session.id)}>Ký đại diện công ty</Button>}
            {retryInvitation && <Button variant="secondary" disabled={busy}
              onClick={() => void act(() => paymentWorkflowApi.retryInvitation(header.id, session.id), 'Đã đưa lời mời vào hàng đợi gửi lại')}>Gửi lại lời mời</Button>}
          </div>}
          {data.signing.filter((entry) => entry.id !== session?.id).map((entry) => <details className="sprint-entry" key={entry.id}>
            <summary>{label(entry.status)} · {date(entry.sentAt)}</summary><SigningSummary session={entry} />
          </details>)}
          {data.files.map((file) => <Button variant="secondary" key={file.id} disabled={busy}
            onClick={() => { setError(''); void paymentWorkflowApi.download(header.id, file).catch((failure) => setError(workflowError(failure))); }}>Tải {file.name}</Button>)}
        </WorkflowCard>

        {data.reconciliation.length > 0 && <WorkflowCard title="Kết quả đối soát">
          {data.reconciliation.map((item, index) => <PaymentFacts columns={2} key={index} values={[[ 'Xác nhận sản lượng', date(item.volumeConfirmedAt) ],
            [ 'Kiểm tra đơn giá', date(item.priceConfirmedAt) ], [ 'Gửi khách hàng', date(item.sentToCustomerAt) ],
            [ 'Phản hồi khách hàng', label(item.customerResult) ], [ 'Hoàn tất', date(item.completedAt) ],
            [ 'Ghi chú', [item.discrepancyNote, item.priceMismatchNote, item.customerFeedback].filter(Boolean).join(' · ') || '—' ]]} />)}
        </WorkflowCard>}

        {(data.requests.length > 0 || data.related.length > 0) && <WorkflowCard title="Hồ sơ liên quan">
          {data.requests.map((item) => <details key={item.id} className="sprint-entry">
            <summary>{label(item.type)} · {label(item.status)}</summary>
            <span className="sprint-subline">{item.requestedBy} · {date(item.requestedAt)}</span>
            {item.reason && <p>{item.reason}</p>}
            {item.decidedAt && <p>{item.decidedBy} · {date(item.decidedAt)}{item.approverComment && ` · ${item.approverComment}`}</p>}
          </details>)}
          {data.related.map((item) => <div key={item.id} className="sprint-entry sprint-entry__head">
            <Link className="sprint-link" to={ROUTES.paymentWorkflow(item.id)}>{item.code}</Link><PaymentStatusBadge status={item.status} />
          </div>)}
        </WorkflowCard>}
      </>} />
    <details className="sprint-card detail-collapse">
      <summary>Lịch sử xử lý</summary>
      <ActivityTimeline items={data.history.map((event) => ({
        at: event.at, title: events[event.action] ?? event.action, actor: event.actor, icon: eventIcons[event.action] ?? 'edit',
        change: (event.before || event.after) ? `${state(event.before)} → ${state(event.after)}` : undefined, note: event.note,
      }))} />
    </details>
    {dialog === 'assign' && <PaymentAssignmentDialog paymentId={header.id} onClose={() => setDialog(null)} onAssigned={reloadAfter} />}
    {dialog === 'send' && <PaymentSendSigningDialog paymentId={header.id} onClose={() => setDialog(null)} onSent={reloadAfter} />}
    {round && <RoundDialog paymentId={header.id} round={round} onClose={() => setRound(null)} />}
  </>;
}

function SigningSummary({ session }: { session: PaymentSession }) {
  const bad = ['Failed', 'Declined', 'Cancelled'].includes(session.status);
  const tone: BadgeTone = bad ? 'danger' : session.status === 'Succeeded' ? 'success' : 'info';
  return <div className="sprint-stack">
    <StatusBadge label={label(session.status)} tone={tone} />
    <PaymentFacts columns={2} values={[[ 'Đại diện công ty', session.companySigner ], [ 'Gửi ký', date(session.sentAt) ],
      [ 'Công ty đã ký lúc', date(session.companySignedAt) ], [ 'Lời mời khách hàng', label(session.invitationStatus) ],
      [ 'Khách hàng đã ký lúc', date(session.customerSignedAt) ], [ 'Hết hạn', date(session.expiresAt) ], [ 'Kết thúc', date(session.resultAt) ]]} />
    {session.reason && <p>{session.reason}</p>}
  </div>;
}

function RoundDialog({ paymentId, round, onClose }: { paymentId: string; round: PaymentRound; onClose: () => void }) {
  const request = useOutputRequest((signal) => paymentWorkflowApi.round(paymentId, round.id, signal), round.id);
  const data = request.result?.round ?? round;
  const snapshot = request.result?.submittedSnapshot;
  return <Dialog title={`Lượt phê duyệt ${data.number}`} width={680} initialFocus="first" onClose={onClose}
    actions={<Button variant="secondary" onClick={onClose}>Đóng</Button>}>
    <div className="sprint-stack">
      <PaymentFacts columns={2} values={[[ 'Người trình', data.submittedBy ], [ 'Thời điểm trình', date(data.submittedAt) ],
        [ 'Phiên bản', data.documentVersion ], [ 'Kết quả', label(data.result) ], [ 'Kết thúc', date(data.endedAt) ]]} />
      {data.endReason && <p>{data.endReason}</p>}
      <ol className="sprint-timeline">{data.steps.map((step) => <li key={step.id}>
        <strong>{step.name} · {label(step.decision ?? step.status)}</strong>
        {step.assignee && <span className="sprint-subline">Người được giao: {step.assignee}</span>}
        {step.assignedBy && <span className="sprint-subline">Phân công bởi {step.assignedBy} · {date(step.assignedAt)}</span>}
        {step.decidedBy && <span className="sprint-subline">Xử lý bởi {step.decidedBy} · {date(step.decidedAt)}</span>}
        {step.comment && <p>{step.comment}</p>}
      </li>)}</ol>
      <RequestState {...request} />
      {snapshot && <details className="sprint-entry"><summary>Bản đã trình</summary><SnapshotFacts value={snapshot} /></details>}
    </div>
  </Dialog>;
}

function SnapshotFacts({ value }: { value: string }) {
  let snapshot: Record<string, unknown>;
  try {
    const parsed: unknown = JSON.parse(value);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) return null;
    snapshot = parsed as Record<string, unknown>;
  } catch { return <p className="sprint-muted">Chưa tải được nội dung bản đã trình.</p>; }
  const text = (key: string) => typeof snapshot[key] === 'string' ? String(snapshot[key]) : '—';
  const amount = (key: string) => {
    const raw = snapshot[key];
    return (typeof raw === 'number' || typeof raw === 'string') && Number.isFinite(Number(raw))
      ? formatMoney(Number(raw)) + ' ₫' : '—';
  };
  return <PaymentFacts columns={2} values={[[ 'Khách hàng lúc trình', text('customerNameSnapshot') ], [ 'Kỳ tính phí', text('billingPeriod') ],
    [ 'Người đại diện', text('representativeSnapshot') ], [ 'Tạm tính', amount('subtotal') ],
    [ 'Tiền thuế', amount('taxAmount') ], [ 'Tổng tiền', amount('totalAmount') ]]} />;
}
