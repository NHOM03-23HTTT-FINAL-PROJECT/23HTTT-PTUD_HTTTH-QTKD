import { useEffect, useState, type ReactNode } from 'react';
import { FilterResults, type FilterChip } from '@/components/data-table/ListFilters';
import { Link } from 'react-router-dom';
import { DataTable, type DataTableProps } from '@/components/data-table/DataTable';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Icon, type IconName } from '@/components/icon/Icon';
import { formatDate, formatDateTime, formatTime } from '@/utils/format';
import './WorkflowUi.css';

export function WorkflowHeader({ parent, section, title, current, badges, actions }: {
  parent?: string; section: string; title: string; current?: string; badges?: ReactNode; actions?: ReactNode;
}) {
  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn">
      {parent ? <Link to={parent}>{section}</Link> : <span>{section}</span>}
      <span className="breadcrumb__separator" aria-hidden>/</span>
      <span className="breadcrumb__current" aria-current="page">{current ?? title}</span>
    </nav>
    <header className="page-header sprint-header">
      <div className="page-header__title">{badges ? <div className="detail-title"><h1>{title}</h1>{badges}</div> : <h1>{title}</h1>}</div>
      {actions && <div className="page-header__actions">{actions}</div>}
    </header>
  </>;
}

export function WorkflowCard({ title, children, aside }: { title: string; children: ReactNode; aside?: ReactNode }) {
  return <section className="qtkd:s3-card qtkd:s3-card-border sprint-card">
    <div className="qtkd:s3-card-body sprint-card__body">
      <header className="sprint-card__header"><h2 className="qtkd:s3-card-title">{title}</h2>{aside}</header>
      {children}
    </div>
  </section>;
}

export function DetailLayout({ main, side }: { main: ReactNode; side?: ReactNode }) {
  return <div className={side ? 'detail-layout' : 'detail-layout detail-layout--single'}>
    <div className="detail-layout__main">{main}</div>
    {side && <aside className="detail-layout__side">{side}</aside>}
  </div>;
}

export type DetailTab = { key: string; label: string; count?: number };

export function DetailTabs({ tabs, active, onChange, label }: { tabs: DetailTab[]; active: string; onChange: (key: string) => void; label: string }) {
  return <div className="detail-tabs" role="tablist" aria-label={label}>
    {tabs.map((tab) => <button key={tab.key} type="button" role="tab" aria-selected={tab.key === active}
      className="detail-tabs__tab" onClick={() => onChange(tab.key)}>
      {tab.label}{tab.count !== undefined && <span className="detail-tabs__count">({tab.count})</span>}
    </button>)}
  </div>;
}

export type ActivityItem = { at: string; title: string; actor?: string | null; change?: ReactNode; note?: string | null; icon?: IconName };

export function ActivityTimeline({ items, limit = 5 }: { items: ActivityItem[]; limit?: number }) {
  const [all, setAll] = useState(false);
  if (items.length === 0) return <p className="sprint-muted">Chưa có sự kiện xử lý.</p>;
  const sorted = [...items].sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
  const shown = all ? sorted : sorted.slice(0, limit);
  return <div className="activity-timeline">
    <ol>{shown.map((item, index) => {
      const day = formatDate(item.at);
      return <li key={`${item.at}-${index}`}>
        {(index === 0 || formatDate(shown[index - 1].at) !== day) && <p className="activity-timeline__day">{day}</p>}
        <div className="activity-timeline__item">
          <span className="activity-timeline__node"><Icon name={item.icon ?? 'check'} size={12} /></span>
          <div className="activity-timeline__body">
            <div className="activity-timeline__head">
              <strong>{item.title}</strong>
              <time dateTime={item.at} title={formatDateTime(item.at)}>{formatTime(item.at)}</time>
            </div>
            <span className="activity-timeline__actor">{item.actor || 'Hệ thống'}</span>
            {item.change && <p className="activity-timeline__change">{item.change}</p>}
            {item.note && <p>{item.note}</p>}
          </div>
        </div>
      </li>;
    })}</ol>
    {sorted.length > limit && <button type="button" className="activity-timeline__more" aria-expanded={all} onClick={() => setAll(!all)}>
      {all ? 'Thu gọn' : `Xem thêm lịch sử (${sorted.length - limit})`}
    </button>}
  </div>;
}

