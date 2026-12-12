import type { TableSort } from './DataTable';
const collator = new Intl.Collator('vi', { numeric: true, sensitivity: 'base' });

export function sortRows<Row>(rows: Row[], sort: TableSort | undefined, keys: Record<string, (row: Row) => string | number | null | undefined>) {
  if (!sort || !keys[sort.key]) return rows;
  const value = keys[sort.key];
  return [...rows].sort((left, right) => {
    const a = value(left), b = value(right);
    const order = typeof a === 'number' && typeof b === 'number' ? a - b : collator.compare(String(a ?? ''), String(b ?? ''));
    return sort.descending ? -order : order;
  });
}
