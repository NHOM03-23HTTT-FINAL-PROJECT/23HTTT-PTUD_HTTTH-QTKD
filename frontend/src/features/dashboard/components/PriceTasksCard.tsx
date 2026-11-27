import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ButtonLink } from '@/components/button/Button';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { APPROVALS_CHANGED } from '@/features/contracts/api/approvalEvents';
import { priceTasksApi, type PriceTask, type PriceTaskKind } from '@/features/pricing/api/priceTasksApi';
import { formatDate, formatDateTime } from '@/utils/format';

const KIND: Record<PriceTaskKind, { title: string; action: string; tone: BadgeTone; to?: (code: string) => string }> = {
  ReadyToSubmit: { title: 'Khách hàng đã đồng ý – có thể trình duyệt', action: 'Trình duyệt', tone: 'success' },
  NeedsRevision: { title: 'Được yêu cầu chỉnh sửa', action: 'Chỉnh sửa', tone: 'warning' },
  Rejected: { title: 'Bị từ chối – xem lý do và xử lý', action: 'Xem lý do', tone: 'danger' },
  SendOfficial: { title: 'Đã duyệt – cần gửi chính thức', action: 'Gửi chính thức', tone: 'info' },
  ReviewStep: { title: 'Chờ bạn xem xét (Trưởng phòng Kinh doanh)', action: 'Xem xét', tone: 'warning' },
  Approve: { title: 'Chờ bạn phê duyệt (Ban Giám đốc)', action: 'Phê duyệt', tone: 'warning' },
  Assign: { title: 'Chờ bạn phân công người duyệt Ban Giám đốc', action: 'Phân công', tone: 'danger', to: (code) => `${ROUTES.priceListDetail(code)}?action=assign` },
  AccountingNotice: { title: 'Bảng giá đã duyệt gửi Phòng Kế toán', action: 'Xem', tone: 'info' },
};
const days = (iso: string) => Math.max(0, Math.floor((Date.now() - Date.parse(iso)) / 86_400_000));

/**
 * Khối "Bảng giá chờ tôi xử lý" ở dashboard. Chỉ hiện khi có việc hoặc khi tải lỗi, nên không làm rối trang của vai trò không liên quan.
 * Kế toán chỉ nhận thông tin (không có quyền mở chi tiết bảng giá), nên dòng của họ không có liên kết.
 */
export function PriceTasksCard() {
  const [state, setState] = useState<{ kind: 'loading' } | { kind: 'error' } | { kind: 'ok'; rows: PriceTask[] }>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const load = useCallback((signal?: AbortSignal) => priceTasksApi.list(signal)
    .then((rows) => setState({ kind: 'ok', rows }))
    .catch(() => { if (!signal?.aborted) setState((s) => (s.kind === 'ok' ? s : { kind: 'error' })); }), []);
  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    const refresh = () => { if (document.visibilityState !== 'hidden') void load(); };
    window.addEventListener(APPROVALS_CHANGED, refresh);
    window.addEventListener('focus', refresh);
    const timer = window.setInterval(refresh, 30_000);
    return () => { controller.abort(); window.clearInterval(timer); window.removeEventListener(APPROVALS_CHANGED, refresh); window.removeEventListener('focus', refresh); };
  }, [load, retry]);

  if (state.kind === 'loading' || (state.kind === 'ok' && state.rows.length === 0)) return null;
  return (
    <section className="card pending-records" aria-label="Bảng giá chờ tôi xử lý">
      <div className="pending-records__header">
        <div>
          <h2 className="card-title">Bảng giá chờ tôi xử lý</h2>
          <p className="card-subtitle">Bảng giá đang chờ chính tài khoản của bạn, hồ sơ chờ lâu nhất ở trên cùng</p>
        </div>
      </div>
      {state.kind === 'error' ? (
        <div className="pending-records__message">
          <strong>Không tải được bảng giá cần xử lý</strong>
          <button type="button" className="btn btn--ghost" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>
        </div>
      ) : (
        <div className="pending-records__list">
          {[...state.rows].sort((a, b) => Date.parse(a.since) - Date.parse(b.since)).map((t) => {
            const k = KIND[t.kind];
            const to = t.kind === 'AccountingNotice' ? undefined : (k.to ?? ROUTES.priceListDetail)(t.code);
            return (
              <div className="pending-record" key={`${t.kind}:${t.code}`}>
                <div className="pending-record__identity">
                  <span className="pending-record__kind">Bảng giá</span>
                  {to ? <Link to={to} className="cell-code">{t.code}</Link> : <span className="cell-code">{t.code}</span>}
                  <span className="pending-record__title">{t.customer} · hiệu lực {formatDate(t.effectiveFrom)} – {formatDate(t.effectiveTo)}</span>
                </div>
                <StatusBadge label={k.title} tone={k.tone} />
                <span className="pending-record__waiting">{t.detail ? `${t.detail} · ` : ''}từ {formatDateTime(t.since)} · chờ {days(t.since)} ngày</span>
                {to ? <ButtonLink to={to} variant="ghost">{k.action}</ButtonLink> : <span />}
              </div>
            );
          })}
        </div>
      )}
    </section>
  );
}
