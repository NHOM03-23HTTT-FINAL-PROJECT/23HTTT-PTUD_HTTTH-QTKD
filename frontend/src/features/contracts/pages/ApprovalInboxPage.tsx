import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { legalDashboardApi } from '@/features/dashboard/api/legalDashboardApi';
import { ApiError } from '@/lib/http/client';
import { formatDateTime, formatMoney, todayIso } from '@/utils/format';
import { approvalApi, approvalReviewPath } from '../api/approvalApi';
import { APPROVALS_CHANGED } from '../api/approvalEvents';
import { approvalError, documentDetailPath } from '../utils/approvalReview';
import { ContractActionError, type ApprovalInboxItem, type ApprovalStepKey } from '../types/contract';
import { CONTRACT_STATUS_BADGE, DECISION_LABELS } from '../utils/contractStatus';
import './Contracts.css';
import './ApprovalInbox.css';

const COPY: Record<ApprovalStepKey, { title: string; subtitle: string; action: string; empty: string }> = {
  sales: { title: 'Hồ sơ chờ tôi duyệt', subtitle: 'Hồ sơ đã trình thuộc phạm vi quản lý và được giao cho bạn ở bước Trưởng phòng Kinh doanh.', action: 'Rà soát', empty: 'Không có hồ sơ nào đang chờ bạn rà soát.' },
  legal: { title: 'Hợp đồng chờ rà soát pháp lý', subtitle: 'Hồ sơ đã được Trưởng phòng Kinh doanh chấp thuận và giao cho bạn ở bước Pháp chế.', action: 'Rà soát', empty: 'Không có hồ sơ nào đang chờ rà soát pháp lý.' },
  board: { title: 'Hồ sơ chờ phê duyệt', subtitle: 'Hồ sơ đã được Pháp chế kết luận đạt yêu cầu và giao cho bạn phê duyệt.', action: 'Xem & phê duyệt', empty: 'Không có hồ sơ nào đang chờ phê duyệt.' },
};

const stateLabel = (state: InboxRow['state'], step: ApprovalStepKey) =>
  state === 'reviewing' ? (step === 'board' ? 'Đang phê duyệt' : 'Đang rà soát') : 'Chờ tiếp nhận';

const PAGE_SIZE = 10;
const EFFECTIVITY = [
  { value: 'upcoming', label: 'Chưa đến hiệu lực' },
  { value: 'within', label: 'Trong thời hạn' },
  { value: 'expired', label: 'Đã hết thời hạn' },
];
const RESULTS = [
  { value: 'approve', label: DECISION_LABELS.approve, decisions: ['approve'] },
  { value: 'open', label: 'Đang yêu cầu sửa hoặc bị từ chối', decisions: ['revision', 'reject'] },
  { value: 'revision', label: DECISION_LABELS.revision, decisions: ['revision'] },
  { value: 'reject', label: DECISION_LABELS.reject, decisions: ['reject'] },
];
const PERIODS = [{ value: 'month', label: 'Tháng này' }];
const vietnamMonth = (time: number) => new Date(time + 7 * 3_600_000).toISOString().slice(0, 7);
const SORTS = [
  { value: 'updated-desc', label: 'Cập nhật gần nhất' },
  { value: 'updated-asc', label: 'Cập nhật lâu nhất' },
  { value: 'submitted-desc', label: 'Trình gần nhất' },
];

type InboxRow = Pick<ApprovalInboxItem, 'code' | 'title' | 'customerName' | 'value' | 'status' | 'submittedAt' | 'assignedAt' | 'decidedAt' | 'decision' | 'previousStep'> & {
  reviewId?: string;
  detailCode?: string;
  documentType?: 'contract' | 'appendix' | 'exit';
  state?: 'pending-accept' | 'reviewing';
  areas: string[];
  comment?: string | null;
  stillOpen?: boolean;
  roundNo: number;
  stepOrder: number | undefined;
  stepCount: number;
  submittedByName: string | null;
  updatedAt: string;
  startDate: string | null;
  endDate: string | null;
};
type Load = { kind: 'loading' } | { kind: 'ok'; items: InboxRow[] } | { kind: 'error'; message: string };

function matchesEffectivity(row: InboxRow, filter: string, today: string) {
  if (!filter) return true;
  if (!row.startDate || !row.endDate) return false;
  if (filter === 'upcoming') return today < row.startDate;
  if (filter === 'expired') return today > row.endDate;
  return row.startDate <= today && today <= row.endDate;
}

