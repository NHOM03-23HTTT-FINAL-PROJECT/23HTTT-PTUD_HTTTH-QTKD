import { useEffect, useState } from 'react';
import { boardDashboardApi, type BoardResultHistoryItem } from '../api/boardDashboardApi';
import { monthlyDecisions } from '../utils/taskCharts';
import { LOADING, type LoadState } from './workspaceShared';
import './TaskCharts.css';

const SERIES = [
  { key: 'approve', label: 'Phê duyệt', color: 'var(--status-success)' },
  { key: 'revise', label: 'Yêu cầu sửa', color: 'var(--status-warning)' },
  { key: 'reject', label: 'Từ chối', color: 'var(--status-danger)' },
] as const;

export function DecisionTrendCard() {
  const [state, setState] = useState<LoadState<BoardResultHistoryItem[]>>(LOADING);

  useEffect(() => {
    const controller = new AbortController();
    boardDashboardApi.results(controller.signal)
      .then((data) => setState({ kind: 'ready', data }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, []);

  const months = state.kind === 'ready' ? monthlyDecisions(state.data, Date.now()) : [];
  const totals = months.map((month) => month.approve + month.revise + month.reject);
  const max = Math.max(1, ...totals);

  return (
    <section className="card task-chart">
      <h2 className="card-title">Quyết định của tôi trong 6 tháng</h2>
      {state.kind !== 'ready' ? <p className="task-chart__empty">{state.kind === 'error' ? 'Không tải được dữ liệu' : 'Đang tải…'}</p>
        : totals.every((total) => total === 0) ? <p className="task-chart__empty">Chưa có quyết định</p> : (
          <>
            <ol className="decision-trend">{months.map((month, index) => {
              const label = `${month.month.slice(5)}/${month.month.slice(0, 4)}`;
              const detail = SERIES.map((series) => `${series.label} ${month[series.key]}`).join(', ');
              return (
                <li key={month.month} title={`${label}: ${detail}`} aria-label={`${label}: ${detail}`}>
                  <strong>{totals[index]}</strong>
                  <span className="decision-trend__bar">{SERIES.map((series) => month[series.key] > 0 && (
                    <i key={series.key} style={{ height: `${month[series.key] * 100 / max}%`, background: series.color }} />
                  ))}</span>
                  <span>T{Number(month.month.slice(5))}</span>
                </li>
              );
            })}</ol>
            <ul className="decision-trend__legend">{SERIES.map((series) => <li key={series.key}><i style={{ background: series.color }} />{series.label}</li>)}</ul>
          </>
        )}
    </section>
  );
}