export function RequestState({ pending, error, retry }: { pending: boolean; error: string; retry: () => void }) {
  if (pending) return <p className="sprint-pending" role="status">Đang tải dữ liệu…</p>;
  if (error) return <Alert tone="danger" title="Không tải được dữ liệu"
    action={<Button variant="secondary" onClick={retry}>Thử lại</Button>}>{error}</Alert>;
  return null;
}

export function WorkflowTable<Row>({ label, ...props }: DataTableProps<Row> & { label: string }) {
  const minWidth = props.columns.reduce((sum, column) => sum + (column.width ?? 100), 32);
  return <div className="sprint-table" role="region" aria-label={label} tabIndex={0}>
    <div style={{ minWidth }}><DataTable {...props} /></div>
  </div>;
}

export type LookupChip = FilterChip;

export function LookupSearch({ value, onSearch, placeholder, filters, onClearAll, canClear, children }: {
  value: string; onSearch: (value: string) => void; placeholder: string; onClearAll: () => void; canClear: boolean; children?: ReactNode;
  filters?: { count: number; open: boolean; toggle: () => void; id: string };
}) {
  const [term, setTerm] = useState(value);
  useEffect(() => setTerm(value), [value]);
  useEffect(() => {
    const next = term.trim();
    if (next === value) return;
    const timer = window.setTimeout(() => onSearch(next), 400);
    return () => window.clearTimeout(timer);
  });
  return <div className="lookup-search" role="search">
    <label className="list-search">
      <Icon name="search" size={16} />
      <input type="search" value={term} maxLength={100} onChange={(event) => setTerm(event.target.value)} aria-label={placeholder} placeholder={placeholder} />
    </label>
    {children}
    {filters && <Button type="button" variant="secondary" aria-expanded={filters.open} aria-controls={filters.id} onClick={filters.toggle}>
      <Icon name="layers" size={16} />Bộ lọc{filters.count > 0 && ` (${filters.count})`}
    </Button>}
    {canClear && <Button type="button" variant="secondary" className="btn--icon" aria-label="Xóa tất cả điều kiện" title="Xóa tất cả điều kiện"
      onClick={() => { setTerm(''); onClearAll(); }}><Icon name="x" size={16} /></Button>}
  </div>;
}

export function LookupResults({ chips, total, children }: { chips: LookupChip[]; total?: number; children: ReactNode }) {
  return <FilterResults chips={chips} total={total}>{children}</FilterResults>;
}

export function MoreList({ items }: { items: string[] }) {
  const [anchor, setAnchor] = useState<DOMRect>();
  if (items.length === 0) return <>—</>;
  if (items.length === 1) return <span className="lookup-more__first" title={items[0]}>{items[0]}</span>;
  const close = () => setAnchor(undefined);
  return <span className="lookup-more"><span className="lookup-more__first" title={items[0]}>{items[0]}</span>
    <button type="button" className="lookup-more__toggle" aria-expanded={Boolean(anchor)} aria-label={`Xem đủ ${items.length} mục`}
      onClick={(event) => { event.stopPropagation(); setAnchor(anchor ? undefined : event.currentTarget.getBoundingClientRect()); }}
      onBlur={close} onKeyDown={(event) => { if (event.key === 'Escape') close(); }}>+{items.length - 1}</button>
    {anchor && <ul className="lookup-more__popover" style={{ top: anchor.bottom + 4, left: Math.min(anchor.left, window.innerWidth - 248) }}>
      {items.map((item) => <li key={item}>{item}</li>)}
    </ul>}
  </span>;
}

export function replaceAll(state: URLSearchParams, key: string, values: string[]) {
  state.delete(key);
  values.forEach((value) => state.append(key, value));
}
