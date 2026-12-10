import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatDateTime, todayIso } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { renewalsApi, type ContractRenewal, type NonRenewalReason } from '../api/renewalsApi';
import { addDays, PROPOSAL_STATUS_BADGE } from '../utils/renewal';
import '../pages/Renewal.css';

export type RenewalNotice = { tone: 'success' | 'warning' | 'danger' | 'info'; title: string; body: string };

/** Renewal facts of an Active or Expired contract; null while loading or when the viewer may not see them. */
export function useContractRenewal(code: string, enabled: boolean) {
  const [renewal, setRenewal] = useState<ContractRenewal | null>(null);
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    let active = true;
    setRenewal(null);
    if (enabled) renewalsApi.view(code).then((next) => active && setRenewal(next)).catch(() => undefined);
    return () => { active = false; };
  }, [code, enabled, retry]);
  return { renewal, setRenewal, reload: () => setRetry((n) => n + 1) };
}

export const deliveredNotice = (renewal: ContractRenewal): RenewalNotice => {
  const last = renewal.notices[0];
  return last?.delivered
    ? { tone: 'success', title: 'Đã ghi nhận không gia hạn', body: `Thông báo kết thúc hợp đồng đã gửi ${last.recipients.length} người nhận lúc ${formatDateTime(last.sentAt)}. Hợp đồng hết hiệu lực từ ${formatDate(addDays(renewal.currentEnd, 1))}.` }
    : { tone: 'warning', title: 'Đã ghi nhận không gia hạn – thông báo chưa gửi được', body: 'Chưa gửi được thông báo kết thúc cho Phòng Khai thác và Phòng Kế toán.' };
};

export function renewalFailure(error: unknown, renewal: ContractRenewal | null): RenewalNotice {
  if (error instanceof ApiError && error.code === 'RENEWAL_EXTENDED')
    return {
      tone: 'warning', title: 'Không thể ghi nhận không gia hạn',
      body: `Hợp đồng đã có phụ lục gia hạn ${String(error.details.appendixCode ?? '')} Có hiệu lực; ngày kết thúc mới là ${formatDate(String(error.details.currentEnd ?? renewal?.currentEnd ?? ''))}.`,
    };
  if (error instanceof ApiError && error.code === 'CONTRACT_NOT_ACTIVE')
    return { tone: 'warning', title: 'Không thể ghi nhận không gia hạn', body: 'Hợp đồng không còn ở trạng thái Có hiệu lực.' };
  if (error instanceof ApiError && error.code === 'NON_RENEWAL_EXISTS')
    return { tone: 'warning', title: 'Hợp đồng đã được ghi nhận không gia hạn', body: 'Tải lại trang để xem tình trạng mới nhất.' };
  if (error instanceof ApiError && error.status === 403)
    return { tone: 'danger', title: 'Không đủ quyền', body: 'Chỉ người phụ trách hợp đồng được thực hiện thao tác này.' };
  return { tone: 'danger', title: 'Không thể thực hiện thao tác', body: 'Hệ thống giữ nguyên trạng thái; hãy thử lại.' };
}

/** Standing alerts: open proposal, expiry, pending renewal appendix and an undelivered end notice. */
export function RenewalAlerts({ renewal, onResend, busy }: { renewal: ContractRenewal; onResend: () => void; busy: boolean }) {
  const expired = renewal.contractStatus === 'Expired';
  const last = renewal.notices[0];
  const pendingAppendix = renewal.appendix && !['Signed', 'Active', 'Expired'].includes(renewal.appendix.status) ? renewal.appendix : null;
  return (
    <>
      {expired && pendingAppendix && (
        <Alert tone="warning" title={`Phụ lục gia hạn ${pendingAppendix.code} chưa ký xong khi hợp đồng đến hạn`}>
          Hợp đồng đã chuyển Hết hiệu lực từ {formatDate(addDays(renewal.currentEnd, 1))}. Báo cáo Trưởng phòng Kinh doanh hướng xử lý.
        </Alert>
      )}
      {expired && !pendingAppendix && (
        <Alert tone="info" title={`Hợp đồng đã hết hiệu lực từ ${formatDate(addDays(renewal.currentEnd, 1))}`}>
          Hệ thống chuyển trạng thái lúc 00:00. Hợp đồng chỉ xem, không dùng cho giao dịch hoặc ghi nhận sản lượng mới.
        </Alert>
      )}
      {renewal.nonRenewal && last && !last.delivered && (
        <Alert tone="warning" title="Đã ghi nhận không gia hạn – thông báo chưa gửi được"
          action={renewal.canResendNotice ? <button type="button" className="alert__link" disabled={busy} onClick={onResend}>Gửi lại thông báo</button> : undefined}>
          Chưa gửi được thông báo kết thúc cho Phòng Khai thác và Phòng Kế toán.
        </Alert>
      )}
      {renewal.openProposal && (
        <Alert tone="info" title={`Đề xuất gia hạn ${renewal.openProposal.code} · ${PROPOSAL_STATUS_BADGE[renewal.openProposal.status].label}`}
          action={<Link className="alert__link" to={ROUTES.renewalDetail(renewal.openProposal.code)}>Mở đề xuất</Link>}>
          Hợp đồng gốc giữ nguyên ngày kết thúc cho tới khi phụ lục gia hạn ký xong và Có hiệu lực.
        </Alert>
      )}
    </>
  );
}

