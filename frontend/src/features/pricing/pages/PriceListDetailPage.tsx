import { ContractSection, ContractStepGroup } from '@/features/contracts/components/ContractFormParts';
import { ContractCrumbs, contractOrigin } from '@/features/contracts/components/ContractOrigin';
import '@/features/contracts/pages/Contracts.css';
import { PriceVersionsPanel } from '../PriceVersionsPanel';
import { useEffect, useState, type ReactNode } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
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
  const { state: arrival } = useLocation();
  const created = (arrival as { created?: boolean } | null)?.created;
  const fromContract = contractOrigin(arrival);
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
        ? { tone: 'success', title: 'Khách hàng đã đồng ý bảng giá', body: next.confirmation.withContract
          ? `Bạn có thể trình hợp đồng ${next.priceList.contractCode} kèm bảng giá này.` : 'Bạn có thể trình duyệt bảng giá.' }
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
  const latestSend = data.history.filter(event => event.kind === 'Send').at(-1);
  const latest = c.latestSendAt ? formatDateTime(c.latestSendAt) : '—';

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
      ? { tone: 'success', title: 'Đã ghi nhận khách hàng đồng ý', body: 'Phản hồi, tài liệu xác nhận và nội dung bảng giá tại thời điểm xác nhận đã được lưu. Có thể trình duyệt bảng giá.' }
      : { tone: 'warning', title: 'Đã ghi nhận khách hàng không đồng ý', body: 'Phản hồi và tài liệu xác nhận đã được lưu vào lịch sử. Trao đổi lại với khách hàng, chỉnh sửa bảng giá rồi gửi lại.' });
  }

  async function exportAgain(format: string) {
    setExportError(null);
    try { await priceListsApi.exportFile(p.code, p.version, format); } catch (e) { setExportError(e); }
  }

  const ov = official.version;
  const refresh = () => { official.reload(); void priceListsApi.get(code).then((next) => setState({ kind: 'ok', data: next })).catch(setExportError); };
  const canSendOfficial = Boolean(ov?.canManage && ov.status === 'Approved' && (['customer', 'accounting'] as const).some((x) => partyLog(ov, x).state !== 'Sent'));
  const showOfficial = Boolean(ov && (ov.status === 'Approved' || ov.status === 'Effective' || ov.readiness.deliveries.length > 0));
  const basisDoc = data.history.filter((h) => h.kind === 'Agreed' && h.documentName && !h.outdated).at(-1) ?? data.history.filter((h) => h.kind === 'Agreed' && h.documentName).at(-1);
  const disagreeReason = data.history.filter((h) => h.kind === 'Disagreed' && !h.outdated).at(-1)?.detail;
  const variant = (action: Action) => (next === action ? 'primary' : 'secondary');
  const canEdit = open && c.isOwner;
  const canSendCustomer = open && c.state !== 'Agreed' && c.state !== 'Pending';
  const canRecord = c.canRecord && c.state === 'Pending';
  const canSubmit = c.canSubmit && c.isOwner && Boolean(user?.permissions.has('contracts.create'));
  const cancelNotice = p.cancellation?.noticeState ? CANCEL_NOTICE[p.cancellation.noticeState] : undefined;
  const versions = data.versions ?? [];
  const version = versions.find((v) => v.code === p.code);
  const source = versions.find((v) => v.code === version?.sourceCode);
  const info = (
    <section className="price-card">
      <h2>Thông tin quản lý</h2>
      <dl className="price-meta">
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
        {fromContract ? <ContractCrumbs code={fromContract} />
          : <><Link to={ROUTES.priceLists}>Bảng giá</Link><span className="breadcrumb__separator">/</span></>}
        {source && <><Link to={ROUTES.priceListDetail(source.code)}>{source.code}</Link><span className="breadcrumb__separator">/</span></>}
        <span className="breadcrumb__current" aria-current="page">{p.code}</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1 className="price-title">Bảng giá {p.code} <StatusBadge label={badge.label} tone={badge.tone} /></h1>
        </div>
        <div className="page-header__actions">
          {user?.permissions.has("prices.view") && <Link className="btn btn--secondary" to={ROUTES.priceListHistory(p.code)}>Lịch sử phiên bản</Link>}
          {user?.primaryRole.code === 'TP_KTOAN' && <Button variant="secondary" onClick={() => {
            setExportError(null);
            priceListsApi.downloadSignedContract(p.code, p.contractCode).catch(setExportError);
          }}>Hợp đồng đã ký</Button>}
          {readOnly ? null : editing ? <StatusBadge label="Đang chỉnh sửa" tone="warning" /> : <>

          {ov && <div id="price-version-actions"><PriceVersionsPanel versions={[ov]} customerCode={p.customerCode} detail onReload={refresh} /></div>}
          {canSendOfficial && <Button onClick={() => setSending(true)}>Gửi chính thức</Button>}
          {canEdit && <Button variant={variant('edit')} onClick={startEdit}>Chỉnh sửa</Button>}
          {canRecord && <Button variant={variant('record')} onClick={() => setDialog('record')}>Ghi nhận phản hồi</Button>}
          {canSendCustomer && <Button variant={variant('send')} onClick={() => setDialog('send')}>Gửi khách hàng</Button>}
          {canSubmit && <Button variant={variant('submit')} onClick={() => setSubmitRequest((n) => n + 1)}>Trình duyệt</Button>}
          {c.canCancel && <details className="contract-lifecycle-menu" onBlur={event => {
            if (!event.currentTarget.contains(event.relatedTarget)) event.currentTarget.open = false;
          }} onKeyDown={event => {
            if (event.key !== 'Escape' || !event.currentTarget.open) return;
            event.stopPropagation();
            event.currentTarget.open = false;
            event.currentTarget.querySelector('summary')?.focus();
          }}>
            <summary className="btn btn--secondary">Thao tác khác <Icon name="chevron" size={14} /></summary>
            <div className="contract-lifecycle-menu__items">
              <button type="button" onClick={event => {
                const menu = event.currentTarget.closest('details');
                if (menu) menu.open = false;
                menu?.querySelector('summary')?.focus();
                setFlash(null);
                setDialog('cancel');
              }}>Hủy bảng giá</button>
            </div>
          </details>}
          </>}
          <div ref={setApprovalActions} className="price-approval__slot" />
        </div>
      </div>
      {official.error && <div className="price-inline-alert"><Alert tone="warning" title={official.error} action={<Button variant="ghost" className="btn--icon" aria-label="Tải lại thông tin phát hành" title="Tải lại" onClick={official.reload}><Icon name="refresh" size={16} /></Button>} /></div>}
      {showOfficial && <OfficialBannerAlert version={ov} />}
      {exportError != null && <Alert tone="danger" title="Chưa tải được file">{priceListErrorMessage(exportError)}</Alert>}
      {flash && <Alert tone={flash.tone} title={flash.title} action={flash.action}>{flash.body}</Alert>}
      {!flash && !editing && c.state === 'Disagreed' && open && (
        <Alert tone="warning" title="Khách hàng không đồng ý bảng giá">
          {disagreeReason && <>Lý do: {disagreeReason}<br /></>}
          Trao đổi lại với khách hàng, chỉnh sửa bảng giá rồi gửi lại. Nếu hai bên không thống nhất được giá, hủy bảng giá dự thảo và ghi lý do.
        </Alert>
      )}
      {!flash && !editing && c.state === 'NeedsResend' && open && (
        <Alert tone="warning" title="Xác nhận khách hàng không còn giá trị để trình duyệt">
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
          {editing ? <PriceListEditForm data={data} onCancel={() => setEditing(false)} onSaved={onUpdated} onReload={reloadForEdit} /> : <ContractStepGroup className="price-sections price-steps">
            <ContractSection step={1} title="Khách hàng &amp; hợp đồng">
              <div className="price-fact-group">
                <h3>Thông tin khách hàng</h3>
                <dl className="price-read price-read--two">
                  <div><dt>Mã khách hàng</dt><dd>{p.customerCode}</dd></div>
                  <div><dt>Tên khách hàng</dt><dd>{p.customerName}</dd></div>
                </dl>
              </div>
<div className="price-fact-group">
                <h3>Thông tin hợp đồng</h3>
                <dl className="price-read price-read--two">
                  <div><dt>Mã hợp đồng</dt><dd>{p.contractCode}</dd></div>
                  <div><dt>Tên hợp đồng</dt><dd>{p.contractTitle}</dd></div>
                  <div><dt>Ngày bắt đầu hợp đồng</dt><dd>{formatDate(p.contractStart)}</dd></div>
                  <div><dt>Ngày kết thúc hợp đồng</dt><dd>{formatDate(p.contractEnd)}</dd></div>
                </dl>
              </div>
            </ContractSection>
            <ContractSection step={2} title="Hiệu lực bảng giá">
              <dl className="price-read price-read--two">
                <div><dt>Ngày bắt đầu</dt><dd>{formatDate(p.effectiveFrom)}</dd></div>
                <div><dt>Ngày kết thúc</dt><dd>{formatDate(p.effectiveTo)}</dd></div>
              </dl>
            </ContractSection>
            <ContractSection step={3} title="Chi tiết bảng giá">
              <div className="price-table-wrap">
                <table className="price-table">
                  <thead><tr><th>STT</th><th>Loại dịch vụ</th>{p.lines.some((l) => l.areaId) && <th>Khu vực</th>}<th>ĐVT</th><th>Đơn giá (₫)</th><th>VAT</th></tr></thead>
                  <tbody>
                    {p.lines.map((line, i) => (
                      <tr key={`${line.serviceId}-${line.areaId}`}>
                        <td>{i + 1}</td><td>{line.serviceName}</td>{p.lines.some((l) => l.areaId) && <td>{line.areaName ?? '—'}</td>}<td>{line.unit}</td>
                        <td>{formatMoney(line.unitPrice).replace(' ₫', '')}</td><td>{line.taxRate}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </ContractSection>
            {!readOnly && <ContractSection step={4} title="Tài liệu căn cứ">
              {basisDoc ? (
                <div className="price-doc">
                  <Icon name="file" size={18} />
                  <div>
                    <button type="button" className="price-link" onClick={() => void priceListsApi.downloadResponseDocument(p.code, basisDoc.id, basisDoc.documentName ?? 'tai-lieu').catch(setExportError)}>{basisDoc.documentName}</button>
                    <dl className="price-read price-read--two"><div><dt>Thời điểm ghi nhận</dt><dd>{formatDateTime(basisDoc.at)}</dd></div>
<div><dt>Người ghi nhận</dt><dd>{basisDoc.by}</dd></div></dl>
                  </div>
                </div>
              ) : <p className="price-empty">Chưa có tài liệu xác nhận của khách hàng.</p>}
            </ContractSection>}
          </ContractStepGroup>}
          {versions.length > 1 && <RelatedPriceVersions versions={versions} currentCode={p.code} />}
          {!readOnly && <div className="price-steps"><PriceHistoryTable code={p.code} rows={data.history} /></div>}
        </div>
        <aside className="price-side">
          {readOnly ? info : <PriceApprovalPanel key={code} price={p}
            actionTarget={approvalActions} noticeTarget={approvalNotices} submitRequest={submitRequest}
            onChanged={async () => { const next = await priceListsApi.get(code); setState({ kind: 'ok', data: next }); }}>
            {info}
          </PriceApprovalPanel>}
          {!readOnly && <section className="price-card">
            <h2>Xác nhận của khách hàng</h2>
            <dl className="price-meta">
              <dt>Người nhận</dt><dd>{(latestSend?.channel === 'ExportFile' ? latestSend.recipient : data.customerContact.name) || '—'}</dd>
              <dt>Email</dt><dd>{(latestSend?.channel === 'Email' ? latestSend.recipient : data.customerContact.email) || '—'}</dd>
              <dt>Xác nhận</dt><dd><StatusBadge label={confirmation.label} tone={confirmation.tone} /></dd>
              <dt>Lần gửi gần nhất</dt><dd>{latest}</dd>
              {c.latestSendChannel && <><dt>Kênh gửi</dt><dd>{CHANNEL_LABEL[c.latestSendChannel]}</dd></>}
              {stillOpen && <>
                <dt>Điều kiện trình duyệt</dt>
                <dd>{c.withContract && c.state === 'Agreed' ? `Đã đáp ứng · trình cùng hợp đồng ${p.contractCode}`
                  : c.canSubmit ? 'Đã đáp ứng' : c.state === 'Disagreed' ? 'Cần chỉnh sửa và gửi lại'
                  : c.state === 'NeedsResend' ? 'Cần xác nhận phiên bản mới' : 'Cần khách hàng xác nhận'}</dd>
              </>}
            </dl>
            {stillOpen && c.latestSendChannel === 'ExportFile' && c.state === 'Pending' && (
              <p className="price-card__hint">Cần lấy lại file đã trao? <button type="button" className="price-link" onClick={() => void exportAgain('docx')}>Tải Word</button></p>
            )}
          </section>}
          {showOfficial && ov && <ApplyConditionCard version={ov} />}

        </aside>
      </div>
      {sending && ov && <OfficialSendDialog version={ov} recipient={data.customerContact} customerName={p.customerName} onClose={() => setSending(false)} onChanged={refresh} />}
      {dialog === 'send' && <SendPriceListDialog data={data} onClose={() => setDialog(null)} onSent={onSent} />}
      {dialog === 'cancel' && <CancelPriceListDialog data={data} onClose={() => setDialog(null)} onCancelled={onCancelled} />}
      {dialog === 'record' && <RecordResponseDialog data={data} onClose={() => setDialog(null)} onSaved={onRecorded} />}
    </>
  );
}
