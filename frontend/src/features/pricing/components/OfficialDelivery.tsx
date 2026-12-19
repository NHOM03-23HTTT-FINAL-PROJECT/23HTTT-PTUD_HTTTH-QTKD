import { useCallback, useEffect, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApiError, apiRequest } from '@/lib/http/client';
import { formatDate } from '@/utils/format';
import { errorText, priceStatusLabel, type PriceVersion } from '../PriceVersionsPanel';
import {
  PARTY_LABEL, defaultMessage, officialBanner, partyLog, resultBadge, type Party,
} from '../utils/officialDelivery';

type Recipient = { name: string | null; email: string | null };

/** Tải phiên bản bảng giá kèm nhật ký gửi chính thức (SYS-PRC-03); chỉ người có quyền quản lý bảng giá mới thấy. */
export function useOfficialDelivery(id: string, customerCode: string, revision: string) {
  const { can } = useAuth();
  const allowed = can('prices.manage');
  const [version, setVersion] = useState<PriceVersion>();
  const [attempt, setAttempt] = useState(0);
  const [error, setError] = useState('');
  useEffect(() => {
    if (!allowed || !customerCode) return;
    let current = true;
    apiRequest<PriceVersion[]>(`/customers/${encodeURIComponent(customerCode)}/records/priceLists`)
      .then((rows) => { if (current) { setVersion(rows.find((p) => p.id === id)); setError(''); } })
      .catch((e) => { if (current) { setVersion(undefined); setError(errorText(e)); } });
    return () => { current = false; };
  }, [allowed, customerCode, id, revision, attempt]);
  const reload = useCallback(() => setAttempt((n) => n + 1), []);
  return { version, error, reload };
}

export function OfficialBannerAlert({ version }: { version?: PriceVersion }) {
  const banner = version && officialBanner(version);
  return banner ? <Alert tone={banner.tone} title={banner.title}>{banner.body}</Alert> : null;
}

