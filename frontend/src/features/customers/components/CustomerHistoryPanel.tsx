import { useEffect, useState } from 'react';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { formatDateTime } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { customerHistoryApi, type CustomerHistoryAction, type CustomerHistoryFilter, type CustomerHistoryItem, type CustomerHistoryPage } from '../api/customerHistoryApi';
import type { CustomerStatus } from '../types/customer';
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

const SIZES = [10, 20, 50] as const;
const EMPTY: CustomerHistoryFilter = { from: '', to: '', actorId: '', action: '', page: 1, size: 20 };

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
    <section className="customer-card customer-layout__main">
      <div className="customer-card__heading">
        <h2>Lịch sử thay đổi</h2>
        <p>Thông tin tạo, cập nhật, trạng thái và người liên hệ, mới nhất trước.</p>
      </div>
      <div className="price-filter history-filter" role="group" aria-label="Lọc lịch sử">
        <label>Từ ngày<input className="price-input" type="date" value={draft.from} onChange={(e) => setDraft((d) => ({ ...d, from: e.target.value }))} /></label>
        <label>Đến ngày<input className="price-input" type="date" value={draft.to} onChange={(e) => setDraft((d) => ({ ...d, to: e.target.value }))} /></label>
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
      </div>
      {rangeInvalid && <p className="price-field-error" role="alert">Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.</p>}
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
          <ol className="history-timeline">
            {state.data.items.map((entry, index) => (
              <HistoryEntry key={entry.id} entry={entry} latest={filter.page === 1 && index === 0} catalogs={catalogs} />
            ))}
          </ol>
          <Pagination page={state.data.page} total={state.data.total} size={state.data.size} sizes={SIZES} unit="thay đổi"
            onPageChange={(page) => setFilter((f) => ({ ...f, page }))} onSizeChange={(size) => update({ size })} />
        </>
      )}
    </section>
  );
}

function HistoryEntry({ entry, latest, catalogs }: { entry: CustomerHistoryItem; latest: boolean; catalogs: CustomerCatalogs }) {
  const tone = entry.statusAfter === 'suspended' && entry.action === 'CUSTOMER_SUSPENDED' ? ' history-timeline__item--warning'
    : entry.action === 'CUSTOMER_REACTIVATED' ? ' history-timeline__item--success' : '';
  return (
    <li className={`history-timeline__item${latest ? ' history-timeline__item--latest' : ''}${tone}`}>
      <span className="history-timeline__title">{entry.label}</span>
      <span className="history-timeline__meta">{entry.by} · {formatDateTime(entry.at)}</span>
      {(entry.changes?.length || entry.reason) && (
        <div className="history-timeline__detail">
          {entry.changes?.map((change) => (
            <p key={change.field}>
              {(change.field as string) === 'status'
                ? `Trạng thái: ${statusText(change.before)} → ${statusText(change.after)}`
                : `${CUSTOMER_HISTORY_LABELS[change.field] ?? change.field}: ${change.field === 'serviceGroups'
                  ? formatChangeAfter(change, catalogs) : `${formatChangeBefore(change, catalogs)} → ${formatChangeAfter(change, catalogs)}`}`}
            </p>
          ))}
          {entry.reason && <p>Lý do: {entry.reason}</p>}
        </div>
      )}
    </li>
  );
}
