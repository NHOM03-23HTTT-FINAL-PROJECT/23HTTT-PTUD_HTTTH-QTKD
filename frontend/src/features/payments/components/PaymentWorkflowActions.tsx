import { useRef, useState, type FormEvent } from 'react';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { PaymentAlert as Alert } from '@/features/payments/components/PaymentFeedback';
import { Dialog } from '@/components/feedback/Dialog';
import { usePaymentToast as useToast } from '@/features/payments/components/PaymentFeedback';
import { SelectField } from '@/components/form/SelectField';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { paymentWorkflowApi, type AssignmentOptions, type SigningOptions } from '../api/paymentWorkflowApi';
import { PaymentFacts } from './PaymentParts';
import { RequestState } from '@/components/workflow/WorkflowUi';
import { workflowError } from '@/features/payments/utils/paymentWorkflowError';
import { formatMoney } from '../utils/paymentFormat';

type Props = { paymentId: string; onClose: () => void; onAssigned: () => void };

export function PaymentAssignmentDialog(props: Props) {
  const request = useOutputRequest((signal) => paymentWorkflowApi.assignment(props.paymentId, signal), props.paymentId, workflowError);
  return request.result ? <AssignmentForm {...props} options={request.result} onRefreshOptions={request.retry} />
    : <Dialog title="Phân công người duyệt" className="pay-dialog--figma" icon="users" tone="info" width={540} onClose={props.onClose}
      actions={<Button variant="secondary" onClick={props.onClose}>Đóng</Button>}>
      <RequestState {...request} />
    </Dialog>;
}

function AssignmentForm({ paymentId, onClose, onAssigned, onRefreshOptions, options }: Props & { options: AssignmentOptions; onRefreshOptions: () => void }) {
  const { user } = useAuth();
  const { showToast } = useToast();
  const [assignee, setAssignee] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { payment, candidates, previousSteps } = options;
  const progress = payment.progress;
  const self = candidates.some((candidate) => candidate.id === user?.id);

  async function assign(takeOwnership: boolean) {
    if (!progress || busy || (!takeOwnership && !assignee)) return;
    setBusy(true);
    setError('');
    try {
      await paymentWorkflowApi.assign(paymentId, progress, takeOwnership ? null : assignee, takeOwnership);
      showToast({ title: 'Phân công thành công', description: payment.code });
      onAssigned();
    } catch (failure) {
      const message = workflowError(failure);
      setError(message);
      if (failure instanceof ApiError) {
        if (failure.status === 422) {
          showToast({ title: 'Chưa phân công được', description: message, tone: 'danger' });
          setAssignee('');
          onRefreshOptions();
        } else if (failure.status === 403 || failure.status === 409) {
          showToast({ title: 'Chưa phân công được', description: message, tone: 'danger' });
          onAssigned();
        }
      }
    } finally {
      setBusy(false);
    }
  }

  return <Dialog title="Phân công người duyệt" description={`${payment.code} · ${progress?.step ?? 'Phê duyệt'}`}
    className="pay-dialog--figma" width={540} icon="users" tone="info" initialFocus="first"
    onClose={() => { if (!busy) onClose(); }}
    actions={<>
      <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
      {self && <Button variant="secondary" onClick={() => void assign(true)} disabled={busy}>Tự nhận</Button>}
      <Button onClick={() => void assign(false)} disabled={busy || !assignee || !progress}>{busy ? 'Đang lưu…' : 'Xác nhận phân công'}</Button>
    </>}>
    <div className="pay-dialog-body">
      <PaymentFacts values={[
        ['Khách hàng', payment.customerName],
        ['Hợp đồng', payment.contractCode],
        ['Kỳ tính phí', formatPeriod(payment.billingPeriod)],
        ['Tổng thanh toán', `${formatMoney(payment.total)} ₫`],
      ]} />
      {previousSteps.length > 0 && <div>
        <strong>Các bước đã hoàn thành</strong>
        {previousSteps.map((step) => <p key={step.id}>{step.name} · Đã duyệt · {step.decidedBy ?? step.assignee ?? '—'}
          {step.comment && <span className="pay-sub"> · {step.comment}</span>}</p>)}
      </div>}
      {candidates.length > 0
        ? <SelectField label="Người duyệt" required placeholder="Chọn người duyệt" value={assignee}
          onChange={setAssignee} disabled={busy}
          options={candidates.map((candidate) => ({ value: candidate.id, label: candidate.name }))} />
        : <Alert tone="warning" title="Chưa có người duyệt hợp lệ">Bước này vẫn đang chờ phân công.</Alert>}
      {progress?.assigningDepartment === 'KTOAN' && (
        <p className="pay-dialog-summary">Người lập hoặc trình bảng không được giao duyệt bảng này.</p>
      )}
      {error && <Alert tone="danger" title="Chưa phân công được">{error}</Alert>}
    </div>
  </Dialog>;
}

