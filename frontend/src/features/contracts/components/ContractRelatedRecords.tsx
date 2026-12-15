import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { paymentsApi } from '@/features/payments/api/paymentsApi';
import { priceListsApi } from '@/features/pricing/api/priceListsApi';
import { CancelPriceListDialog } from '@/features/pricing/components/CancelPriceListDialog';
import { SendPriceListDialog } from '@/features/pricing/components/SendPriceListDialog';
import type { PriceListFull } from '@/features/pricing/types/priceList';
import { PRICE_LIST_STATUS_BADGE } from '@/features/pricing/utils/priceListPresentation';
import { Alert } from '@/components/feedback/Alert';
import { AppendixPriceListDialog } from '@/features/pricing/components/AppendixPriceListDialog';
import { PriceListCreatePage } from '@/features/pricing/pages/PriceListCreatePage';
import { formatDate, formatDateTime } from '@/utils/format';
import { appendicesApi } from '../api/appendicesApi';
import { contractsApi } from '../api/contractsApi';
import type { ContractOriginState } from './ContractOrigin';
import './ContractRelatedRecords.css';

type RecordRow = { id: string; label: string; description: string; note?: string; to?: string; status?: { label: string; tone: BadgeTone }; send?: () => void; remove?: () => void };
type RecordPage = { rows: RecordRow[]; total: number };
type LoadRecords = (page: number, signal: AbortSignal) => Promise<RecordPage>;
type Group = { title: string; addLabel: string; addTo?: string; add?: () => void; refresh?: number; load: LoadRecords };
// The output list endpoint uses a fixed page size of 20.
const PAGE_SIZE = 10;

function RelationshipCard({ code, group, onNavigate }: { code: string; group: Group; onNavigate?: (path: string) => void }) {
  const [open, setOpen] = useState(false);
  const [page, setPage] = useState(1);
  const [preview, setPreview] = useState<RecordPage>();
  const request = useOutputRequest(signal => group.load(page, signal), JSON.stringify([code, group.title, page, group.refresh]));
  const result = request.result;
  useEffect(() => {
    if (page === 1 && result) setPreview(result);
  }, [page, result]);
  const summary = result && page === 1 ? result : preview;
  const noun = group.title.toLocaleLowerCase('vi');
  const close = () => { setOpen(false); setPage(1); };
  const summaryText = summary ? `Chưa có ${noun}.`
    : request.status === 403 ? 'Bạn không có quyền xem.'
    : request.error ? 'Chưa tải được danh sách.'
    : 'Đang tải…';
  function recordLink(event: React.MouseEvent<HTMLAnchorElement>, path: string) {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    close();
    if (onNavigate) {
      event.preventDefault();
      onNavigate(path);
    }
  }
  function renderRecord(row: RecordRow) {
    const name = row.to ? <Link to={row.to} state={{ fromContract: code } satisfies ContractOriginState} title={row.label} onClick={event => recordLink(event, row.to!)}>{row.label}</Link>
      : <span title={row.label}>{row.label}</span>;
    return <>
      {row.status ? <span className="contract-related__name">{name}<StatusBadge label={row.status.label} tone={row.status.tone} /></span> : name}
      {row.note && <span className="contract-related__note" title={row.note}>{row.note}</span>}
      {row.send && <button type="button" className="contract-related__send" title={`Gửi bảng giá ${row.label} cho khách hàng`}
        onClick={() => { close(); row.send?.(); }}>Gửi khách hàng</button>}
      {row.remove && <button type="button" className="contract-related__button"
        aria-label={`Hủy bảng giá ${row.label}`} title={`Hủy ${row.label}`} onClick={() => { close(); row.remove?.(); }}>
        <Icon name="x" size={16} />
      </button>}
    </>;
  }

  return (
    <section className="contract-related">
      <header className="contract-related__header">
        <h2>{group.title}{summary?.total ? ` (${summary.total})` : ''}</h2>
        <div className="contract-related__actions">
          {group.addTo && <Link className="contract-related__button contract-related__button--add"
            aria-label={group.addLabel} title={group.addLabel} to={group.addTo}
            onClick={event => recordLink(event, group.addTo!)}><span aria-hidden="true">+</span></Link>}
          {group.add && <button className="contract-related__button contract-related__button--add" type="button"
            aria-label={group.addLabel} title={group.addLabel} aria-haspopup="dialog" onClick={group.add}>+</button>}
          <button type="button" className="contract-related__button" aria-label={`Mở danh sách ${noun}`}
            title={`Mở danh sách ${noun}`} aria-haspopup="dialog" onClick={() => setOpen(true)}><Icon name="list" size={16} /></button>
        </div>
      </header>
      <div className="contract-related__body">
        {summary?.rows.length ? summary.rows.slice(0, 2).map(row =>
          <div className="contract-related__row" key={row.id}>{renderRecord(row)}</div>)
          : <p>{summaryText}</p>}
      </div>
      {open && <Dialog title={group.title} description={code} className="contract-related-dialog" role="dialog" width={560} onClose={close}
        actions={<Button variant="secondary" onClick={close}>Đóng</Button>}>
        <>
          <div className="contract-related-dialog__records" aria-busy={request.pending}>
            {request.pending && <p role="status">Đang tải…</p>}
            {request.error && <div role="status">
              <p>{request.status === 403 ? 'Bạn không có quyền xem.' : `Chưa tải được ${noun}.`}</p>
              {request.status !== 403 && <Button variant="ghost" onClick={request.retry}>Thử lại</Button>}
            </div>}
            {result && (result.rows.length ? <ul>{result.rows.map(row => <li key={row.id}>
              <div className="contract-related__row">{renderRecord(row)}</div>
              {row.description && <span>{row.description}</span>}
            </li>)}</ul> : <p>Chưa có {noun} liên quan.</p>)}
          </div>
          {result && result.total > PAGE_SIZE && (
            <Pagination page={page} size={PAGE_SIZE} total={result.total} sizes={[PAGE_SIZE]}
              unit={noun} onPageChange={setPage} onSizeChange={() => {}} />
          )}
        </>
      </Dialog>}
    </section>
  );
}

