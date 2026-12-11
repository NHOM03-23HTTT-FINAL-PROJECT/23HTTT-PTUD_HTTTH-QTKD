import { PriceVersionsPanel } from '../PriceVersionsPanel';
import { useEffect, useState, type ReactNode } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { Alert, type AlertTone } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import { PriceHistoryTable } from '../components/PriceHistoryTable';
import { PriceVersionComparison, RelatedPriceVersions } from '../components/PriceVersionSections';
import { PriceListEditForm } from '../components/PriceListEditForm';
import { PriceApprovalPanel } from '../components/PriceApprovalPanel';
import { ApplyConditionCard, OfficialBannerAlert, OfficialDeliveryCard, OfficialSendDialog, useOfficialDelivery } from '../components/OfficialDelivery';
import { partyLog } from '../utils/officialDelivery';
import { RecordResponseDialog } from '../components/RecordResponseDialog';
import { CancelPriceListDialog } from '../components/CancelPriceListDialog';
import { SendPriceListDialog } from '../components/SendPriceListDialog';
import type { ConfirmationState, PriceListCancelResult, PriceListFull, PriceListUpdateResult } from '../types/priceList';
import { CHANNEL_LABEL, confirmationBadge, isOpenPriceList, PRICE_LIST_STATUS_BADGE, priceListErrorMessage } from '../utils/priceListPresentation';
import './PriceList.css';

type State = { kind: 'loading' } | { kind: 'ok'; data: PriceListFull } | { kind: 'error'; error: unknown };
type Flash = { tone: AlertTone; title: string; body: ReactNode; action?: ReactNode };
type Action = 'send' | 'record' | 'edit' | 'submit';

/** Nút nổi bật theo bước kế tiếp của luồng (frame 02.1, 02.3, 02.7, 02.9, 02.10). */
const NEXT_ACTION: Record<ConfirmationState, Action> = { NotSent: 'send', Pending: 'record', Agreed: 'submit', Disagreed: 'edit', NeedsResend: 'send' };

/** Trạng thái gửi thông báo hủy cho khách hàng. */
const CANCEL_NOTICE: Record<string, { tone: AlertTone; text: string }> = {
  Pending: { tone: 'info', text: 'Thông báo cho khách hàng đang chờ gửi.' },
  Failed: { tone: 'warning', text: 'Gửi thông báo cho khách hàng chưa thành công; hệ thống sẽ tự gửi lại.' },
  Sent: { tone: 'info', text: 'Đã thông báo cho khách hàng bảng giá dự thảo không còn giá trị.' },
};