type SendProps = { paymentId: string; onClose: () => void; onSent: () => void };

export function PaymentSendSigningDialog(props: SendProps) {
  const request = useOutputRequest((signal) => paymentWorkflowApi.signingOptions(props.paymentId, signal), props.paymentId, workflowError);
  return request.result ? <SendSigningForm {...props} options={request.result} />
    : <Dialog title="Gửi ký bảng thanh toán" onClose={props.onClose}
      actions={<Button variant="secondary" onClick={props.onClose}>Đóng</Button>}>
      <RequestState {...request} />
    </Dialog>;
}

function SendSigningForm({ paymentId, onClose, onSent, options }: SendProps & { options: SigningOptions }) {
  const { showToast } = useToast();
  const [name, setName] = useState(options.customerName ?? '');
  const [email, setEmail] = useState(options.customerEmail ?? '');
  const [title, setTitle] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const request = useRef<{ name: string; email: string; title: string; key: string }>();
  const form = useRef<HTMLFormElement>(null);

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !name.trim()) return;
    const normalizedName = name.trim();
    const normalizedEmail = email.trim();
    if (!request.current || request.current.name !== normalizedName || request.current.email !== normalizedEmail || request.current.title !== title.trim()) {
      request.current = { name: normalizedName, email: normalizedEmail, title: title.trim(), key: crypto.randomUUID() };
    }
    setBusy(true);
    setError('');
    try {
      await paymentWorkflowApi.startSigning(paymentId, request.current.key, normalizedName, normalizedEmail, title.trim() || null);
      showToast({ title: 'Đã gửi yêu cầu ký bảng thanh toán' });
      onSent();
    } catch (failure) {
      setError(workflowError(failure));
    } finally {
      setBusy(false);
    }
  }

  return <Dialog title="Gửi ký bảng thanh toán" description={options.companySignedAt ? "Đại diện công ty đã ký duyệt. Hệ thống sẽ gửi lời mời ký cho khách hàng." : "Đại diện công ty ký trước, sau đó hệ thống gửi lời mời cho khách hàng."}
    width={540} icon="mail" tone="info" initialFocus="first" onClose={() => { if (!busy) onClose(); }}
    actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Đóng</Button>
      <Button disabled={busy} onClick={() => form.current?.requestSubmit()}>{busy ? 'Đang gửi…' : 'Xác nhận gửi ký'}</Button></>}>
    <div className="sprint-stack">
      <PaymentFacts values={[[ 'Đại diện công ty', options.companySigner ]]} />
      <form ref={form} className="sprint-fields sprint-dialog-form" onSubmit={send}>
        <label>Họ tên đại diện khách hàng<input value={name} onChange={(event) => setName(event.target.value)} required maxLength={200} disabled={busy} /></label>
        <label>Chức danh đại diện khách hàng (nếu có)<input value={title} onChange={(event) => setTitle(event.target.value)} maxLength={200} disabled={busy} /></label>
        <label>Email nhận lời mời ký<input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required maxLength={254} disabled={busy} /></label>
      </form>
      {error && <Alert tone="danger" title="Chưa gửi ký được">{error}</Alert>}
    </div>
  </Dialog>;
}
