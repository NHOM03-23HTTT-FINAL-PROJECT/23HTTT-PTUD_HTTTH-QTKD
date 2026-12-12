import { useEffect, useState } from 'react';
import { useLocation, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/lib/http/client';
import { formatDate } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { exportAreaHistory, fetchAreaHistory } from '../api/areaHistoryApi';
import type { Area, AreaHistoryAction, AreaHistoryEvent, AreaHistoryPage, AreaHistoryQuery } from '../types/area';
import { ReportExportDialog, type ReportFormat } from './ReportExportDialog';

const ACTIONS: { value: AreaHistoryAction; label: string }[] = [
  { value: 'create', label: 'Tạo mới' },
  { value: 'update', label: 'Cập nhật' },
  { value: 'parent', label: 'Đổi phân cấp' },
  { value: 'suspend', label: 'Tạm ngưng' },
  { value: 'reactivate', label: 'Kích hoạt lại' },
  { value: 'services', label: 'Gán dịch vụ' },
  { value: 'staff', label: 'Phân công nhân sự' },
];
const EDIT = { label: 'Chỉnh sửa', tone: 'info' } as const;
const STATUS = { label: 'Đổi trạng thái', tone: 'warning' } as const;
const LINKS = { label: 'Nhân sự & dịch vụ', tone: 'accent' } as const;
const CATEGORY: Record<AreaHistoryAction, { label: string; tone: BadgeTone }> = {
  create: { label: 'Tạo mới', tone: 'neutral' },
  update: EDIT,
  parent: EDIT,
  suspend: STATUS,
  reactivate: STATUS,
  services: LINKS,
  staff: LINKS,
};
const SIZES = [10, 20, 50] as const;
const NO_FILTER = { hfrom: '', hto: '', hactor: '', haction: '' };

type State = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; data: AreaHistoryPage };

const historyDate = new Intl.DateTimeFormat('sv-SE', {
  year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit',
  timeZone: 'Asia/Ho_Chi_Minh',
});

function actorLine(event: AreaHistoryEvent) {
  return [historyDate.format(new Date(event.at)), event.actorCode, event.actorName].filter(Boolean).join(' · ');
}

