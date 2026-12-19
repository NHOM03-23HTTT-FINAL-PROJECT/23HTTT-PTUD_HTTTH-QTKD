import { useMemo, useState } from 'react';
import { Link, useNavigate, useOutletContext, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { FilterResults, ListFilters, SearchBox } from '@/components/data-table/ListFilters';
import { Pagination } from '@/components/data-table/Pagination';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApprovalInboxPage } from '@/features/contracts/pages/ApprovalInboxPage';
import '@/features/contracts/pages/Contracts.css';
import { BoardResultsList } from '@/features/dashboard/pages/BoardResultsPage';
import { PaymentApprovalInboxPage } from '@/features/payments/pages/PaymentApprovalInboxPage';
import { formatMoney } from '@/features/payments/utils/paymentFormat';
import { formatDateTime } from '@/utils/format';
import { availableGroups, GROUPS, pendingPaymentTotal, type CenterData, type CenterGroup, type CenterRow, type CenterView } from './approvalCenter';
import type { useApprovalCenter } from './useApprovalCenter';
import './ApprovalCenter.css';

type Selection = CenterGroup | 'tat-ca';
const VIEW_LABEL: Record<CenterView, string> = { 'cho-xu-ly': 'Chờ tôi xử lý', 'theo-doi': 'Đang theo dõi', 'da-xu-ly': 'Đã xử lý' };
const PAGE_SIZE = 10;
const EMPTY: Record<CenterView, { title: string; text: string }> = {
  'cho-xu-ly': { title: 'Không có việc chờ bạn quyết định', text: 'Hồ sơ mới cần bạn duyệt hoặc ký sẽ xuất hiện tại đây.' },
  'theo-doi': { title: 'Không có hồ sơ đang theo dõi', text: 'Hồ sơ đang chờ bên khác xử lý sẽ xuất hiện tại đây.' },
  'da-xu-ly': { title: 'Chưa có việc đã xử lý', text: 'Các quyết định của Ban Giám đốc sẽ xuất hiện tại đây.' },
};