function localPage(rows: RecordRow[], page: number): RecordPage {
  return { rows: rows.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE), total: rows.length };
}

type ContractRecordsContext = {
  code: string;
  contractId?: string;
  canAddPrice?: boolean;
  showAppendices?: boolean;
  canAddAppendix?: boolean;
  canRemovePrice?: boolean;
  active?: boolean;
  showLockedVolume?: boolean;
  /** Trang phụ lục: cho thêm bảng giá đi kèm phụ lục này. */
  appendixPrice?: { code: string; canAdd: boolean };
};

export function ContractSidebar({ records, pendingPriceAction, progress, children, onNavigate }:
  { records?: ContractRecordsContext; pendingPriceAction?: ReactNode; progress?: ReactNode; children: ReactNode; onNavigate?: (path: string) => void }) {
  return <aside className="contract-layout__side contract-sidebar">
    {progress}
    {records && <ContractRelatedRecords {...records} onNavigate={onNavigate} />}
    {pendingPriceAction && (
      <section className="side-card">
        <div className="contract-section__title-row contract-side-title">
          <h2 className="side-card__title">Bảng giá</h2>
          {pendingPriceAction}
        </div>
        <p className="side-card__subtitle">Hợp đồng sẽ được lưu nháp trước khi mở bảng giá.</p>
      </section>
    )}
    {children}
  </aside>;
}

