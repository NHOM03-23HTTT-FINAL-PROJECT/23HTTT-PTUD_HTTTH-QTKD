import type { ReactNode } from 'react';
import type { WorkTask } from '../types/workQueue';
import { typeSlices, waitBuckets, type Slice } from '../utils/taskCharts';
import './TaskCharts.css';

const SHADES = ['#152238', '#4a6084', '#a98a5b', '#cfc4ae'];
const WAIT_LABELS = ['Hôm nay', '1–2 ngày', 'Từ 3 ngày'];

export function TypeDonut({ slices }: { slices: Slice[] }) {
  const total = slices.reduce((sum, slice) => sum + slice.count, 0);
  let offset = 0;
  return (
    <section className="card task-chart">
      <h2 className="card-title">Theo loại hồ sơ</h2>
      {total === 0 ? <p className="task-chart__empty">Không có việc</p> : (
        <div className="task-chart__donut">
          <svg viewBox="0 0 120 120" role="img" aria-label={slices.map((slice) => `${slice.label}: ${slice.count}`).join(', ')}>
            {slices.map((slice, index) => {
              const length = slice.count * 100 / total;
              const start = offset;
              offset += length;
              return (
                <circle key={slice.label} cx="60" cy="60" r="46" fill="none" stroke={SHADES[index]} strokeWidth="14" pathLength="100"
                  strokeDasharray={`${slices.length > 1 ? Math.max(0.5, length - 0.7) : 100} 100`} strokeDashoffset={-start}
                  transform="rotate(-90 60 60)"><title>{`${slice.label}: ${slice.count}`}</title></circle>
              );
            })}
            <text x="60" y="68" textAnchor="middle">{total}</text>
          </svg>
          <ul>{slices.map((slice, index) => (
            <li key={slice.label}><i style={{ background: SHADES[index] }} /><span>{slice.label}</span><strong>{slice.count}</strong></li>
          ))}</ul>
        </div>
      )}
    </section>
  );
}

function WaitBars({ counts }: { counts: number[] }) {
  const max = Math.max(1, ...counts);
  return (
    <section className="card task-chart">
      <h2 className="card-title">Thời gian chờ</h2>
      {counts.every((count) => count === 0) ? <p className="task-chart__empty">Không có việc</p> : (
        <ul className="task-chart__bars">{counts.map((count, index) => (
          <li key={WAIT_LABELS[index]}>
            <span>{WAIT_LABELS[index]}</span>
            <span className="task-chart__track"><i className={index === 2 ? 'task-chart__bar--late' : undefined} style={{ width: `${count * 100 / max}%` }} /></span>
            <strong>{count}</strong>
          </li>
        ))}</ul>
      )}
    </section>
  );
}

/** Thẻ việc cần làm đặt cạnh hai biểu đồ tóm tắt các việc đang tồn. */
export function TodoOverview({ tasks, children }: { tasks: WorkTask[]; children: ReactNode }) {
  return (
    <div className="todo-overview">
      {children}
      <TypeDonut slices={typeSlices(tasks)} />
      <WaitBars counts={waitBuckets(tasks)} />
    </div>
  );
}
