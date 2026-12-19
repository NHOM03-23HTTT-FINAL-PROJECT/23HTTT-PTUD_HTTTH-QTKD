import { useEffect, useState } from 'react';
import { DateInput } from '@/components/form/DateInput';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { formatDate, formatTime } from '@/utils/format';
import { Icon, type IconName } from '@/components/icon/Icon';
import '@/features/contracts/pages/Contracts.css';
import '@/features/pricing/pages/PriceList.css';
import { customerHistoryApi, type CustomerHistoryAction, type CustomerHistoryFilter, type CustomerHistoryItem, type CustomerHistoryPage } from '../api/customerHistoryApi';
import type { CustomerStatus } from '../types/customer';
import { CUSTOMER_PAGE_SIZE } from '../types/customerList';
import { CUSTOMER_HISTORY_LABELS } from '../utils/customerChanges';
import { formatChangeAfter, formatChangeBefore, type CustomerCatalogs } from './customerFormat';
import { STATUS_LABEL } from './CustomerStatusPanels';
import './CustomerHistory.css';

const ACTIONS: { value: CustomerHistoryAction; label: string }[] = [
  { value: 'created', label: 'Tạo khách hàng' },
  { value: 'updated', label: 'Cập nhật thông tin' },
  { value: 'tax-code', label: 'Thay đổi mã số thuế' },
  { value: 'suspended', label: 'Tạm ngưng' },
  { value: 'reactivated', label: 'Kích hoạt lại' },
  { value: 'contacts', label: 'Người liên hệ' },
];

const EMPTY: CustomerHistoryFilter = { from: '', to: '', actorId: '', action: '', page: 1, size: CUSTOMER_PAGE_SIZE };

type State = { kind: 'loading' } | { kind: 'ok'; data: CustomerHistoryPage } | { kind: 'error'; message: string };

function errorMessage(error: unknown) {
  const code = (error as { code?: string })?.code;
  if (code === 'INVALID_DATE_RANGE') return 'Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.';
  if (code === 'INVALID_QUERY') return 'Điều kiện lọc không hợp lệ.';
  return 'Không tải được lịch sử thay đổi. Vui lòng thử lại.';
}

function statusText(value: string | string[]) {
  return typeof value === 'string' ? STATUS_LABEL[value as CustomerStatus] ?? value : value.join(', ');
}