/** Card "Gửi chính thức · nhật ký gửi từng bên" (Figma 3.1). */
export function OfficialDeliveryCard({ version, recipient, customerName, onChanged }: {
  version: PriceVersion; recipient: Recipient; customerName: string; onChanged: () => void;
}) {
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const logs = (['customer', 'accounting'] as Party[]).map((p) => partyLog(version, p));
  const approved = version.status === 'Approved';
  const missing = logs.filter((l) => l.state !== 'Sent');
  const ready = approved && missing.length === 0 && version.readiness.code === 'READY';

  async function retry() {
    setBusy(true); setNotice('');
    try {
      await apiRequest(`/price-lists/${encodeURIComponent(version.code)}/retry-application`, { method: 'POST', body: JSON.stringify({ contentKey: version.contentKey }) });
    } catch (e) { setNotice(errorText(e)); }
    finally { setBusy(false); onChanged(); }
  }

  return (
    <section className="price-card" id="official-delivery">
      <h2>Gửi chính thức · nhật ký gửi từng bên</h2>
      <p className="price-card__hint">Mỗi bên có nhật ký riêng (bảng giá/phiên bản, người gửi, bên nhận, thời điểm, hình thức, kết quả). Nhật ký thành công đã có được giữ nguyên.</p>
      {notice && <Alert tone="warning" title={notice} />}
      {ready && version.canManage && (
        <div className="price-official__actions"><Button variant="secondary" disabled={busy} onClick={() => void retry()}>Thử áp dụng lại</Button></div>
      )}
      <div className="price-table-wrap">
        <table className="price-table">
          <thead><tr><th>#</th><th>Kết quả</th><th>Thời điểm</th><th>Người thực hiện</th><th>Bên nhận · hình thức</th></tr></thead>
          <tbody>
            {logs.map((log, i) => {
              const badge = resultBadge(log);
              const isCustomer = log.party === 'customer';
              const target = isCustomer ? (log.recipient ?? recipient.email) : undefined;
              return (
                <tr key={log.party}>
                  <td>{i + 1}</td>
                  <td><StatusBadge label={badge.label} tone={badge.tone} /></td>
                  <td>{log.at ? new Date(log.at).toLocaleString('vi-VN') : '—'}</td>
                  <td>{log.by ?? '—'}</td>
                  <td>
                    <strong>{isCustomer ? `Khách hàng · ${customerName}` : 'Phòng Kế toán'}</strong>
                    <div className="price-table__sub">
                      {isCustomer
                        ? `Email đến ${target || '—'}${log.state === 'Sent' ? ` · Nội dung bản v${log.version} · ${version.code}.docx` : log.state === 'None' ? ' · chưa có nhật ký gửi' : ''}`
                        : log.state === 'Sent' ? `Gửi nội bộ · Nội dung bản v${log.version} · ${version.code}.docx`
                          : log.state === 'Failed' ? 'Gửi nội bộ · chưa lưu được nhật ký gửi thành công' : 'Gửi nội bộ · chưa có nhật ký gửi'}
                    </div>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return <div><dt>{label}</dt><dd>{value}</dd></div>;
}

const PARTIES: Party[] = ['customer', 'accounting'];
const sentAt = (at?: string) => (at ? new Date(at).toLocaleString('vi-VN') : '');

/**
 * Hộp thoại "Gửi chính thức" duy nhất (Figma 3.2 – 3.4): chọn bên nhận ở đầu hộp thoại, gửi lần lượt cho khách hàng (email) và Phòng Kế toán (nội bộ).
 * Sau khi gửi xong một bên, hộp thoại tự chuyển sang bên còn thiếu và đóng khi đủ cả hai.
 */
export function OfficialSendDialog({ version, recipient, customerName, onClose, onChanged }: {
  version: PriceVersion; recipient: Recipient; customerName: string; onClose: () => void; onChanged: () => void;
}) {
  const logs = { customer: partyLog(version, 'customer'), accounting: partyLog(version, 'accounting') };
  const [party, setParty] = useState<Party>(() => PARTIES.find((p) => logs[p].state !== 'Sent') ?? 'customer');
  const [messages, setMessages] = useState<Record<Party, string>>(() => ({
    customer: defaultMessage(version, 'customer', recipient.name ?? '', customerName),
    accounting: defaultMessage(version, 'accounting', recipient.name ?? '', customerName),
  }));
  const [error, setError] = useState('');
  const [done, setDone] = useState('');
  const [busy, setBusy] = useState(false);
  const customer = party === 'customer';
  const log = logs[party];
  const other: Party = customer ? 'accounting' : 'customer';
  const from = formatDate(version.from);
  const replaces = customer && Boolean(version.sourceCode);
  const blocked = log.state === 'Sent' ? 'Đã có nhật ký gửi thành công cho bên này; nhật ký được giữ nguyên.'
    : log.state === 'Waiting' ? 'Đang chờ đối soát kết quả gửi trước đó. Kiểm tra nhật ký máy chủ thư rồi mới gửi lại.' : '';
  const sendLabel = customer ? (log.state === 'Failed' ? 'Gửi lại cho khách hàng' : 'Gửi cho khách hàng')
    : (log.state === 'Failed' ? 'Hoàn tất gửi cho Phòng Kế toán' : 'Gửi cho Phòng Kế toán');

  function choose(next: Party) { setParty(next); setError(''); setDone(''); }
  async function send() {
    const message = messages[party];
    if (!message.trim()) { setError('Nhập nội dung thông báo gửi.'); return; }
    setBusy(true); setError(''); setDone('');
    try {
      await apiRequest(`/price-lists/${encodeURIComponent(version.code)}/official/${party}`, { method: 'POST', body: JSON.stringify({ contentKey: version.contentKey, message }) });
    } catch (e) {
      const code = e instanceof ApiError ? e.code : undefined;
      if (code !== 'PRICE_APPLICATION_PENDING') {
        setError(errorText(e));
        if (code !== 'PRICE_MESSAGE_REQUIRED') onChanged();
        setBusy(false);
        return;
      }
    }
    // Nhật ký của bên này đã lưu: chuyển sang bên còn thiếu, hoặc đóng khi đã đủ cả hai.
    onChanged(); setBusy(false);
    if (logs[other].state === 'Sent') { onClose(); return; }
    setDone(`Đã lưu nhật ký gửi ${customer ? 'khách hàng' : 'Phòng Kế toán'}. Tiếp tục gửi cho ${customer ? 'Phòng Kế toán' : 'khách hàng'}.`);
    setParty(other);
  }

  const title = replaces ? `Gửi bảng giá thay thế ${version.code}?` : `Gửi chính thức bảng giá ${version.code}?`;
  return (
    <Dialog title={title} width={680} initialFocus="first" onClose={() => { if (!busy) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy || Boolean(blocked)} onClick={() => void send()}>{sendLabel}</Button>
      </>}>
      <div className="price-send">
        <div className="price-send__tabs" role="tablist" aria-label="Bên nhận">
          {PARTIES.map((p) => {
            const badge = resultBadge(logs[p]);
            return (
              <button key={p} type="button" role="tab" aria-selected={p === party} disabled={busy} className="price-send__tab" onClick={() => choose(p)}>
                {PARTY_LABEL[p]} <StatusBadge label={badge.label} tone={badge.tone} />
              </button>
            );
          })}
        </div>
        <p className="price-card__hint">
          {replaces ? 'Đây là bảng giá thay thế; thông báo gửi khách hàng nêu rõ bảng giá cũ thôi áp dụng từ ngày bắt đầu của bảng giá mới.'
            : customer ? 'Hệ thống gửi đúng nội dung bảng giá đã được phê duyệt; kết quả gửi được ghi vào nhật ký của khách hàng.'
              : 'Hệ thống gửi bảng giá đã duyệt qua kênh nội bộ; kết quả gửi được ghi vào nhật ký của Phòng Kế toán.'}
        </p>
        {done && <Alert tone="success" title={done} />}
        <dl className="price-send__facts">
          <Fact label="Bên nhận" value={customer ? `${recipient.name ?? '—'}${recipient.email ? ` · ${recipient.email}` : ''}` : 'Phòng Kế toán'} />
          <Fact label="Hình thức" value={customer ? 'Email' : 'Gửi nội bộ'} />
          <Fact label="Nội dung gửi" value={`Nội dung bản v${version.version} · ${version.code}.docx`} />
          <Fact label="Ngày bắt đầu áp dụng" value={from} />
          {customer
            ? <Fact label="Trạng thái bảng giá" value="Đã duyệt · gửi không đổi trạng thái" />
            : <Fact label="Nhật ký khách hàng" value={logs.customer.state === 'Sent' ? `Đã lưu ${sentAt(logs.customer.at)} · giữ nguyên` : 'Chưa có · gửi sau'} />}
          {replaces
            ? <Fact label="Bảng giá được thay thế" value={`${version.sourceCode} · ${version.sourceStatus === 'Effective' ? 'đang áp dụng' : priceStatusLabel(version.sourceStatus ?? '').toLowerCase()}`} />
            : <Fact label="Sau khi gửi" value={customer ? 'Lưu nhật ký gửi khách hàng: bảng giá, người gửi, bên nhận, thời điểm, hình thức, kết quả'
              : 'Lưu nhật ký Phòng Kế toán; đủ cả hai bên thì hoàn tất điều kiện gửi'} />}
          {replaces && <Fact label="Bảng giá cũ thôi áp dụng" value={`Từ ${from}, đúng ngày bắt đầu của bảng giá mới`} />}
        </dl>
        {replaces ? (
          <Alert tone="warning" title="Bảng giá cũ thôi áp dụng từ ngày bắt đầu của bảng giá mới">
            {`${version.sourceCode} của ${customerName} hết hiệu lực áp dụng từ ${from}. Thông báo gửi khách hàng ghi rõ điều này.`}
          </Alert>
        ) : (
          <Alert tone="info" title={customer ? 'Thông báo nêu rõ ngày bắt đầu áp dụng' : 'Kèm thông báo ngày bắt đầu áp dụng'}>
            {customer ? 'Khách hàng không cần xác nhận đã nhận. Bảng giá chỉ chuyển Đang áp dụng khi đủ nhật ký của cả khách hàng và Phòng Kế toán.'
              : `Phòng Kế toán nhận bảng giá đã duyệt cùng ngày bắt đầu áp dụng ${from}; không cần xác nhận đã nhận.`}
          </Alert>
        )}
        {blocked && <Alert tone={log.state === 'Sent' ? 'success' : 'warning'} title={blocked} />}
        <TextAreaField label={customer ? 'Nội dung email gửi khách hàng' : 'Thông báo gửi Phòng Kế toán'} required value={messages[party]}
          disabled={Boolean(blocked) || busy} maxLength={5000} onChange={(e) => setMessages({ ...messages, [party]: e.target.value })} />
        {error && <Alert tone="danger" title={error} />}
      </div>
    </Dialog>
  );
}

/** Card phải "Điều kiện đưa vào áp dụng" (Figma 3.1). */
export function ApplyConditionCard({ version }: { version: PriceVersion }) {
  const customer = partyLog(version, 'customer');
  const accounting = partyLog(version, 'accounting');
  const badge = (l: typeof customer) => resultBadge(l);
  const both = customer.state === 'Sent' && accounting.state === 'Sent';
  return (
    <section className="price-card">
      <h2>Điều kiện đưa vào áp dụng</h2>
      <p className="price-card__hint">Khi chưa đủ điều kiện gửi, bảng giá giữ trạng thái Đã duyệt.</p>
      <dl className="price-meta">
        <dt>Ngày bắt đầu áp dụng</dt><dd>{formatDate(version.from)}</dd>
        <dt>Gửi khách hàng (email)</dt><dd><StatusBadge {...badge(customer)} /></dd>
        <dt>Gửi Phòng Kế toán (nội bộ)</dt><dd><StatusBadge {...badge(accounting)} /></dd>
        <dt>Điều kiện áp dụng</dt>
        <dd>{both ? 'Đã đủ nhật ký gửi của cả hai bên' : 'Đủ nhật ký gửi của cả hai bên và đã đến ngày bắt đầu'}</dd>
      </dl>
    </section>
  );
}
