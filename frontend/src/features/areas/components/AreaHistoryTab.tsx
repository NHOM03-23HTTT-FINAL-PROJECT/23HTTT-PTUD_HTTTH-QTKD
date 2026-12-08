import { useEffect, useState } from 'react';
import { useLocation, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { exportAreaHistory, fetchAreaHistory } from '../api/areaHistoryApi';
import type { Area, AreaHistoryAction, AreaHistoryEvent, AreaHistoryPage, AreaHistoryQuery } from '../types/area';

const ACTIONS: { value: AreaHistoryAction; label: string; tone: BadgeTone }[] = [
  { value: 'create', label: 'Tạo mới', tone: 'neutral' },
  { value: 'update', label: 'Cập nhật', tone: 'info' },
  { value: 'parent', label: 'Đổi phân cấp', tone: 'info' },
  { value: 'suspend', label: 'Tạm ngưng', tone: 'warning' },
  { value: 'reactivate', label: 'Kích hoạt lại', tone: 'success' },
  { value: 'services', label: 'Gán dịch vụ', tone: 'accent' },
  { value: 'staff', label: 'Phân công nhân sự', tone: 'accent' },
];
const SIZES = [10, 20, 50] as const;
const NO_FILTER = { hfrom: '', hto: '', hactor: '', haction: '' };

type State = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; data: AreaHistoryPage };

function changeLines(event: AreaHistoryEvent): string[] {
  if (event.beforeMissing) return ['Không có dữ liệu trước thay đổi'];
  const lines = event.changes.map((c) => `${c.label}: ${c.before ?? '(trống)'} → ${c.after ?? '(trống)'}`);
  if (event.statusBefore) lines.unshift(`Trạng thái: ${event.statusBefore} → ${event.statusAfter}`);
  if (lines.length === 0 && event.detail) lines.push(event.detail);
  return lines;
}

