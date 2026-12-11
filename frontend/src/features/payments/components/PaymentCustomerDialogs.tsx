import { useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { Icon } from '@/components/icon/Icon';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { RecordCustomerResponseDialog } from '@/components/customer-confirmation/RecordCustomerResponseDialog';
import { SendToCustomerDialog } from '@/components/customer-confirmation/SendToCustomerDialog';
import { CHANNEL_LABEL, fieldErrorsOf, type ConfirmationChannel, type ErrorView } from '@/components/customer-confirmation/customerConfirmation';
import { paymentsApi } from '../api/paymentsApi';
import type { PaymentReconcileView } from '../types/payment';
import { formatMoney, paymentError } from '../utils/paymentFormat';

const RESTART = ['HANDOVER_DOWNLOAD_REQUIRED', 'PAYMENT_CHANGED', 'IDEMPOTENCY_KEY_REUSED'];

function describeError(error: unknown): ErrorView {
  const fields = fieldErrorsOf(error);
  if ('feedback' in fields) { fields.note = fields.feedback; delete fields.feedback; }
  return { message: paymentError(error), fields, restartHandover: error instanceof ApiError && RESTART.includes(error.code) };
}

type SendProps = { data: PaymentReconcileView; onClose: () => void; onSent: (view: PaymentReconcileView, channel: ConfirmationChannel) => void };

export function SendPaymentFiguresDialog({ data, onClose, onSent }: SendProps) {
  const { user } = useAuth();
  const first = data.contacts[0];
  const [name, setName] = useState(data.customer.contactName ?? first?.name ?? '');
  const [email, setEmail] = useState(data.customer.email ?? first?.email ?? '');
  const fileName = `${data.code}_${data.billingPeriod}.docx`;

  async function sendEmail() {
    const fieldErrors: Record<string, string> = {};
    if (!name.trim() || name.trim().length > 200) fieldErrors.name = 'Nhập người nhận, tối đa 200 ký tự.';
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) fieldErrors.email = 'Email không hợp lệ.';
    if (Object.keys(fieldErrors).length) throw new ApiError('VALIDATION', 400, { fieldErrors });
    onSent(await paymentsApi.sendToCustomer(data.code, { channel: 'Email', name: name.trim(), email: email.trim() }), 'Email');
  }

  return (
    <SendToCustomerDialog title={`Gửi số liệu ${data.code} cho khách hàng`} storageKey={`payment-handover:${user?.id}:${data.code}`}
      initialPerson={data.customer.contactName ?? first?.name ?? ''} maxPerson={200} attachment={`Word (.docx) · ${fileName}`}
      hints={{
        email: 'Email kèm file Word và liên kết riêng để khách hàng trả lời Đồng ý hoặc Không đồng ý. Kiểm tra người nhận và email trước khi gửi.',
        export: 'Tải file Word số liệu, trao cho người nhận rồi xác nhận để lưu vào lịch sử.',
        emailCard: 'Gửi email kèm file số liệu.',
        exportCard: 'Ghi nhận sau khi nhân viên xác nhận đã trao file.',
      }}
      errorTitles={{ email: 'Chưa gửi được số liệu', download: 'Chưa tải được file Word', confirm: 'Chưa nhận được xác nhận từ hệ thống' }}
      renderEmail={({ busy, fields }) => (
        <>
          <p className="price-card__hint">{data.code} · Tổng tiền {formatMoney(data.totalAmount)} ₫ (gồm thuế {formatMoney(data.taxAmount)} ₫)</p>
          {data.contacts.length > 0 && (
            <SelectField label="Người liên hệ" placeholder="Chọn người liên hệ" disabled={busy}
              value={data.contacts.find((c) => c.name === name.trim() && c.email === email.trim())?.email ?? ''}
              options={data.contacts.map((c) => ({ value: c.email, label: `${c.name} · ${c.email}${c.primary ? ' (chính)' : ''}` }))}
              onChange={(value) => { const c = data.contacts.find((x) => x.email === value); if (c) { setName(c.name); setEmail(c.email); } }} />
          )}
          <InputField label="Người nhận" required maxLength={200} disabled={busy} value={name} onChange={(e) => setName(e.target.value)} error={fields.name} />
          <InputField label="Email" required type="email" maxLength={254} disabled={busy} value={email} onChange={(e) => setEmail(e.target.value)} error={fields.email} />
          <p className="price-card__hint">Có thể sửa email để gửi đến địa chỉ khác của người liên hệ.</p>
          <p className="price-attach"><Icon name="file" /> {fileName} · {data.lines.length} dòng dịch vụ</p>
        </>
      )}
      sendEmail={sendEmail}
      download={(_, __) => paymentsApi.exportFigures(data.code)}
      confirmHandover={async (h) => onSent(await paymentsApi.sendToCustomer(data.code, {
        channel: 'ExportFile', name: h.person, handoverDate: h.date, handoverToken: h.token, contentStamp: h.stamp,
      }), 'ExportFile')}
      describeError={describeError} onClose={onClose} />
  );
}

type RecordProps = { data: PaymentReconcileView; onClose: () => void; onSaved: (view: PaymentReconcileView) => void };

export function RecordPaymentResponseDialog({ data, onClose, onSaved }: RecordProps) {
  const send = [...data.history].reverse().find((h) => h.kind === 'Send' && !h.outdated);
  return (
    <RecordCustomerResponseDialog
      hint="Ghi nhận ý kiến khách hàng cho lần gửi gần nhất. Bắt buộc đính kèm tài liệu xác nhận (email hoặc văn bản có chữ ký)."
      lastSend={send ? { label: `Lần gửi ${send.round} · ${CHANNEL_LABEL[send.channel ?? 'Email']}`, detail: `${send.by} · ${send.detail ?? ''}`, at: send.at } : null}
      agreedHint="Khách hàng chấp nhận số liệu thanh toán đã gửi."
      footer="Số liệu tại thời điểm xác nhận được lưu cùng phản hồi; các lần gửi và phản hồi trước giữ nguyên."
      save={async (input) => onSaved(await paymentsApi.customerResponse(data.code,
        { result: input.result, responseDate: input.responseDate, feedback: input.note.trim(), file: input.file }))}
      describeError={describeError} onClose={onClose} />
  );
}