/** Lịch sử thay đổi khách hàng có lọc theo thời gian, người thực hiện và loại thao tác. */
export function CustomerHistoryPanel({ code, catalogs }: { code: string; catalogs: CustomerCatalogs }) {
  const [filter, setFilter] = useState<CustomerHistoryFilter>(EMPTY);
  const [draft, setDraft] = useState({ from: '', to: '' });
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [actors, setActors] = useState<CustomerHistoryPage['actors']>([]);

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    customerHistoryApi.list(code, filter, controller.signal)
      .then((data) => { setActors(data.actors); setState({ kind: 'ok', data }); })
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', message: errorMessage(error) }); });
    return () => controller.abort();
  }, [code, filter, attempt]);

  const update = (next: Partial<CustomerHistoryFilter>) => setFilter((f) => ({ ...f, page: 1, ...next }));
  const rangeInvalid = Boolean(draft.from && draft.to && draft.from > draft.to);
  const filtered = filter.from || filter.to || filter.actorId || filter.action;

  return (
    <>
      <div className="customer-tab-toolbar history-filter" role="group" aria-label="Lọc lịch sử">
        <label>Từ ngày<DateInput className="price-input" type="date" value={draft.from} onChange={(e) => setDraft((d) => ({ ...d, from: e.target.value }))} /></label>
        <label>Đến ngày<DateInput className="price-input" type="date" value={draft.to} onChange={(e) => setDraft((d) => ({ ...d, to: e.target.value }))} /></label>
        <label>Người thực hiện
          <select className="price-input" value={filter.actorId} onChange={(e) => update({ actorId: e.target.value })}>
            <option value="">Tất cả</option>
            {actors.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
          </select>
        </label>
        <label>Loại thao tác
          <select className="price-input" value={filter.action} onChange={(e) => update({ action: e.target.value as CustomerHistoryFilter['action'] })}>
            <option value="">Tất cả</option>
            {ACTIONS.map((a) => <option key={a.value} value={a.value}>{a.label}</option>)}
          </select>
        </label>
        <div className="history-filter__actions">
          <Button variant="secondary" disabled={rangeInvalid} onClick={() => update(draft)}>Áp dụng</Button>
          {filtered && <Button variant="ghost" onClick={() => { setDraft({ from: '', to: '' }); setFilter(EMPTY); }}>Xóa lọc</Button>}
        </div>
        {rangeInvalid && <p className="price-field-error customer-tab-toolbar__error" role="alert">Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.</p>}
      </div>
      <section className="customer-card">
      <div className="customer-card__heading">
        <h2>Lịch sử thay đổi</h2>
      </div>
      {state.kind === 'loading' && <p role="status">Đang tải lịch sử…</p>}
      {state.kind === 'error' && (
        <Alert tone="danger" title="Không tải được lịch sử">
          {state.message} <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
        </Alert>
      )}
      {state.kind === 'ok' && state.data.items.length === 0 && (
        <p className="price-empty">{filtered ? 'Không có thay đổi phù hợp điều kiện lọc.' : 'Chưa có lịch sử thay đổi được ghi nhận.'}</p>
      )}
      {state.kind === 'ok' && state.data.items.length > 0 && (
        <>
          <div className="contract-history__head" aria-hidden="true"><span>Thời gian</span><span>Hoạt động</span><span>Người thực hiện</span></div>
          <ol className="contract-history">
            {state.data.items.map(entry => (
              <HistoryEntry key={entry.id} entry={entry} catalogs={catalogs} />
            ))}
          </ol>
          <Pagination page={state.data.page} total={state.data.total} size={state.data.size} arrows unit="thay đổi"
            onPageChange={(page) => setFilter((f) => ({ ...f, page }))} />
        </>
      )}
      </section>
    </>
  );
}

function HistoryEntry({ entry, catalogs }: { entry: CustomerHistoryItem; catalogs: CustomerCatalogs }) {
  const statusChange = entry.action === 'CUSTOMER_SUSPENDED' || entry.action === 'CUSTOMER_REACTIVATED';
  const icons: Record<string, IconName> = { CUSTOMER_CREATED: 'file-plus', CUSTOMER_SUSPENDED: 'pause', CUSTOMER_REACTIVATED: 'check' };
  const icon = icons[entry.action] ?? (entry.action.includes('CONTACT') ? 'user' : 'edit');
  const details = entry.changes ?? [];
  return (
    <li>
      <span className="contract-history__node"><Icon name={icon} size={14} /></span>
      <time className="contract-history__time" dateTime={entry.at}><strong>{formatTime(entry.at)}</strong><span>{formatDate(entry.at)}</span></time>
      <div className="contract-history__content">
        <strong>{entry.label}</strong>
        {statusChange && entry.statusAfter && <p>{statusText(entry.statusAfter)}</p>}
        {entry.reason && <p>{entry.reason}</p>}
        {details.length > 0 && <details>
          <summary>Xem thay đổi</summary>
          {details.map((change) => (
            <p key={change.field}>
              {(change.field as string) === 'status'
                ? `Trạng thái: ${statusText(change.before)} → ${statusText(change.after)}`
                : `${CUSTOMER_HISTORY_LABELS[change.field] ?? change.field}: ${change.field === 'serviceGroups'
                  ? formatChangeAfter(change, catalogs) : `${formatChangeBefore(change, catalogs)} → ${formatChangeAfter(change, catalogs)}`}`}
            </p>
          ))}
        </details>}
      </div>
      <span className="contract-history__meta">{entry.by || '—'}</span>
    </li>
  );
}
