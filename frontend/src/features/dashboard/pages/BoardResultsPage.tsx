import { useCallback } from 'react';
import { FilterResults, ListFilters, SingleChoiceFilter } from '@/components/data-table/ListFilters';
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
  { value: 'TerminationDocument', label: 'Văn bản hủy ngang / chấm dứt', match: row => row.recordType === 'TerminationDocument' },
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
  if (row.recordType === 'PaymentStatement') {
    // Lịch sử cũ chỉ trả mã hợp đồng và kỳ, không có mã bảng thanh toán.
    if (/^BTT-/.test(row.recordCode)) return ROUTES.paymentDetail(row.recordCode);
    const period = /^T(\d{2})\/(\d{4})\s*·/.exec(row.code);
    const params = new URLSearchParams({ search: row.recordCode });
    if (period) params.set('period', `${period[2]}-${period[1]}`);
    return `${ROUTES.paymentLookup}?${params}`;
  }
  if (row.recordType === 'PriceList') return ROUTES.priceListDetail(row.recordCode);
  if (row.recordType === 'TerminationDocument') return ROUTES.contractExit(row.recordCode);
  return row.recordType === 'Appendix' ? ROUTES.appendixDetail(row.recordCode) : ROUTES.contractDetail(row.recordCode);
}

function BoardResultCode({ row }: { row: BoardResultHistoryItem }) {
  const { can } = useAuth();
  const allowed = row.recordType === 'PaymentStatement' ? can('payments.view')
    : row.recordType === 'PriceList' ? can('prices.view') : can('contracts.view');
  const to = allowed ? recordPath(row) : null;
  return to ? <CodeLink code={row.code} to={to} /> : <span className="cell-code">{row.code}</span>;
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
    render: row => <BoardResultCode row={row} />,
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

export function BoardResultsList({ user }: { user: CurrentUser }) {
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
      <ListFilters search={null}>
        {FILTERS.map((filter, index) => (
          <SingleChoiceFilter key={filter.key} label={filter.label} value={selected[index]?.value ?? ''}
            options={[{ value: '', label: filter.all }, ...filter.options.map((option) => ({ value: option.value, label: option.label }))]}
            onChange={(value) => select(filter.key, value)} />
        ))}
      </ListFilters>
      <WorkspaceNotices state={state} onRetry={reload} />
      {state.kind === 'ready' && (
        <FilterResults total={rows.length} onClearAll={() => { const next = new URLSearchParams(params); FILTERS.forEach((filter) => next.delete(filter.key)); setParams(next, { replace: true }); }}
          chips={FILTERS.flatMap((filter, index) => selected[index] ? [{ key: filter.key, label: `${filter.label}: ${selected[index]!.label}`, clear: () => select(filter.key, '') }] : [])}>
          <DataTable key={JSON.stringify(selected.map(option => option?.value))} openRowLink pageSize={10}
            columns={COLUMNS} rows={rows} rowKey={(row) => `${row.recordType}:${row.code}:${row.roundNo}:${row.decidedAt}`} emptyText="Không có quyết định phù hợp bộ lọc." />
        </FilterResults>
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
        </div>
      </div>
      {user && <BoardResultsList user={user} />}
    </>
  );
}