export function ApprovalCenterPage() {
  const { user, can } = useAuth();
  const [params, setParams] = useSearchParams();
  const { result, pending, error, retry } = useOutletContext<ReturnType<typeof useApprovalCenter>>();
  const [manual, setManual] = useState(0);
  const viewer = user ? { role: user.primaryRole.code, can } : null;

  const groups = viewer ? availableGroups(viewer) : [];
  const requested = params.get('nhom');
  const group: Selection = groups.some((g) => g.key === requested) ? requested as CenterGroup : 'tat-ca';
  const views: CenterView[] = group === 'tat-ca' ? ['cho-xu-ly', 'theo-doi'] : GROUPS.find((g) => g.key === group)!.views;
  const view = views.find((v) => v === params.get('xem')) ?? 'cho-xu-ly';
  const rows = result?.rows ?? [];
  const pendingCount = (key: Selection) => rows.filter((row) => row.view === 'cho-xu-ly' && (key === 'tat-ca' || row.group === key)).length;
  const countOf = (v: CenterView) => rows.filter((row) => row.view === v && (group === 'tat-ca' || row.group === group)).length;
  const total = pendingPaymentTotal(rows);

  function select(next: Selection, nextView?: CenterView) {
    const search = new URLSearchParams();
    if (next !== 'tat-ca') search.set('nhom', next);
    if (nextView && nextView !== 'cho-xu-ly') search.set('xem', nextView);
    setParams(search);
  }

  const hasCount = (key: Selection) => !!result && !error &&
    (key === 'tat-ca' ? !result.failedGroups.length : !result.failedGroups.includes(key));
  const strip: { key: Selection; label: string; note?: string }[] = [
    { key: 'tat-ca', label: 'Tất cả' },
    ...groups.map((g) => ({ key: g.key, label: g.label, note: g.key === 'thanh-toan' && hasCount(g.key) && total > 0 ? `${formatMoney(total)} ₫` : undefined })),
  ];

  return <div className="approval-center">
    <div className="page-header">
      <div className="page-header__title"><h1>Trung tâm phê duyệt</h1></div>
      <div className="page-header__actions">
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={pending} onClick={() => { retry(); setManual((n) => n + 1); }}><Icon name="refresh" size={16} /></Button>
      </div>
    </div>

    <div className="approval-strip" role="group" aria-label="Nhóm công việc">
      {strip.map((item) => <button key={item.key} type="button" className="approval-strip__item" aria-pressed={group === item.key}
        onClick={() => select(item.key)}>
        <span className="approval-strip__label">{item.label}</span>
        <strong className={hasCount(item.key) && pendingCount(item.key) > 0 ? 'approval-strip__count approval-strip__count--active' : 'approval-strip__count'}>
          {hasCount(item.key) ? pendingCount(item.key) : '–'}
        </strong>
        {item.note && <small className="approval-strip__note">Đang chờ duyệt {item.note}</small>}
      </button>)}
    </div>

    {error && <InlineLoadError message={error} onRetry={retry} />}
    {!!result?.failed.length && <InlineLoadError message={`Một số nguồn chưa tải được: ${result.failed.join(', ')}.`} onRetry={pending ? undefined : retry} />}

    {views.length > 1 && <div className="profile-tabs approval-center__views" role="tablist" aria-label="Trách nhiệm xử lý">
      {views.map((v) => <button key={v} type="button" role="tab" aria-selected={view === v}
        className={view === v ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'} onClick={() => select(group, v)}>
        {VIEW_LABEL[v]}{hasCount(group) && v !== 'da-xu-ly' && <span className="profile-tabs__count">{countOf(v)}</span>}
      </button>)}
    </div>}

    <CenterContent key={`${group}:${view}:${view === 'da-xu-ly' ? manual : 0}`} group={group} view={view}
      data={result} busy={pending && !result} complete={hasCount(group)} />
  </div>;
}

function CenterContent({ group, view, data, busy, complete }: {
  group: Selection; view: CenterView; data?: CenterData; busy: boolean; complete: boolean;
}) {
  const { user } = useAuth();
  const documents = useMemo(() => data?.rows.flatMap(row => row.document ? [row.document] : []) ?? [], [data]);
  const payments = useMemo(() => data?.rows.flatMap(row => row.payment ? [row.payment] : []) ?? [], [data]);
  if (group === 'ho-so' && view === 'cho-xu-ly' && (complete || documents.length)) return <ApprovalInboxPage step="board" bare documents={documents} />;
  if (group === 'ho-so' && view === 'da-xu-ly') return user ? <BoardResultsList user={user} /> : null;
  if (group === 'thanh-toan' && view === 'da-xu-ly') return <PaymentApprovalInboxPage embedded done />;
  if (group === 'thanh-toan' && (complete || payments.length)) return <PaymentApprovalInboxPage embedded done={false} pendingItems={payments} />;
  const rows = data?.rows.filter(row => row.view === view && (group === 'tat-ca' || row.group === group)) ?? [];
  return <RequestList rows={rows} busy={busy} complete={complete} view={view} showGroup={group === 'tat-ca'} />;
}

function RequestList({ rows, busy, complete, view, showGroup }: { rows: CenterRow[]; busy: boolean; complete: boolean; view: CenterView; showGroup: boolean }) {
  const [params, setParams] = useSearchParams();
  const [page, setPage] = useState(1);
  const search = params.get('q') ?? '';
  const term = search.trim().toLocaleLowerCase('vi');
  const visible = rows
    .filter((row) => !term || [row.code, row.title, row.customer, row.meta, row.reason, row.by].some((v) => v?.toLocaleLowerCase('vi').includes(term)))
    .sort((a, b) => view === 'da-xu-ly' ? Date.parse(b.at) - Date.parse(a.at) : Date.parse(a.at) - Date.parse(b.at));
  const current = Math.min(page, Math.max(1, Math.ceil(visible.length / PAGE_SIZE)));
  function setSearch(value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set('q', value);
    else next.delete('q');
    setParams(next, { replace: true });
    setPage(1);
  }

  return <>
    <ListFilters search={<SearchBox aria-label="Tìm việc" placeholder="Tìm theo mã, khách hàng, lý do hoặc người gửi"
      value={search} onChange={(event) => setSearch(event.target.value)} />} />
    <FilterResults busy={busy} total={complete ? visible.length : undefined}
      chips={term ? [{ key: 'q', label: `Từ khóa: "${search.trim()}"`, clear: () => setSearch('') }] : []}>
      {busy && <ul className="approval-requests" aria-hidden="true">
        {[0, 1, 2].map((n) => <li key={n} className="approval-request approval-request--skeleton"><span /><span /></li>)}
      </ul>}
      {!busy && complete && visible.length === 0 && <div className="contract-empty">
        <span className="contract-empty__icon"><Icon name="inbox" /></span>
        <h3>{term ? 'Không tìm thấy việc phù hợp' : EMPTY[view].title}</h3>
        <p>{term ? 'Thay đổi hoặc xóa từ khóa để tìm lại.' : EMPTY[view].text}</p>
        {term && <Button variant="secondary" onClick={() => setSearch('')}>Xóa bộ lọc</Button>}
      </div>}
      {!busy && visible.length > 0 && <>
        <ul className="approval-requests">
          {visible.slice((current - 1) * PAGE_SIZE, current * PAGE_SIZE).map((row) => <RequestRow key={row.id} row={row} showGroup={showGroup} />)}
        </ul>
        {visible.length > PAGE_SIZE && <div className="approval-requests__pagination">
          <Pagination page={current} size={PAGE_SIZE} total={visible.length} unit="việc" arrows onPageChange={setPage} />
        </div>}
      </>}
    </FilterResults>
  </>;
}

function RequestRow({ row, showGroup }: { row: CenterRow; showGroup: boolean }) {
  const navigate = useNavigate();
  const group = GROUPS.find((g) => g.key === row.group)!;
  const open = () => { if (row.to) navigate(row.to); };
  return <li className={row.to ? 'approval-request approval-request--link' : 'approval-request'} onClick={open}>
    <span className="approval-request__icon" aria-hidden="true"><Icon name={group.icon} size={16} /></span>
    <div className="approval-request__main">
      <div className="approval-request__head">
        {row.to ? <Link to={row.to} className="contract-list__code" onClick={(event) => event.stopPropagation()}>{row.code}</Link>
          : <span className="contract-list__code">{row.code}</span>}
        {showGroup && <span className="approval-request__group">{group.label}</span>}
      </div>
      <p className="approval-request__title">{row.title}</p>
      {(row.customer || row.meta) && <p className="approval-request__meta">{[row.customer, row.meta].filter(Boolean).join(' · ')}</p>}
      {row.reason && <p className="approval-request__reason"><span>Lý do</span>{row.reason}</p>}
    </div>
    <div className="approval-request__side">
      <StatusBadge label={row.status.label} tone={row.status.tone} />
      <small>{row.by ? `${row.by} · ` : ''}{formatDateTime(row.at)}</small>
    </div>
  </li>;
}
