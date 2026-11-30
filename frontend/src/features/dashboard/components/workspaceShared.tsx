import { Link } from 'react-router-dom';
import { formatDateTime } from '@/utils/format';

export function CodeLink({ code, to }: { code: string; to: string }) {
  return (
    <Link to={to} className="cell-code">
      {code}
    </Link>
  );
}

export function Stack({ primary, secondary }: { primary: string; secondary: string }) {
  return (
    <div className="cell-stack">
      <span className="cell-stack__primary">{primary}</span>
      <span className="cell-stack__secondary">{secondary}</span>
    </div>
  );
}

export function documentBreakdown(rows: { recordType: string }[]): string {
  const count = (type: string) => rows.filter((row) => row.recordType === type).length;
  return `${count('Contract')} hợp đồng · ${count('Appendix')} phụ lục`;
}

/* ---------- 05.1 · Kinh doanh ---------- */

export type LoadState<T> =
  | { kind: 'loading' }
  | { kind: 'ready'; data: T }
  | { kind: 'error' };

export const LOADING = { kind: 'loading' } as const;

export function waitingDays(value: string): number {
  return Math.max(0, Math.floor((Date.now() - Date.parse(value)) / 86_400_000));
}

/** Số ngày hồ sơ đã chờ; từ 3 ngày trở lên được làm nổi để biết việc nào cần làm trước. */
export function WaitBadge({ since }: { since: string }) {
  const days = waitingDays(since);
  return (
    <span className={days >= 3 ? 'wait-badge wait-badge--late' : 'wait-badge'} title={formatDateTime(since)}>
      {days === 0 ? 'Hôm nay' : `${days} ngày`}
    </span>
  );
}