/** Frame 01.4 và 02.x · chi tiết bảng giá, gửi khách hàng và ghi nhận xác nhận. */
export function PriceListDetailPage() {
  const { code = '' } = useParams();
  const created = (useLocation().state as { created?: boolean } | null)?.created;
  const navigate = useNavigate();
  const { user } = useAuth();
  const readOnly = !user?.permissions.has('contracts.view');
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [editing, setEditing] = useState(false);
  const [dialog, setDialog] = useState<'send' | 'record' | 'cancel' | null>(null);
  const [flash, setFlash] = useState<Flash | null>(null);
  const [submitRequest, setSubmitRequest] = useState(0);
  const [sending, setSending] = useState(false);
  const [exportError, setExportError] = useState<unknown>(null);
  const [approvalActions, setApprovalActions] = useState<HTMLDivElement | null>(null);
  const [approvalNotices, setApprovalNotices] = useState<HTMLDivElement | null>(null);
  const loaded = state.kind === 'ok' ? state.data.priceList : undefined;
  const official = useOfficialDelivery(loaded?.id ?? '', loaded?.customerCode ?? '', loaded ? `${loaded.version}:${loaded.status}` : '');

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    setEditing(false); setDialog(null); setFlash(null); setSending(false); setExportError(null);
    priceListsApi.get(code, controller.signal)
      .then((data) => setState({ kind: 'ok', data }))
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', error }); });
    return () => controller.abort();
  }, [code]);

  // Chờ khách trả lời qua liên kết: tải ngầm cho đến khi có phản hồi.
  useAutoRefresh(() => {
    if (readOnly || editing || dialog || state.kind !== 'ok' || state.data.confirmation.state !== 'Pending') return;
    void priceListsApi.get(code).then((next) => {
      if (next.priceList.code !== code) return;
      setState({ kind: 'ok', data: next });
      const answer = next.confirmation.state;
      if (answer !== 'Agreed' && answer !== 'Disagreed') return;
      const reason = next.history.filter((h) => h.kind === 'Disagreed' && !h.outdated).at(-1)?.detail;
      setFlash(answer === 'Agreed'
        ? { tone: 'success', title: 'Khách hàng đã đồng ý bảng giá', body: 'Bạn có thể trình duyệt bảng giá.' }
        : { tone: 'warning', title: 'Khách hàng không đồng ý bảng giá', body: `Lý do: ${reason ?? '—'}` });
    }).catch(() => undefined);
  }, 5000);

  if (state.kind === 'loading') return <p role="status">Đang tải bảng giá…</p>;
  if (state.kind === 'error') return <Alert tone="danger" title="Không mở được bảng giá">{priceListErrorMessage(state.error)}</Alert>;
  const { data } = state;
  const p = data.priceList;
  const c = data.confirmation;
  const badge = PRICE_LIST_STATUS_BADGE[p.status] ?? { label: p.status, tone: 'neutral' as const };
  const confirmation = confirmationBadge(c.state, p.status);
  const stillOpen = isOpenPriceList(p.status);
  const next = NEXT_ACTION[c.state];
  const open = c.canSend;
  const latest = c.latestSendAt ? `${formatDateTime(c.latestSendAt)} · ${CHANNEL_LABEL[c.latestSendChannel ?? 'Email']}` : '—';

  function reload(next: PriceListFull, flashMessage: Flash) {
    setState({ kind: 'ok', data: next });
    setDialog(null);
    setFlash(flashMessage);
  }

  function onUpdated({ needsResend, detail }: PriceListUpdateResult) {
    setEditing(false);
    reload(detail, needsResend
      ? { tone: 'success', title: 'Cập nhật bảng giá thành công',
        body: 'Nội dung chính đã thay đổi nên xác nhận trước đó của khách hàng không còn giá trị. Gửi lại bảng giá để khách hàng xác nhận trước khi trình duyệt.',
        action: <Button onClick={() => setDialog('send')}>Gửi lại khách hàng</Button> }
      : { tone: 'success', title: 'Cập nhật bảng giá thành công', body: `Nội dung mới đã được lưu cùng lý do điều chỉnh; bảng giá giữ trạng thái ${PRICE_LIST_STATUS_BADGE[detail.priceList.status]?.label ?? detail.priceList.status}.` });
  }

  function onCancelled({ customerNotified, detail }: PriceListCancelResult) {
    reload(detail, { tone: 'success', title: 'Hủy bảng giá thành công',
      body: customerNotified
        ? 'Bảng giá đã chuyển sang Đã hủy. Thông báo bảng giá dự thảo không còn giá trị đang được gửi cho khách hàng; hệ thống tự gửi lại nếu lần gửi lỗi.'
        : 'Bảng giá đã chuyển sang Đã hủy. Khách hàng chưa từng nhận bảng giá này nên không gửi thông báo.' });
  }

  function reloadForEdit() {
    setEditing(false);
    void priceListsApi.get(code).then((next) => setState({ kind: 'ok', data: next })).catch((error) => setState({ kind: 'error', error }));
  }

  function startEdit() {
    setFlash(null);
    setEditing(true);
  }

  function onSent(next: PriceListFull, channel: 'Email' | 'ExportFile') {
    const at = next.confirmation.latestSendAt ? formatDateTime(next.confirmation.latestSendAt) : '';
    reload(next, channel === 'Email'
      ? { tone: 'success', title: `Đã gửi bảng giá ${p.code} cho khách hàng`, body: `Ghi nhận lần gửi qua email lúc ${at}. Bảng giá giữ trạng thái ${badge.label}; chưa thể trình duyệt cho đến khi khách hàng xác nhận đồng ý.` }
      : { tone: 'success', title: `Đã ghi nhận trao bảng giá ${p.code}`, body: `Ghi nhận lần gửi hình thức Export file lúc ${at}. Chưa thể trình duyệt cho đến khi khách hàng xác nhận đồng ý.` });
  }

  function onRecorded(next: PriceListFull, result: 'Agreed' | 'Disagreed') {
    reload(next, result === 'Agreed'
      ? { tone: 'success', title: 'Đã ghi nhận khách hàng đồng ý', body: 'Phản hồi, tài liệu xác nhận và nội dung bảng giá tại thời điểm xác nhận đã được lưu. Có thể trình duyệt bảng giá (US-PRC-05).' }
      : { tone: 'warning', title: 'Đã ghi nhận khách hàng không đồng ý', body: 'Phản hồi và tài liệu xác nhận đã được lưu vào lịch sử. Trao đổi lại với khách hàng, chỉnh sửa bảng giá (US-PRC-04) rồi gửi lại.' });
  }

  async function exportAgain(format: string) {
    setExportError(null);
    try { await priceListsApi.exportFile(p.code, p.version, format); } catch (e) { setExportError(e); }
  }

  const ov = official.version;
  const refresh = () => { official.reload(); void priceListsApi.get(code).then((next) => setState({ kind: 'ok', data: next })).catch(setExportError); };
  const canSendOfficial = Boolean(ov?.canManage && ov.status === 'Approved' && (['customer', 'accounting'] as const).some((x) => partyLog(ov, x).state !== 'Sent'));
  const showOfficial = Boolean(ov && (ov.status === 'Approved' || ov.status === 'Effective' || ov.readiness.deliveries.length > 0));
  const services = [...new Set(p.lines.map((l) => l.serviceName))];
  const areas = [...new Set(p.lines.map((l) => l.areaName).filter((a): a is string => Boolean(a)))];
  const basisDoc = data.history.filter((h) => h.kind === 'Agreed' && h.documentName && !h.outdated).at(-1) ?? data.history.filter((h) => h.kind === 'Agreed' && h.documentName).at(-1);
  const disagreeReason = data.history.filter((h) => h.kind === 'Disagreed' && !h.outdated).at(-1)?.detail;
  const variant = (action: Action) => (next === action ? 'primary' : 'secondary');
  const canEdit = open && c.isOwner;
  const canSendCustomer = open && c.state !== 'Agreed';
  const canRecord = c.canRecord && c.state === 'Pending';
  const canSubmit = c.canSubmit && c.isOwner && Boolean(user?.permissions.has('contracts.create'));
  const cancelNotice = p.cancellation?.noticeState ? CANCEL_NOTICE[p.cancellation.noticeState] : undefined;
  const versions = data.versions ?? [];
  const version = versions.find((v) => v.code === p.code);
  const source = versions.find((v) => v.code === version?.sourceCode);
  const info = (
    <section className="price-card">
      <h2>Thông tin quản lý</h2>
      <p className="price-card__hint">Do hệ thống ghi nhận khi lưu.</p>
      <dl className="price-meta">
        <dt>Mã bảng giá</dt><dd>{p.code}</dd>
        <dt>Trạng thái</dt><dd><StatusBadge label={badge.label} tone={badge.tone} /></dd>
        <dt>Người lập</dt><dd>{p.createdBy}</dd>
        <dt>Thời điểm lập</dt><dd>{formatDateTime(p.createdAt)}</dd>
        {p.cancellation && <>
          <dt>Người hủy</dt><dd>{p.cancellation.by}</dd>
          <dt>Thời điểm hủy</dt><dd>{formatDateTime(p.cancellation.at)}</dd>
          <dt>Lý do hủy</dt><dd>{p.cancellation.reason}</dd>
          <dt>Thông báo khách hàng</dt><dd>{cancelNotice?.text ?? 'Không cần – khách hàng chưa từng nhận bảng giá'}</dd>
        </>}
      </dl>
    </section>
  );
  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={ROUTES.priceLists}>Bảng giá</Link><span className="breadcrumb__separator">/</span>
        {source && <><Link to={ROUTES.priceListDetail(source.code)}>{source.code}</Link><span className="breadcrumb__separator">/</span></>}
        <span className="breadcrumb__current" aria-current="page">{p.code}</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1 className="price-title">Bảng giá {p.code} <StatusBadge label={badge.label} tone={badge.tone} /></h1>
          <p>{p.customerCode} · {p.customerName} · {p.contractCode} · Hiệu lực {formatDate(p.effectiveFrom)} – {formatDate(p.effectiveTo)}{versions.length > 1 && ` · Phiên bản ${p.versionNo}`}{source && <> · Tạo từ <Link className="price-link" to={ROUTES.priceListDetail(source.code)}>{source.code}</Link></>}</p>
        </div>
        <div className="page-header__actions">
          {user?.permissions.has("prices.view") && <Link className="btn btn--secondary" to={ROUTES.priceListHistory(p.code)}>Lịch sử phiên bản</Link>}
          {readOnly ? <Button variant="secondary" onClick={() => navigate(-1)}>Quay lại</Button> : editing ? <StatusBadge label="Đang chỉnh sửa" tone="warning" /> : <>
          <Button variant="secondary" onClick={() => navigate(ROUTES.priceLists)}>Về danh sách</Button>
          {ov && <div id="price-version-actions"><PriceVersionsPanel versions={[ov]} customerCode={p.customerCode} detail onReload={refresh} /></div>}
          {canSendOfficial && <Button onClick={() => setSending(true)}>Gửi chính thức</Button>}
          {canEdit && <Button variant={variant('edit')} onClick={startEdit}>Chỉnh sửa</Button>}
          {canRecord && <Button variant={variant('record')} onClick={() => setDialog('record')}>Ghi nhận phản hồi</Button>}
          {canSendCustomer && <Button variant={variant('send')} onClick={() => setDialog('send')}>Gửi khách hàng</Button>}
          {canSubmit && <Button variant={variant('submit')} onClick={() => setSubmitRequest((n) => n + 1)}>Trình duyệt</Button>}
          {c.canCancel && <Button variant="danger" onClick={() => { setFlash(null); setDialog('cancel'); }}>Hủy bảng giá</Button>}
          </>}
          <div ref={setApprovalActions} className="price-approval__slot" />
        </div>
      </div>
      {official.error && <Alert tone="warning" title={official.error} action={<Button onClick={official.reload}>Thử lại</Button>} />}
      {showOfficial && <OfficialBannerAlert version={ov} />}
      {exportError != null && <Alert tone="danger" title="Chưa tải được file">{priceListErrorMessage(exportError)}</Alert>}
      {flash && <Alert tone={flash.tone} title={flash.title} action={flash.action}>{flash.body}</Alert>}
      {!flash && !editing && c.state === 'Disagreed' && open && (
        <Alert tone="warning" title="Khách hàng không đồng ý bảng giá">
          {disagreeReason && <>Lý do: {disagreeReason}<br /></>}
          Trao đổi lại với khách hàng, chỉnh sửa bảng giá (US-PRC-04) rồi gửi lại. Nếu hai bên không thống nhất được giá, hủy bảng giá dự thảo (US-PRC-03) và ghi lý do.
        </Alert>
      )}
      {!flash && !editing && c.state === 'NeedsResend' && open && (
        <Alert tone="warning" title="Xác nhận của khách hàng không còn giá trị để trình duyệt">
          Bảng giá đã được sửa sau khi khách hàng đồng ý. Gửi lại bảng giá để có xác nhận mới trước khi trình duyệt.
        </Alert>
      )}
      {p.cancellation && (
        <Alert tone="info" title={`Bảng giá đã hủy lúc ${formatDateTime(p.cancellation.at)} bởi ${p.cancellation.by}`}>
          Lý do: {p.cancellation.reason}. Nội dung và lịch sử được giữ nguyên để tra cứu.
        </Alert>
      )}
      {cancelNotice && <Alert tone={cancelNotice.tone} title={cancelNotice.text} />}
      {created && !flash && (
        <Alert tone="success" title={`Đã lập bảng giá dự thảo ${p.code}`}>
          Bảng giá được lưu ở trạng thái Dự thảo lúc {formatDateTime(p.createdAt)} bởi {p.createdBy}. Rà soát lại rồi gửi khách hàng xác nhận ở bước tiếp theo.
        </Alert>
      )}
      <div ref={setApprovalNotices} className="price-approval__slot" />
      <div className="price-layout price-layout--detail">
        <div className="price-main">
          {showOfficial && ov && <OfficialDeliveryCard version={ov} recipient={data.customerContact} customerName={p.customerName} onChanged={refresh} />}
          {!editing && version && source && <PriceVersionComparison current={version} source={source} />}
          {editing ? <PriceListEditForm data={data} onCancel={() => setEditing(false)} onSaved={onUpdated} onReload={reloadForEdit} /> : <div className="price-card price-sections">
            <section className="price-section">
              <h2>1. Khách hàng &amp; hợp đồng</h2>
              <dl className="price-read">
                <div><dt>Khách hàng</dt><dd>{p.customerCode} · {p.customerName}</dd></div>
                <div><dt>Hợp đồng</dt><dd>{p.contractCode} · {p.contractTitle}</dd></div>
              </dl>
              <div className="price-contract-box">
                <p className="price-contract-box__title"><Icon name="shield" size={16} /> Thông tin hợp đồng {p.contractCode} – lấy từ hồ sơ hợp đồng, không sửa tại đây</p>
                <dl className="price-read price-read--two">
                  <div><dt>Thời hạn hợp đồng</dt><dd>{formatDate(p.contractStart)} – {formatDate(p.contractEnd)}</dd></div>
                  <div><dt>Khu vực thực hiện</dt><dd>{areas.length ? areas.join(' · ') : 'Toàn hợp đồng'}</dd></div>
                  <div><dt>Dịch vụ trong bảng giá</dt><dd>{services.join(' · ')}</dd></div>
                </dl>
              </div>
            </section>
            <section className="price-section">
              <h2>2. Phạm vi áp dụng</h2>
              <dl className="price-read">
                <div><dt>Cách xác định phạm vi</dt><dd>Theo loại dịch vụ</dd></div>
                <div><dt>Dịch vụ áp dụng</dt><dd>{services.length} loại dịch vụ thuộc hợp đồng · {services.join(' · ')}</dd></div>
              </dl>
            </section>
            <section className="price-section">
              <h2>3. Thời gian hiệu lực</h2>
              <dl className="price-read price-read--two">
                <div><dt>Hiệu lực từ ngày</dt><dd>{formatDate(p.effectiveFrom)}</dd></div>
                <div><dt>Hiệu lực đến ngày</dt><dd>{formatDate(p.effectiveTo)}</dd></div>
              </dl>
            </section>
            <section className="price-section">
              <h2>4. Dòng giá</h2>
              <div className="price-table-wrap">
                <table className="price-table">
                  <thead><tr><th>STT</th><th>Loại dịch vụ</th><th>Khu vực thực hiện</th><th>Đơn vị tính</th><th>Đơn giá (₫)</th><th>Thuế suất</th></tr></thead>
                  <tbody>
                    {p.lines.map((line, i) => (
                      <tr key={`${line.serviceId}-${line.areaId}`}>
                        <td>{i + 1}</td><td>{line.serviceName}</td><td>{line.areaName ?? '—'}</td><td>{line.unit}</td>
                        <td>{formatMoney(line.unitPrice).replace(' ₫', '')}</td><td>{line.taxRate}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
            {!readOnly && <section className="price-section">
              <h2>5. Tài liệu căn cứ</h2>
              {basisDoc ? (
                <div className="price-doc">
                  <Icon name="file" size={18} />
                  <div>
                    <button type="button" className="price-link" onClick={() => void priceListsApi.downloadResponseDocument(p.code, basisDoc.id, basisDoc.documentName ?? 'tai-lieu').catch(setExportError)}>{basisDoc.documentName}</button>
                    <div className="price-table__sub">Tài liệu xác nhận của khách hàng · {formatDateTime(basisDoc.at)} · {basisDoc.by}</div>
                  </div>
                </div>
              ) : <p className="price-empty">Chưa có tài liệu xác nhận của khách hàng.</p>}
            </section>}
          </div>}
          {versions.length > 1 && <RelatedPriceVersions versions={versions} currentCode={p.code} />}
          {!readOnly && <PriceHistoryTable code={p.code} rows={data.history} />}
        </div>
        <aside className="price-side">
          {readOnly ? info : <PriceApprovalPanel key={code} price={p}
            actionTarget={approvalActions} noticeTarget={approvalNotices} submitRequest={submitRequest}
            onCancel={c.canCancel ? () => { setFlash(null); setDialog('cancel'); } : undefined}
            onChanged={async () => { const next = await priceListsApi.get(code); setState({ kind: 'ok', data: next }); }}>
            {info}
          </PriceApprovalPanel>}
          {showOfficial && ov && <ApplyConditionCard version={ov} />}
          {!readOnly && <section className="price-card">
            <h2>Xác nhận của khách hàng</h2>
            <p className="price-card__hint">Căn cứ để trình duyệt bảng giá (US-PRC-05).</p>
            <dl className="price-meta">
              <dt>Người nhận bảng giá</dt>
              <dd>{data.customerContact.name || '—'}{data.customerContact.email ? ` · ${data.customerContact.email}` : ''}</dd>
              <dt>Xác nhận</dt><dd><StatusBadge label={confirmation.label} tone={confirmation.tone} /></dd>
              <dt>Lần gửi gần nhất</dt><dd>{latest}</dd>
              {stillOpen && <>
                <dt>Điều kiện trình duyệt</dt>
                <dd>{c.canSubmit ? 'Đã đáp ứng – khách hàng đã xác nhận đồng ý' : c.state === 'Disagreed' ? 'Chưa đáp ứng – chỉnh sửa và gửi lại'
                  : c.state === 'NeedsResend' ? 'Chưa đáp ứng – xác nhận trước không áp dụng cho nội dung hiện tại' : 'Chưa đáp ứng – cần khách hàng xác nhận đồng ý'}</dd>
              </>}
            </dl>
            {stillOpen && c.latestSendChannel === 'ExportFile' && c.state === 'Pending' && (
              <p className="price-card__hint">Cần lấy lại file đã trao? <button type="button" className="price-link" onClick={() => void exportAgain('docx')}>Tải Word</button></p>
            )}
          </section>}
        </aside>
      </div>
      {sending && ov && <OfficialSendDialog version={ov} recipient={data.customerContact} customerName={p.customerName} onClose={() => setSending(false)} onChanged={refresh} />}
      {dialog === 'send' && <SendPriceListDialog data={data} onClose={() => setDialog(null)} onSent={onSent} />}
      {dialog === 'cancel' && <CancelPriceListDialog data={data} onClose={() => setDialog(null)} onCancelled={onCancelled} />}
      {dialog === 'record' && <RecordResponseDialog data={data} onClose={() => setDialog(null)} onSaved={onRecorded} />}
    </>
  );
}