const sentence = (parts: string[]) => {
  const text = parts.length > 1 ? `${parts.slice(0, -1).join(', ')} và ${parts[parts.length - 1]}` : parts[0];
  return `${text.charAt(0).toUpperCase()}${text.slice(1)}.`;
};

type DialogProps = {
  contractCode: string; customerName: string; renewal: ContractRenewal;
  onClose: () => void; onDone: (next: ContractRenewal) => void; onBlocked: (notice: RenewalNotice) => void;
};

/** Ghi nhận không gia hạn: lý do, ngày khách hàng thông báo, ghi chú và các bộ phận sẽ nhận thông báo. */
export function NonRenewalDialog({ contractCode, customerName, renewal, onClose, onDone, onBlocked }: DialogProps) {
  const [reason, setReason] = useState<NonRenewalReason | null>(null);
  const [noticeDate, setNoticeDate] = useState('');
  const [note, setNote] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [failure, setFailure] = useState('');
  const [busy, setBusy] = useState(false);

  async function confirm() {
    const local: Record<string, string> = {};
    if (!reason) local.reason = 'Chọn lý do';
    if (!noticeDate) local.noticeDate = 'Nhập ngày khách hàng thông báo.';
    else if (noticeDate > todayIso()) local.noticeDate = 'Ngày khách hàng thông báo không được sau hôm nay.';
    if (reason === 'Other' && !note.trim()) local.note = 'Nhập ghi chú khi chọn lý do Khác.';
    setErrors(local);
    setFailure('');
    if (Object.keys(local).length || !reason) return;
    setBusy(true);
    try {
      onDone(await renewalsApi.recordNonRenewal(contractCode, reason, noticeDate, note.trim()));
    } catch (error) {
      if (error instanceof ApiError && error.code === 'VALIDATION') setErrors((error.details.fieldErrors ?? {}) as Record<string, string>);
      else if (error instanceof ApiError && ['RENEWAL_EXTENDED', 'CONTRACT_NOT_ACTIVE', 'NON_RENEWAL_EXISTS'].includes(error.code)) onBlocked(renewalFailure(error, renewal));
      else setFailure(renewalFailure(error, renewal).body);
    } finally {
      setBusy(false);
    }
  }

  const missing = [errors.reason && 'chọn lý do', errors.noticeDate && 'nhập ngày khách hàng thông báo', errors.note && 'nhập ghi chú'].filter(Boolean) as string[];
  const pickReason = (next: NonRenewalReason) => { setReason(next); setErrors((c) => ({ ...c, reason: '' })); };

  return (
    <Dialog
      title="Ghi nhận không gia hạn"
      description={`${contractCode} · ${customerName} · Ngày kết thúc ${formatDate(renewal.currentEnd)}`}
      width={600}
      tone="info"
      hideCloseButton
      onClose={busy ? () => undefined : onClose}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy} onClick={() => void confirm()}>{busy ? 'Đang ghi nhận…' : 'Xác nhận'}</Button>
      </>}
    >
      <div className="renewal-decision">
        {failure && <Alert tone="danger" title="Chưa ghi nhận được">{failure}</Alert>}
        {missing.length > 0 && <Alert tone="danger" title={`Kiểm tra lại ${missing.length} thông tin`}>{sentence(missing)}</Alert>}
        <fieldset className="renewal-choices">
          <legend className="field__label">Lý do <span className="field__required">*</span></legend>
          <div className="renewal-choices renewal-choices--row">
            <label><input type="radio" name="non-renewal-reason" checked={reason === 'CustomerDeclined'} onChange={() => pickReason('CustomerDeclined')} />Khách hàng không có nhu cầu gia hạn</label>
            <label><input type="radio" name="non-renewal-reason" checked={reason === 'Other'} onChange={() => pickReason('Other')} />Khác</label>
          </div>
          {errors.reason && <p className="field__error">{errors.reason}</p>}
        </fieldset>
        <InputField label="Ngày khách hàng thông báo" required type="date" max={todayIso()} value={noticeDate} error={errors.noticeDate}
          onChange={(e) => { setNoticeDate(e.target.value); setErrors((c) => ({ ...c, noticeDate: '' })); }} />
        <TextAreaField label="Ghi chú" required={reason === 'Other'} rows={3} maxLength={4000} value={note} error={errors.note}
          onChange={(e) => { setNote(e.target.value); setErrors((c) => ({ ...c, note: '' })); }} />
        <div className="renewal-notice-groups">
          <span>Bộ phận sẽ được thông báo</span>
          <strong>{renewal.noticeGroups.length ? renewal.noticeGroups.join(' · ') : 'Chưa có người nhận; hệ thống ghi nhận và cho phép gửi lại sau.'}</strong>
        </div>
      </div>
    </Dialog>
  );
}