/** Các dòng gạch đầu dòng dưới mỗi sự kiện; dòng trạng thái hiển thị riêng. */
function changeLines(event: AreaHistoryEvent): string[] {
  const lines = event.beforeMissing ? ['Không có dữ liệu trước thay đổi'] : event.changes.map((c) => `${c.label}: ${c.before ?? '(trống)'} → ${c.after ?? '(trống)'}`);
  if (event.inheritedFrom) lines.unshift(`Theo khu vực cha ${event.inheritedFrom}`);
  if (lines.length === 0 && !event.statusBefore && event.detail) lines.push(event.detail);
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
  const [exporting, setExporting] = useState(false);
  const dateError = query.from && query.to && query.from > query.to ? 'Từ ngày phải trước Đến ngày.' : '';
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

  async function download(format: ReportFormat) {
    await exportAreaHistory(area.code, format, { from: applied.from, to: applied.to, actorId: applied.actorId, action: applied.action });
    showToast({ title: 'Đã xuất báo cáo', description: `Lịch sử biến động ${area.code} (.${format}).` });
  }

  if (state.status === 'forbidden')
    return (
      <Alert tone="warning" title="Bạn không có quyền xem lịch sử biến động">
        Chỉ Trưởng phòng Khai thác và Ban Giám đốc được xem nhật ký kiểm toán khu vực.
      </Alert>
    );

  const data = state.status === 'ok' ? state.data : null;
  const filtered = !!(query.from || query.to || query.actorId || query.action);
  const actionLabel = ACTIONS.find((a) => a.value === query.action)?.label;

  return (
    <section className="area-card">
      <div className="area-card__heading-row">
        <div className="area-card__heading">
          <h2>Lịch sử biến động{data ? ` (${data.totalUnfiltered})` : ''}</h2>
          <p>Dòng thời gian từ khi khởi tạo · mới nhất trước · chỉ xem, không sửa hay xóa</p>
        </div>
        <Button variant="secondary" disabled={!data} onClick={() => setExporting(true)}>Xuất báo cáo</Button>
      </div>

      <div className="area-report-filter">
        <label className="area-field">
          <span>Từ ngày</span>
          <input className="price-input" type="date" value={query.from} aria-invalid={!!dateError} onChange={(e) => apply({ hfrom: e.target.value })} />
          {dateError && <small className="area-inline-error" role="alert">{dateError}</small>}
        </label>
        <label className="area-field">
          <span>Đến ngày</span>
          <input className="price-input" type="date" value={query.to} onChange={(e) => apply({ hto: e.target.value })} />
        </label>
        <label className="area-field">
          <span>Người thực hiện</span>
          <select className="price-input" value={query.actorId} onChange={(e) => apply({ hactor: e.target.value })}>
            <option value="">Tất cả</option>
            {data?.actors.map((actor) => (
              <option key={actor.id} value={actor.id}>{actor.code ? `${actor.code} – ${actor.name}` : actor.name}</option>
            ))}
          </select>
        </label>
        <label className="area-field">
          <span>Loại hành động</span>
          <select className="price-input" value={query.action} onChange={(e) => apply({ haction: e.target.value })}>
            <option value="">Tất cả</option>
            {ACTIONS.map((action) => (
              <option key={action.value} value={action.value}>{action.label}</option>
            ))}
          </select>
        </label>
        {filtered && (
          <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
        )}
      </div>

      {state.status === 'loading' && <p className="area-loading">Đang tải nhật ký…</p>}
      {state.status === 'error' && (
        <Alert tone="danger" title="Không tải được nhật ký"
          action={<button type="button" className="alert__link" onClick={() => setAttempt((n) => n + 1)}>Tải lại</button>}>
          Điều kiện lọc được giữ nguyên.
        </Alert>
      )}
      {data && data.items.length === 0 && (filtered ? (
        <Alert tone="info" title="Không có sự kiện đáp ứng điều kiện lọc"
          action={<button type="button" className="alert__link" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>}>
          {dateError ? 'Điều kiện thời gian chưa được áp dụng do không hợp lệ.' : 'Bỏ bớt điều kiện hoặc chọn khoảng thời gian khác.'}
        </Alert>
      ) : (
        <Alert tone="info" title="Khu vực chưa có sự kiện nào" />
      ))}
      {data && data.items.length > 0 && (
        <ol className="audit-timeline">
          {data.items.map((event, index) => {
            const category = CATEGORY[event.action];
            return (
              <li key={`${event.at}-${index}`} className={`audit-timeline__item audit-timeline__item--${category.tone}`}>
                <button type="button" className="audit-timeline__open" onClick={() => setSelected(event)}>
                  <span className="audit-timeline__title">
                    {event.actionLabel}
                    <StatusBadge label={category.label} tone={category.tone} />
                  </span>
                  <span className="audit-timeline__meta">{actorLine(event)}</span>
                  {event.statusBefore && !event.beforeMissing && (
                    <span className="audit-timeline__detail">Trạng thái: {event.statusBefore} → {event.statusAfter}</span>
                  )}
                  {changeLines(event).map((line) => (
                    <span key={line} className="audit-timeline__detail">• {line}</span>
                  ))}
                  {event.reason && <span className="audit-timeline__detail audit-timeline__reason">Lý do: {event.reason}</span>}
                </button>
              </li>
            );
          })}
        </ol>
      )}
      {data && data.total === 0 && data.totalUnfiltered > 0 && (
        <footer className="area-card__footer">Hiển thị 0 / {data.totalUnfiltered} sự kiện</footer>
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
          title={`${selected.actionLabel} · ${historyDate.format(new Date(selected.at))}`}
          description={[selected.actorCode, selected.actorName, selected.reason && `Lý do: ${selected.reason}`].filter(Boolean).join(' · ')}
          width={640}
          onClose={() => setSelected(null)}
          actions={<Button variant="secondary" onClick={() => setSelected(null)}>Đóng</Button>}
        >
          {selected.changes.length > 0 || selected.statusBefore ? (
            <table className="lookup-table lookup-table--static area-history-changes">
              <thead>
                <tr><th scope="col">Trường</th><th scope="col">Giá trị cũ</th><th scope="col">Giá trị mới</th></tr>
              </thead>
              <tbody>
                {selected.statusBefore && (
                  <tr><td>Trạng thái</td><td>{selected.beforeMissing ? '—' : selected.statusBefore}</td><td>{selected.statusAfter}</td></tr>
                )}
                {selected.changes.map((c) => (
                  <tr key={c.field}><td>{c.label}</td><td>{selected.beforeMissing ? '—' : c.before ?? '(trống)'}</td><td>{c.after ?? '(trống)'}</td></tr>
                ))}
              </tbody>
            </table>
          ) : (
            <p>{selected.detail ?? 'Không có trường nào thay đổi.'}</p>
          )}
          {selected.inheritedFrom && <p>Theo khu vực cha {selected.inheritedFrom}.</p>}
          {selected.beforeMissing && <p>Không có dữ liệu trước thay đổi.</p>}
        </Dialog>
      )}

      {exporting && (
        <ReportExportDialog
          title="Xuất lịch sử biến động"
          summary={[area.code, applied.from || applied.to ? `${applied.from ? formatDate(applied.from) : '…'} – ${applied.to ? formatDate(applied.to) : '…'}` : 'toàn bộ thời gian',
            actionLabel ?? 'tất cả hành động'].join(' · ')}
          onExport={download}
          onClose={() => setExporting(false)}
        />
      )}
    </section>
  );
}