function InboxSelect({ label, placeholder, value, options, onChange }: {
  label: string;
  placeholder?: string;
  value: string;
  options: { value: string; label: string }[];
  onChange: (value: string) => void;
}) {
  return <label className="approval-inbox__select">
    <span aria-hidden="true">{label}:</span>
    <strong aria-hidden="true">{options.find(option => option.value === value)?.label ?? placeholder}</strong>
    <Icon name="chevron" size={16} />
    <select aria-label={label} value={value} onChange={event => onChange(event.target.value)}>
      {placeholder && <option value="">{placeholder}</option>}
      {options.map(option => <option value={option.value} key={option.value}>{option.label}</option>)}
    </select>
  </label>;
}

/** 07.1 / 08.1 / 09.1 · Hồ sơ được giao tại bước của người dùng; `done` cho danh sách "Đã rà soát". */
export function ApprovalInboxPage({ step, done = false }: { step: ApprovalStepKey; done?: boolean }) {
  const { user } = useAuth();
  const { endSession } = useSession();
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const [params, setParams] = useSearchParams();
  const [keyword, setKeyword] = useState('');
  const [appliedKeyword, setAppliedKeyword] = useState('');
  const [submitter, setSubmitter] = useState('');
  const [area, setArea] = useState('');
  const [effectivity, setEffectivity] = useState('');
  const [sort, setSort] = useState(SORTS[0].value);
  const [requestedPage, setPage] = useState(1);
  const copy = COPY[step];
  // UC-CHUNG-07: thẻ chỉ số mở đúng danh sách con (Chờ tiếp nhận / Đang rà soát) để số đếm khớp số dòng.
  const requestedState = params.get('state');
  const stateFilter = !done && (requestedState === 'pending-accept' || requestedState === 'reviewing') ? requestedState : null;
  const resultFilter = done ? RESULTS.find(item => item.value === params.get('result')) : undefined;
  const thisMonthOnly = done && params.get('period') === 'month';
  const title = done ? 'Hồ sơ đã rà soát' : copy.title;
  useEffect(() => { setPage(1); }, [step, done, stateFilter, resultFilter, thisMonthOnly]);

  useEffect(() => {
    const refresh = () => {
      if (document.visibilityState !== 'hidden') setRetry(value => value + 1);
    };
    window.addEventListener(APPROVALS_CHANGED, refresh);
    window.addEventListener('focus', refresh);
    document.addEventListener('visibilitychange', refresh);
    const timer = window.setInterval(refresh, 30000);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener(APPROVALS_CHANGED, refresh);
      window.removeEventListener('focus', refresh);
      document.removeEventListener('visibilitychange', refresh);
    };
  }, []);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    setLoad({ kind: 'loading' });
    // "Đã rà soát" liệt kê từng lượt kết luận để khớp số trên thẻ, kể cả lượt trước khi hồ sơ được trình lại.
    const request: Promise<InboxRow[]> = done ? legalDashboardApi.conclusions(controller.signal).then(rows => rows.map(r => ({
      ...r, detailCode: r.code, updatedAt: r.decidedAt, assignedAt: undefined, previousStep: undefined,
    }))) : approvalApi.inbox(step, done, controller.signal).then(docs => docs.map(d => {
        const reviewed = d.steps.find(s => s.key === step && s.assigneeId === user.id);
        return { code: d.code || d.id, detailCode: d.code, reviewId: d.id, documentType: d.documentType, title: d.title, customerName: d.customerName,
          value: d.value, status: d.status, submittedAt: d.submittedAt,
          submittedByName: d.submittedByName ?? null,
          updatedAt: d.updatedAt ?? d.submittedAt,
          startDate: d.startDate, endDate: d.endDate,
          assignedAt: reviewed?.assignedAt ?? undefined,
          previousStep: d.steps.find(s => s.order === (reviewed?.order ?? 0) - 1)?.comment ?? undefined,
          areas: (d.services ?? []).map(s => s.area).filter(Boolean),
          roundNo: d.roundNo, stepOrder: reviewed?.order, stepCount: d.steps.length,
          decidedAt: reviewed?.decidedAt ?? undefined, decision: reviewed?.decision ?? undefined,
          state: reviewed?.state === 'reviewing' ? 'reviewing' as const : 'pending-accept' as const };
      }));
    request
      .then((items) => { if (!controller.signal.aborted) setLoad({ kind: 'ok', items }); })
      .catch((error) => {
        if (controller.signal.aborted) return;
        if (error instanceof ContractActionError && error.code === 'SESSION_ENDED') endSession(error.sessionStatus ?? 'expired');
        else if (error instanceof ApiError && error.status === 401) endSession('expired');
        else setLoad({ kind: 'error', message: approvalError(error) });
      });
    return () => controller.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [step, done, retry, user?.id]);

  const items = load.kind === 'ok' ? load.items : [];
  const searchKey = (value: string) => value.trim().toLocaleLowerCase('vi')
    .normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd');
  const search = searchKey(appliedKeyword);
  const today = todayIso();
  const visibleItems = items.filter(row =>
    (!stateFilter || row.state === stateFilter) && (!submitter || submitter === row.submittedByName) &&
    (!area || row.areas.includes(area)) && matchesEffectivity(row, effectivity, today) &&
    (!resultFilter || (resultFilter.decisions.includes(row.decision ?? '') && (resultFilter.value !== 'open' || !!row.stillOpen))) &&
    (!thisMonthOnly || (!!row.decidedAt && vietnamMonth(Date.parse(row.decidedAt)) === vietnamMonth(Date.now()))) &&
    searchKey(`${row.code} ${row.title} ${row.customerName}`).includes(search))
    .sort((a, b) => {
      const byTime = sort === 'submitted-desc' ? Date.parse(b.submittedAt) - Date.parse(a.submittedAt)
        : Date.parse(b.updatedAt) - Date.parse(a.updatedAt);
      return (sort === 'updated-asc' ? -byTime : byTime) || a.code.localeCompare(b.code, 'vi');
    });
  const page = Math.min(requestedPage, Math.max(1, Math.ceil(visibleItems.length / PAGE_SIZE)));
  useEffect(() => {
    if (load.kind === 'ok' && page !== requestedPage) setPage(page);
  }, [load.kind, page, requestedPage]);
  const pageItems = visibleItems.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
  const setUrlFilters = (values: Record<string, string>) => setParams(current => {
    const next = new URLSearchParams(current);
    Object.entries(values).forEach(([key, value]) => {
      if (value) next.set(key, value);
      else next.delete(key);
    });
    return next;
  });
  const options = (values: string[]) => [...new Set(values.filter(Boolean))]
    .sort((a, b) => a.localeCompare(b, 'vi')).map(value => ({ value, label: value }));
  const filtered = Boolean(search || stateFilter || resultFilter || thisMonthOnly || submitter || area || effectivity);
  function clearFilters() {
    setKeyword('');
    setAppliedKeyword('');
    setSubmitter('');
    setArea('');
    setEffectivity('');
    setPage(1);
    setUrlFilters({ state: '', result: '', period: '' });
  }
  const reviewPath = (row: InboxRow) => row.detailCode ? documentDetailPath({ code: row.detailCode, documentType: row.documentType }) : approvalReviewPath(row.reviewId ?? row.code, step);
  const columns: Column<InboxRow>[] = [
    { key: 'code', header: 'Mã hồ sơ', width: 130, render: (row) => <Link to={reviewPath(row)} className="contract-list__code">{row.code}</Link> },
    { key: 'type', header: 'Loại hồ sơ', width: 110, render: (row) => row.documentType === 'appendix' ? 'Phụ lục' : row.documentType === 'exit' ? 'Văn bản hủy ngang/chấm dứt' : 'Hợp đồng' },
    { key: 'title', header: 'Hồ sơ · khách hàng', render: (row) => <span className="contract-list__stack"><span>{row.title}</span><small>{row.customerName} · {formatMoney(row.value)}</small></span> },
    { key: 'submitter', header: 'Người trình', width: 138, render: (row) => row.submittedByName || '—' },
    done
      ? { key: 'decision', header: 'Kết quả', width: 170, render: (row) => <span className="contract-list__stack"><StatusBadge label={row.decision ? DECISION_LABELS[row.decision] : '—'} tone={row.decision === 'approve' ? 'success' : row.decision === 'reject' ? 'danger' : 'warning'} /><small>{row.decidedAt ? formatDateTime(row.decidedAt) : ''}</small>{row.comment && <small className="approval-inbox__conclusion">{row.comment}</small>}</span> }
      : { key: 'assigned', header: step === 'sales' ? 'Thời điểm trình' : 'Giao lúc', width: 170, render: (row) => <span className="contract-list__stack">
        <span>{step === 'sales' ? formatDateTime(row.submittedAt) : row.assignedAt ? formatDateTime(row.assignedAt) : '—'}</span>
        {step === 'board' && row.previousStep && <small className="approval-inbox__conclusion">{row.previousStep}</small>}
      </span> },
    { key: 'status', header: 'Trạng thái', width: 140, render: (row) => done
      ? <StatusBadge label={CONTRACT_STATUS_BADGE[row.status].label} tone={CONTRACT_STATUS_BADGE[row.status].tone} />
      : <StatusBadge label={step === 'sales' && row.state === 'pending-accept' ? 'Đã trình' : stateLabel(row.state, step)}
        tone={row.state === 'reviewing' ? 'accent' : step === 'sales' ? 'info' : 'warning'} /> },
    { key: 'round', header: 'Lượt duyệt', width: 105, render: (row) => <span className="contract-list__stack">
      <span>Lượt {row.roundNo}</span>{row.stepOrder && <small>Bước {row.stepOrder}/{row.stepCount}</small>}
    </span> },
    { key: 'actions', header: '', width: 154, align: 'end', render: (row) => <ButtonLink to={reviewPath(row)} variant={done ? 'ghost' : 'secondary'}>
      {done ? 'Xem' : copy.action}<Icon name="arrow-right" size={16} />
    </ButtonLink> },
  ];

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span>Phê duyệt</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">{title}</span></nav>
      <div className="page-header">
        <div className="page-header__title"><h1>{title}</h1><p>{done ? 'Mỗi dòng là một kết luận Pháp chế bạn đã ghi nhận, gồm cả các lượt duyệt trước.' : copy.subtitle}</p></div>
        <Button variant="secondary" disabled={load.kind === 'loading'} onClick={() => setRetry(n => n + 1)}><Icon name="refresh" size={16} /> Làm mới</Button>
      </div>
      <form className="contract-filters approval-inbox__tools" onSubmit={event => { event.preventDefault(); setAppliedKeyword(keyword); setPage(1); }}>
        <div className="approval-inbox__search-row">
          <label className="contract-filters__search approval-inbox__search">
            <Icon name="search" size={16} />
            <input type="search" value={keyword} onChange={event => setKeyword(event.target.value)}
              aria-label="Tìm hồ sơ" placeholder="Tìm theo mã hợp đồng, tiêu đề hoặc tên khách hàng…" />
          </label>
          <div className="approval-inbox__actions">
            <Button type="submit">Tìm kiếm</Button>
            <Button variant="ghost" onClick={clearFilters}>Xóa bộ lọc</Button>
          </div>
        </div>
        <div className="approval-inbox__filters">
          {!done && <InboxSelect label="Trạng thái" placeholder="Tất cả" value={stateFilter ?? ''}
            options={(['pending-accept', 'reviewing'] as const).map(value => ({ value, label: stateLabel(value, step) }))}
            onChange={value => setUrlFilters({ state: value })} />}
          {done && <InboxSelect label="Kết quả" placeholder="Tất cả" value={resultFilter?.value ?? ''} options={RESULTS}
            onChange={value => setUrlFilters({ result: value })} />}
          {done && <InboxSelect label="Thời gian kết luận" placeholder="Tất cả" value={thisMonthOnly ? 'month' : ''} options={PERIODS}
            onChange={value => setUrlFilters({ period: value })} />}
          <InboxSelect label="Người trình" placeholder="Tất cả" options={options(items.map(row => row.submittedByName ?? ''))}
            value={submitter} onChange={value => { setSubmitter(value); setPage(1); }} />
          <InboxSelect label="Khu vực thực hiện" placeholder="Tất cả khu vực" options={options(items.flatMap(row => row.areas))}
            value={area} onChange={value => { setArea(value); setPage(1); }} />
          <InboxSelect label="Hiệu lực" placeholder="Tất cả" options={EFFECTIVITY}
            value={effectivity} onChange={value => { setEffectivity(value); setPage(1); }} />
        </div>
      </form>
      <section className="contract-results approval-inbox" aria-busy={load.kind === 'loading'}>
        <div className="contract-results__header contract-results__header--row">
          <div>
            <h2>{load.kind === 'ok' ? `${visibleItems.length} ${done ? 'kết luận' : 'hồ sơ chờ xử lý'}` : load.kind === 'loading' ? 'Đang tải…' : 'Danh sách hồ sơ'}</h2>
            <p>{done ? 'Chỉ gồm kết luận do chính bạn ghi nhận.' : 'Chỉ gồm hồ sơ mà bạn là người được giao chính thức.'}</p>
          </div>
          <InboxSelect label="Sắp xếp" value={sort} options={SORTS}
            onChange={value => { setSort(value); setPage(1); }} />
        </div>
        {load.kind === 'error' && <div className="contract-results__message"><Alert tone="danger" title="Không thể tải danh sách hồ sơ" action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>{load.message}</Alert></div>}
        {load.kind === 'ok' && visibleItems.length === 0 && <div className="contract-empty">
          <span className="contract-empty__icon"><Icon name="inbox" /></span>
          <h3>{filtered ? 'Không tìm thấy hồ sơ phù hợp' : done ? 'Chưa có hồ sơ đã rà soát' : copy.empty}</h3>
          {filtered && <Button variant="secondary" onClick={clearFilters}>Xóa bộ lọc</Button>}
        </div>}
        {load.kind === 'ok' && visibleItems.length > 0 && <>
          <DataTable columns={columns} rows={pageItems} rowKey={(row) => `${row.code}-${row.roundNo}-${row.submittedAt}`} />
          <div className="approval-inbox__pagination">
            <Pagination page={page} size={PAGE_SIZE} total={visibleItems.length} unit={done ? 'kết luận' : 'hồ sơ'} arrows onPageChange={setPage} />
          </div>
        </>}
      </section>
    </>
  );
}
