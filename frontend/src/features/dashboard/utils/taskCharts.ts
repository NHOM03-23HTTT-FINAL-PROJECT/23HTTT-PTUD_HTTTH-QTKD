const MAX_SLICES = 4;
const MONTHS = 6;
const VIETNAM_OFFSET = 7 * 3_600_000;

export type Slice = { label: string; count: number };

export function typeSlices(rows: { recordType: string; recordLabel: string }[]): Slice[] {
  const byType = new Map<string, Slice>();
  for (const row of rows) {
    const slice = byType.get(row.recordType) ?? { label: row.recordLabel, count: 0 };
    slice.count += 1;
    byType.set(row.recordType, slice);
  }
  const sorted = [...byType.values()].sort((a, b) => b.count - a.count);
  if (sorted.length <= MAX_SLICES) return sorted;
  const rest = sorted.slice(MAX_SLICES - 1).reduce((sum, slice) => sum + slice.count, 0);
  return [...sorted.slice(0, MAX_SLICES - 1), { label: 'Khác', count: rest }];
}

/** [hôm nay, 1–2 ngày, từ 3 ngày] */
export function waitBuckets(rows: { waitDays: number }[]): [number, number, number] {
  const buckets: [number, number, number] = [0, 0, 0];
  for (const { waitDays } of rows) buckets[waitDays === 0 ? 0 : waitDays < 3 ? 1 : 2] += 1;
  return buckets;
}

export type MonthDecisions = { month: string; approve: number; revise: number; reject: number };

const vietnamMonth = (time: number) => new Date(time + VIETNAM_OFFSET).toISOString().slice(0, 7);

export function monthlyDecisions(rows: { decision: string; decidedAt: string }[], now: number): MonthDecisions[] {
  const [year, month] = vietnamMonth(now).split('-').map(Number);
  const months = Array.from({ length: MONTHS }, (_, index) => ({
    month: new Date(Date.UTC(year, month - MONTHS + index, 1)).toISOString().slice(0, 7),
    approve: 0, revise: 0, reject: 0,
  }));
  for (const row of rows) {
    const target = months.find((item) => item.month === vietnamMonth(Date.parse(row.decidedAt)));
    if (!target) continue;
    if (row.decision === 'Approve') target.approve += 1;
    else if (row.decision === 'RequestRevision') target.revise += 1;
    else target.reject += 1;
  }
  return months;
}