export function AreaHistoryTab({ area }: { area: Area }) {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const { showToast } = useToast();
  const query: AreaHistoryQuery = {
    from: params.get('hfrom') ?? '',
    to: params.get('hto') ?? '',
    actorId: params.get('hactor') ?? '',
    action: (params.get('haction') ?? '') as AreaHistoryQuery['action'],
    page: Math.max(1, Math.floor(Number(params.get('hpage'))) || 1),
    size: SIZES.find((s) => String(s) === params.get('hsize')) ?? 20,
  };
  const [state, setState] = useState<State>({ status: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [selected, setSelected] = useState<AreaHistoryEvent | null>(null);
  const [exporting, setExporting] = useState<'xlsx' | 'pdf' | null>(null);
  const [exportFailed, setExportFailed] = useState(false);
  const dateError = query.from && query.to && query.from > query.to ? 'Đến ngày phải sau hoặc bằng từ ngày.' : '';
  // Khoảng thời gian sai chưa được áp dụng.
  const applied = { ...query, from: dateError ? '' : query.from, to: dateError ? '' : query.to };
  const key = JSON.stringify(applied);

  useEffect(() => {
    let current = true;
    setState({ status: 'loading' });
    fetchAreaHistory(area.code, applied)
      .then((data) => current && setState({ status: 'ok', data }))
      .catch((error) => current && setState({ status: error instanceof ApiError && error.status === 403 ? 'forbidden' : 'error' }));
    return () => {
      current = false;
    };
    // key thay cho applied vì applied là đối tượng mới ở mỗi lần dựng.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [area.code, key, attempt]);

  /** Mọi thay đổi điều kiện trở về trang đầu. */
  function apply(changes: Record<string, string>) {
    const next = new URLSearchParams(params);
    next.delete('hpage');
    Object.entries(changes).forEach(([name, value]) => (value ? next.set(name, value) : next.delete(name)));
    setParams(next, { replace: true, state: location.state });
  }

  async function download(format: 'xlsx' | 'pdf') {
    setExporting(format);
    setExportFailed(false);
    try {
      await exportAreaHistory(area.code, format, { from: applied.from, to: applied.to, actorId: applied.actorId, action: applied.action });
      showToast({ title: 'Đã xuất báo cáo', description: `Lịch sử biến động ${area.code} (.${format}).` });
    } catch {
      setExportFailed(true);
    } finally {
      setExporting(null);
    }
  }

  if (state.status === 'forbidden')
    return (
      <section className="area-card">
        <div className="area-empty area-empty--inline area-empty--plain">
          <span className="area-empty__icon"><Icon name="lock" /></span>
          <h3>Bạn không có quyền xem lịch sử biến động</h3>
        </div>
      </section>
    );

  const data = state.status === 'ok' ? state.data : null;
  const filtered = !!(query.from || query.to || query.actorId || query.action);

  return (
    <section className="area-card">
      <div className="area-card__heading-row">
        <div className="area-card__heading">
          <h2>Lịch sử biến động{data ? ` (${data.total})` : ''}</h2>
          <p>Nhật ký chỉ xem, giá trị hiển thị đúng như lúc ghi nhận. Sự kiện mới nhất trước.</p>
        </div>
        <div className="area-card__actions">
          <Button variant="secondary" disabled={!data || !!exporting} onClick={() => download('xlsx')}>
            {exporting === 'xlsx' ? 'Đang xuất…' : 'Xuất .xlsx'}
          </Button>
          <Button variant="secondary" disabled={!data || !!exporting} onClick={() => download('pdf')}>
            {exporting === 'pdf' ? 'Đang xuất…' : 'Xuất .pdf'}
          </Button>
        </div>
      </div>
      {exportFailed && (
        <p className="area-inline-error" role="alert">
          Xuất báo cáo thất bại, chưa có tập tin nào được tạo. Vui lòng thử lại.
        </p>
      )}

      <div className="price-filter area-contract-filter">
        <label>
          Từ ngày <input className="price-input" type="date" value={query.from} onChange={(e) => apply({ hfrom: e.target.value })} />
        </label>
        <label>
          Đến ngày <input className="price-input" type="date" value={query.to} onChange={(e) => apply({ hto: e.target.value })} />
        </label>
        <select className="price-input" aria-label="Lọc theo người thực hiện" value={query.actorId} onChange={(e) => apply({ hactor: e.target.value })}>
          <option value="">Mọi người thực hiện</option>
          {data?.actors.map((actor) => (
            <option key={actor.id} value={actor.id}>{actor.code ? `${actor.code} – ${actor.name}` : actor.name}</option>
          ))}
        </select>
        <select className="price-input" aria-label="Lọc theo loại hành động" value={query.action} onChange={(e) => apply({ haction: e.target.value })}>
          <option value="">Mọi hành động</option>
          {ACTIONS.map((action) => (
            <option key={action.value} value={action.value}>{action.label}</option>
          ))}
        </select>
        {filtered && (
          <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
        )}
      </div>
      {dateError && <p className="area-inline-error" role="alert">{dateError}</p>}

      {state.status === 'loading' && <p className="area-loading">Đang tải nhật ký…</p>}
      {state.status === 'error' && (
        <div className="area-empty area-empty--inline area-empty--plain">
          <span className="area-empty__icon area-empty__icon--danger"><Icon name="x-circle" /></span>
          <h3>Không tải được nhật ký</h3>
          <p>Điều kiện lọc được giữ nguyên.</p>
          <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
        </div>
      )}
      {data && data.items.length === 0 && (
        <div className="area-empty area-empty--inline area-empty--plain">
          <span className="area-empty__icon"><Icon name="history" /></span>
          <h3>{filtered ? 'Không có sự kiện đáp ứng điều kiện lọc' : 'Khu vực chưa có sự kiện nào'}</h3>
          {filtered && <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>}
        </div>
      )}
      {data && data.items.length > 0 && (
        <ol className="audit-timeline">
          {data.items.map((event, index) => {
            const tone = ACTIONS.find((a) => a.value === event.action)?.tone ?? 'neutral';
            const lines = changeLines(event);
            return (
              <li key={`${event.at}-${index}`} className={`audit-timeline__item audit-timeline__item--${tone}`}>
                <button type="button" className="audit-timeline__open" onClick={() => setSelected(event)}>
                  <span className="audit-timeline__title">
                    {event.actionLabel}
                    <StatusBadge label={ACTIONS.find((a) => a.value === event.action)?.label ?? event.actionLabel} tone={tone} />
                    {event.inheritedFrom && <StatusBadge label={`Theo khu vực cha ${event.inheritedFrom}`} tone="neutral" />}
                  </span>
                  <span className="audit-timeline__meta">
                    {formatDateTime(event.at)} · {event.actorCode ? `${event.actorCode} – ` : ''}{event.actorName}
                  </span>
                  <span className="audit-timeline__detail">
                    {lines[0]}{lines.length > 1 ? ` (+${lines.length - 1} thay đổi)` : ''}
                    {event.reason ? ` · Lý do: ${event.reason}` : ''}
                  </span>
                </button>
              </li>
            );
          })}
        </ol>
      )}
      {data && data.total > 0 && (
        <Pagination
          page={query.page}
          total={data.total}
          size={query.size}
          sizes={SIZES}
          unit="sự kiện"
          onPageChange={(page) => apply({ hpage: String(page) })}
          onSizeChange={(size) => apply({ hsize: String(size) })}
        />
      )}

      {selected && (
        <Dialog
          title={`${selected.actionLabel} · ${formatDateTime(selected.at)}`}
          description={`${selected.actorCode ? `${selected.actorCode} – ` : ''}${selected.actorName}`}
          icon="history"
          tone="info"
          width={560}
          onClose={() => setSelected(null)}
          actions={<Button variant="secondary" onClick={() => setSelected(null)}>Đóng</Button>}
        >
          {selected.inheritedFrom && <p>Theo khu vực cha {selected.inheritedFrom}.</p>}
          <ul className="area-history-changes">
            {changeLines(selected).map((line) => (
              <li key={line}>{line}</li>
            ))}
          </ul>
          {selected.detail && selected.changes.length > 0 && <p>{selected.detail}</p>}
          <p>Lý do: {selected.reason ?? '—'}</p>
        </Dialog>
      )}
    </section>
  );
}