export function ContractRelatedRecords({ code, contractId, canAddPrice = false, canRemovePrice = false, showAppendices = false, canAddAppendix = false, active = false, showLockedVolume = false, appendixPrice, onNavigate }:
  ContractRecordsContext & { onNavigate?: (path: string) => void }) {
  const { can, user } = useAuth();
  const [priceOpen, setPriceOpen] = useState(false);
  const [appendixPriceOpen, setAppendixPriceOpen] = useState(false);
  const [priceRefresh, setPriceRefresh] = useState(0);
  const [cancelCode, setCancelCode] = useState('');
  const [sendCode, setSendCode] = useState('');
  const { showToast } = useToast();
  const cancellation = useOutputRequest<PriceListFull | undefined>(
    signal => cancelCode ? priceListsApi.get(cancelCode, signal) : Promise.resolve(undefined), cancelCode,
  );
  const sending = useOutputRequest<PriceListFull | undefined>(
    signal => sendCode ? priceListsApi.get(sendCode, signal) : Promise.resolve(undefined), sendCode,
  );
  const canViewContract = can('contracts.view');
  const outputScope = can('outputs.view') && contractId ? contractId : undefined;
  const contractQuery = new URLSearchParams({ contract: code });
  const groups: Group[] = [];

  if (showAppendices && canViewContract) groups.push({
    title: 'Phụ lục', addLabel: 'Thêm phụ lục',
    addTo: canAddAppendix ? ROUTES.appendixCreate(code) : undefined,
    async load(page, signal) {
      const result = await appendicesApi.list({ parentCode: code, page, size: PAGE_SIZE }, signal);
      return { total: result.total, rows: result.items.map(item => ({
        id: item.id, label: item.code, description: item.title, to: ROUTES.appendixDetail(item.code),
      })) };
    },
  });
  if (canViewContract || can('prices.view')) groups.push({
    title: 'Bảng giá', addLabel: appendixPrice?.canAdd && !canAddPrice ? `Thêm bảng giá đi kèm phụ lục ${appendixPrice.code}` : 'Thêm bảng giá', add: canAddPrice ? () => setPriceOpen(true) : appendixPrice?.canAdd ? () => setAppendixPriceOpen(true) : undefined, refresh: priceRefresh,
    async load(page, signal) {
      const prices = await priceListsApi.list(signal, code);
      return localPage(prices.filter(item => item.status !== 'Cancelled').map(item => ({
        id: item.code, label: item.code, description: `${formatDate(item.effectiveFrom)} – ${formatDate(item.effectiveTo)}`,
        note: item.appendixCode ? `đi kèm phụ lục ${item.appendixCode}` : undefined,
        to: ROUTES.priceListDetail(item.code),
        status: PRICE_LIST_STATUS_BADGE[item.status] ?? { label: item.status, tone: 'neutral' },
        send: (canAddPrice || canRemovePrice) && item.confirmation === 'NotSent' && ['Draft', 'RevisionRequested', 'Rejected'].includes(item.status)
          ? () => setSendCode(item.code) : undefined,
        remove: canRemovePrice && (item.canCancel ?? ['Draft', 'RevisionRequested', 'Rejected'].includes(item.status))
          ? () => setCancelCode(item.code) : undefined,
      })), page);
    },
  });
  if (outputScope || (showLockedVolume && user?.departmentInfo.workspace === 'kinh-doanh')) groups.push({
    title: 'Sản lượng', addLabel: 'Ghi nhận sản lượng',
    addTo: active && can('outputs.create') ? `${ROUTES.outputCreate}?${contractQuery}` : undefined,
    async load(page, signal) {
      if (outputScope) {
        const query = new URLSearchParams({ contractId: outputScope, page: String(page) });
        const result = await outputsApi.list(query, signal);
        return { total: result.total, rows: result.items.map(item => ({ id: item.id, label: item.code || item.service,
          description: [item.billingPeriod, item.service, item.quantity.toLocaleString('vi-VN'), item.unit].filter(Boolean).join(' · '),
          to: ROUTES.outputDetail(item.id) })) };
      }
      const { periods } = await contractsApi.lockedVolumes(code);
      return localPage(periods.flatMap(period => period.lines.map((line, index) => ({
        id: `${period.billingPeriod}:${index}`, label: line.service,
        description: `${period.billingPeriod} · ${line.quantity.toLocaleString('vi-VN')} ${line.unit} · ${formatDateTime(period.lockedAt)}`,
      }))), page);
    },
  });
  if (can('payments.view')) groups.push({
    title: 'Thanh toán', addLabel: 'Lập thanh toán',
    addTo: active && contractId && can('payments.create')
      ? `${ROUTES.paymentCreate}?${new URLSearchParams({ contract: contractId })}` : undefined,
    async load(page, signal) {
      const query = new URLSearchParams({ contractCode: code, page: String(page), pageSize: String(PAGE_SIZE) });
      const result = await paymentsApi.list(query, signal);
      return { total: result.total, rows: result.items.map(item => ({ id: item.id, label: item.code,
        description: item.billingPeriod, to: ROUTES.paymentDetail(item.code) })) };
    },
  });
  return <>
    {groups.map(group => <RelationshipCard key={`${code}:${group.title}`} code={code} group={group} onNavigate={onNavigate} />)}
    {priceOpen && <PriceListCreatePage embedded={{
      code,
      onClose: () => setPriceOpen(false),
      onCreated: () => {
        setPriceOpen(false);
        setPriceRefresh(value => value + 1);
      },
    }} />}
    {appendixPriceOpen && appendixPrice && <AppendixPriceListDialog appendixCode={appendixPrice.code}
      onClose={() => setAppendixPriceOpen(false)}
      onCreated={() => { setAppendixPriceOpen(false); setPriceRefresh(value => value + 1); }} />}
    {sendCode && (sending.result?.confirmation.canSend ? (
      <SendPriceListDialog data={sending.result} onClose={() => setSendCode('')}
        onSent={(_, channel) => {
          setSendCode(''); setPriceRefresh(value => value + 1);
          showToast({ title: channel === 'Email' ? `Đã gửi bảng giá ${sendCode} cho khách hàng` : `Đã ghi nhận trao bảng giá ${sendCode}` });
        }} />
    ) : (
      <Dialog title={`Gửi bảng giá ${sendCode}`} onClose={() => setSendCode('')}
        actions={<Button variant="secondary" onClick={() => setSendCode('')}>Đóng</Button>}>
        {sending.result ? <Alert tone="warning" title="Bảng giá này không thể gửi khách hàng lúc này." />
          : sending.error ? <Alert tone="danger" title="Chưa tải được bảng giá">
          <Button variant="ghost" onClick={sending.retry}>Thử lại</Button>
        </Alert> : <p role="status">Đang tải bảng giá…</p>}
      </Dialog>
    ))}
    {cancelCode && (cancellation.result?.confirmation.canCancel ? (
      <CancelPriceListDialog data={cancellation.result} onClose={() => setCancelCode('')}
        onCancelled={() => { setCancelCode(''); setPriceRefresh(value => value + 1); }} />
    ) : (
      <Dialog title={`Hủy bảng giá ${cancelCode}`} onClose={() => setCancelCode('')}
        actions={<Button variant="secondary" onClick={() => setCancelCode('')}>Đóng</Button>}>
        {cancellation.result ? <Alert tone="warning" title="Bảng giá này không thể hủy." />
          : cancellation.error ? <Alert tone="danger" title="Chưa tải được bảng giá">
          <Button variant="ghost" onClick={cancellation.retry}>Thử lại</Button>
        </Alert> : <p role="status">Đang tải bảng giá…</p>}
      </Dialog>
    ))}
  </>;
}
