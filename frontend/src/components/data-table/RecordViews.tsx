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
