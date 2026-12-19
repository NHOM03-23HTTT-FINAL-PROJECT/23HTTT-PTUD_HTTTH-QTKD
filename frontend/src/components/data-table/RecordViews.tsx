import type { ReactNode } from 'react';
import { Button, ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import './RecordViews.css';

export function StatisticTabs<Key extends string>({ label, selected, items, onSelect }: {
  label: string;
  selected: Key | undefined;
  items: readonly { value: Key; label: string; count?: number }[];
  onSelect: (value: Key) => void;
}) {
  return <div className="statistic-tabs" role="group" aria-label={label}>
    {items.map(item => <button key={item.value} type="button" aria-pressed={selected === item.value}
      onClick={() => onSelect(item.value)}>
      <span>{item.label}</span>{item.count !== undefined && <strong>{item.count.toLocaleString('vi-VN')}</strong>}
    </button>)}
  </div>;
}

type PreviewField = readonly [string, ReactNode];

export function QuickPreview({ title, name, code, to, fields = [], sections, badge, meta, onClose }: {
  title: string;
  name: string;
  code: string;
  to: string;
  fields?: readonly PreviewField[];
  /** Grouped fields; a field marked `wide` spans both columns. */
  sections?: readonly { title: string; fields: readonly (PreviewField | readonly [string, ReactNode, 'wide'])[] }[];
  badge?: ReactNode;
  meta?: ReactNode;
  onClose: () => void;
}) {
  return <aside className="record-preview" aria-label={title}>
    <header><h2>{title}</h2><Button variant="ghost" className="btn--icon" title="Đóng xem nhanh" aria-label="Đóng xem nhanh" onClick={onClose}><Icon name="x" size={16} /></Button></header>
    <div aria-live="polite">
      <div className="record-preview__hero">
        <h3>{name}</h3>
        <p className="record-preview__code">{code}{meta && <span>{meta}</span>}</p>
        {badge}
      </div>
      {fields.length > 0 && <dl>{fields.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value ?? '—'}</dd></div>)}</dl>}
      {sections?.map(section => <section key={section.title} className="record-preview__section">
        <h4>{section.title}</h4>
        <dl className="record-preview__grid">{section.fields.map(([label, value, wide]) =>
          <div key={label} className={wide ? 'record-preview__wide' : undefined}><dt>{label}</dt><dd>{value ?? '—'}</dd></div>)}</dl>
      </section>)}
    </div>
    <ButtonLink to={to} variant="secondary" className="record-preview__action">Chi tiết</ButtonLink>
  </aside>;
}

export function groupRecords<Row>(rows: readonly Row[], groupBy: (row: Row) => string) {
  const groups = new Map<string, Row[]>();
  for (const row of rows) {
    const key = groupBy(row);
    const group = groups.get(key);
    if (group) group.push(row);
    else groups.set(key, [row]);
  }
  return Array.from(groups, ([key, items]) => ({ key, items }));
}

export function SegmentedProgress({ steps }: { steps: readonly boolean[] }) {
  const count = steps.filter(Boolean).length;
  return <div className="record-progress">
    <div className="record-progress__segments" aria-hidden="true">
      {steps.map((done, index) => <span key={index} data-complete={done} />)}
    </div>
    <small>{count}/{steps.length} bước hoàn tất</small>
  </div>;
}

export function RecordAvatar({ name }: { name: string }) {
  const initials = name.trim().split(/\s+/).slice(-2).map(part => part[0]).join('').toLocaleUpperCase('vi');
  return <span className="record-person"><span aria-hidden="true">{initials}</span>{name}</span>;
}
