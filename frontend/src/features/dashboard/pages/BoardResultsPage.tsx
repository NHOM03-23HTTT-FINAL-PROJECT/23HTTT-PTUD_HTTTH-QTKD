import { useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth, type CurrentUser } from '@/app/providers/AuthProvider';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { ContractStatus } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import '@/features/contracts/pages/Contracts.css';
import { PRICE_LIST_STATUS_BADGE } from '@/features/pricing/utils/priceListPresentation';
import { formatDateTime } from '@/utils/format';
import { boardDashboardApi, type BoardDecision, type BoardResultHistoryItem } from '../api/boardDashboardApi';
import { WorkspaceNotices, useWorkspaceData } from '../components/WorkQueue';
import { CodeLink, Stack } from '../components/workspaceShared';

const DECISION: Record<BoardDecision, { label: string; tone: BadgeTone }> = {
  Approve: { label: 'Đã phê duyệt', tone: 'success' },
  RequestRevision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Reject: { label: 'Từ chối', tone: 'danger' },
};

const PAYMENT_STATUS_BADGE: Record<string, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Dự thảo', tone: 'neutral' },
  Calculated: { label: 'Đã tính tiền', tone: 'info' },
  Reconciled: { label: 'Đã đối soát', tone: 'info' },
  Submitted: { label: 'Chờ duyệt', tone: 'warning' },
  Approved: { label: 'Đã duyệt', tone: 'success' },
  Signing: { label: 'Đang ký', tone: 'info' },
  Signed: { label: 'Đã ký', tone: 'info' },
  Issued: { label: 'Đã phát hành', tone: 'success' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Revision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Cancelled: { label: 'Đã hủy', tone: 'neutral' },
};

type Filter = { value: string; label: string; match: (row: BoardResultHistoryItem) => boolean };

const TYPE_FILTERS: Filter[] = [
  { value: 'document', label: 'Hợp đồng và phụ lục', match: (row) => row.recordType === 'Contract' || row.recordType === 'Appendix' },
  { value: 'PriceList', label: 'Bảng giá', match: (row) => row.recordType === 'PriceList' },
  { value: 'PaymentStatement', label: 'Bảng thanh toán', match: (row) => row.recordType === 'PaymentStatement' },
];

const RESULT_FILTERS: Filter[] = [
  { value: 'Approve', label: DECISION.Approve.label, match: (row) => row.decision === 'Approve' },
  { value: 'open', label: 'Đang yêu cầu sửa hoặc bị từ chối', match: (row) => row.stillOpen },
  { value: 'RequestRevision', label: DECISION.RequestRevision.label, match: (row) => row.decision === 'RequestRevision' },
  { value: 'Reject', label: DECISION.Reject.label, match: (row) => row.decision === 'Reject' },
];

const vietnamMonth = (time: number) => new Date(time + 7 * 3_600_000).toISOString().slice(0, 7);

const PERIOD_FILTERS: Filter[] = [
  { value: 'month', label: 'Tháng này', match: (row) => vietnamMonth(Date.parse(row.decidedAt)) === vietnamMonth(Date.now()) },
];

const FILTERS = [
  { key: 'type', label: 'Loại hồ sơ', all: 'Tất cả loại hồ sơ', options: TYPE_FILTERS },
  { key: 'result', label: 'Kết quả', all: 'Tất cả kết quả', options: RESULT_FILTERS },
  { key: 'period', label: 'Thời gian', all: 'Mọi thời gian', options: PERIOD_FILTERS },
];

function recordPath(row: BoardResultHistoryItem): string | null {
  if (row.recordType === 'PaymentStatement') return null;
  if (row.recordType === 'PriceList') return ROUTES.priceListDetail(row.recordCode);
  return row.recordType === 'Appendix' ? ROUTES.appendixDetail(row.recordCode) : ROUTES.contractDetail(row.recordCode);
}

function statusBadge(row: BoardResultHistoryItem): { label: string; tone: BadgeTone } {
  const badge = row.recordType === 'PriceList' ? PRICE_LIST_STATUS_BADGE[row.status]
    : row.recordType === 'PaymentStatement' ? PAYMENT_STATUS_BADGE[row.status]
    : CONTRACT_STATUS_BADGE[row.status as ContractStatus];
  return badge ?? { label: row.status, tone: 'neutral' };
}

const COLUMNS: Column<BoardResultHistoryItem>[] = [
  {
    key: 'code',
    header: 'Mã hồ sơ',
    width: 170,
    render: (row) => {
      const to = recordPath(row);
      return to ? <CodeLink code={row.code} to={to} /> : <span className="cell-code">{row.code}</span>;
    },
  },
  { key: 'type', header: 'Loại hồ sơ', width: 130, render: (row) => row.recordLabel },
  { key: 'title', header: 'Hồ sơ · khách hàng', render: (row) => <Stack primary={row.title} secondary={row.customer} /> },
  {
    key: 'decision',
    header: 'Quyết định của tôi',
    width: 220,
    render: (row) => (
      <div className="cell-stack">
        <StatusBadge {...DECISION[row.decision]} />
        <span className="cell-stack__secondary">{formatDateTime(row.decidedAt)}</span>
        {row.comment && <span className="cell-stack__secondary">{row.comment}</span>}
      </div>
    ),
  },
  { key: 'round', header: 'Lượt duyệt', width: 100, render: (row) => `Lượt ${row.roundNo}` },
  { key: 'status', header: 'Trạng thái hiện tại', width: 170, render: (row) => <StatusBadge {...statusBadge(row)} /> },
];

function Results({ user }: { user: CurrentUser }) {
  const load = useCallback((signal: AbortSignal) => boardDashboardApi.results(signal), []);
  const { state, reload } = useWorkspaceData(user, load);
  const [params, setParams] = useSearchParams();
  const selected = FILTERS.map((filter) => filter.options.find((option) => option.value === params.get(filter.key)));
  const rows = state.kind === 'ready' ? state.data.filter((row) => selected.every((option) => !option || option.match(row))) : [];

  function select(key: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    setParams(next, { replace: true });
  }

  return (
    <>
      <form className="contract-filters" onSubmit={(event) => event.preventDefault()}>
        {FILTERS.map((filter, index) => (
          <label key={filter.key} className="contract-filters__select">
            <span className="visually-hidden">{filter.label}</span>
            <select value={selected[index]?.value ?? ''} onChange={(event) => select(filter.key, event.target.value)}>
              <option value="">{filter.all}</option>
              {filter.options.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </label>
        ))}
      </form>
      <WorkspaceNotices state={state} onRetry={reload} />
      {state.kind === 'ready' && (
        <section className="contract-results">
          <div className="contract-results__header"><h2>{rows.length} quyết định</h2><p>Chỉ gồm quyết định do chính bạn ghi nhận.</p></div>
          <DataTable openRowLink columns={COLUMNS} rows={rows} rowKey={(row) => `${row.recordType}:${row.code}:${row.roundNo}`} emptyText="Không có quyết định phù hợp bộ lọc." />
        </section>
      )}
    </>
  );
}

/** Mỗi dòng là một quyết định phê duyệt, gồm cả các lượt duyệt trước. */
export function BoardResultsPage() {
  const { user } = useAuth();
  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span>Phê duyệt</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Đã phê duyệt</span></nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Hồ sơ đã quyết định</h1>
          <p>Mỗi dòng là một quyết định phê duyệt bạn đã ghi nhận, gồm cả các lượt duyệt trước.</p>
        </div>
      </div>
      {user && <Results user={user} />}
    </>
  );
}
