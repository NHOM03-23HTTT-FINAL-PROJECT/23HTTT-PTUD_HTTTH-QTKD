import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { SearchBox, SingleChoiceFilter } from '@/components/data-table/ListFilters';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { approvalApi } from '@/features/contracts/api/approvalApi';
import { APPROVALS_CHANGED, notifyApprovalsChanged } from '@/features/contracts/api/approvalEvents';
import { contractExitApi } from '@/features/contracts/api/contractExitApi';
import { ExitContextPanel } from '@/features/contracts/pages/ExitContextPanel';
import { ConfirmedResults } from '@/features/contracts/pages/ExitResultFields';
import { customerCoordinationApi } from '@/features/customers/api/customerCoordinationApi';
import { OutputPeriodRecord } from '@/features/outputs/pages/OutputPeriodPage';
import { VolumeReviewRecord } from '@/features/payments/pages/VolumeReviewPage';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { ApiError } from '@/lib/http/client';
import { formatDate, formatDateTime } from '@/utils/format';
import { compareWorkDate, DOMAINS, loadScopedWork, loadWorkInbox, sortWork, type WorkDomain, type WorkScope, type WorkGroup, type WorkInboxResult, type WorkItem } from './workInbox';
import './WorkInbox.css';

type Tab = 'xu-ly' | 'theo-doi' | 'hoan-tat' | 'tat-ca';
const TABS: { key: Tab; label: string; group?: WorkGroup }[] = [
  { key: 'xu-ly', label: 'Cần tôi xử lý', group: 'action' },
  { key: 'theo-doi', label: 'Đang theo dõi', group: 'tracking' },
  { key: 'hoan-tat', label: 'Đã hoàn tất', group: 'done' },
  { key: 'tat-ca', label: 'Tất cả' },
];
const LEGACY_TAB: Record<string, Tab> = { 'nhan-duoc': 'xu-ly', 'da-gui': 'tat-ca' };
const EMPTY: Record<Tab, { title: string; text: string }> = {
  'xu-ly': { title: 'Bạn đã xử lý hết công việc', text: 'Hiện không có công việc nào cần bạn thực hiện. Các yêu cầu mới từ quy trình nghiệp vụ sẽ xuất hiện tại đây.' },
  'theo-doi': { title: 'Không có việc đang chờ bên khác', text: 'Hồ sơ bạn đã gửi đi và đang chờ người khác xử lý sẽ xuất hiện tại đây.' },
  'hoan-tat': { title: 'Chưa có công việc hoàn tất', text: 'Kết quả xử lý sẽ xuất hiện tại đây.' },
  'tat-ca': { title: 'Chưa có công việc', text: 'Công việc phát sinh từ quy trình nghiệp vụ sẽ xuất hiện tại đây.' },
};
const PAGE_SIZE = 20;
const SORTS = [
  { value: 'uu-tien', label: 'Cần chú ý trước' },
  { value: 'moi-nhat', label: 'Mới nhất' },
  { value: 'cu-nhat', label: 'Cũ nhất' },
];
const ATTENTION_LABEL = { overdue: 'Quá hạn', 'due-soon': 'Sắp đến hạn', waiting: 'Chờ lâu' } as const;

type Load = { state: 'loading' } | { state: 'error' } | { state: 'ready'; data: WorkInboxResult };

export function WorkInboxPage({ scope, title }: { scope?: WorkScope; title?: string } = {}) {
  const { user, can } = useAuth();
  const operations = user?.departmentInfo.workspace === 'khai-thac';
  const heading = title ?? 'Yêu cầu phối hợp';
  const listRef = useRef<HTMLDivElement>(null);
  const detailRef = useRef<HTMLDivElement>(null);
  const [params, setParams] = useSearchParams();
  const [load, setLoad] = useState<Load>({ state: 'loading' });
  const [refreshing, setRefreshing] = useState(false);
  const [version, setVersion] = useState(0);
  const [loadedAt, setLoadedAt] = useState<string | null>(null);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useAutoRefresh(reload);
  useEffect(() => {
    window.addEventListener(APPROVALS_CHANGED, reload);
    return () => window.removeEventListener(APPROVALS_CHANGED, reload);
  }, [reload]);
  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    setRefreshing(true);
    const viewer = { id: user.id, role: user.primaryRole.code, can };
    (scope ? loadScopedWork(viewer, scope, controller.signal) : loadWorkInbox(viewer, controller.signal))
      .then((data) => {
        if (controller.signal.aborted) return;
        setLoad({ state: 'ready', data });
        setLoadedAt(new Date().toISOString());
      })
      .catch(() => { if (!controller.signal.aborted) setLoad((current) => current.state === 'ready' ? current : { state: 'error' }); })
      .finally(() => { if (!controller.signal.aborted) setRefreshing(false); });
    return () => controller.abort();
  }, [user, can, version, scope]);

  const legacyPeriodStatus = scope === 'ra-soat-ky' ? params.get('trang-thai') : null;
  const legacyPeriodTab = legacyPeriodStatus === 'Locked' || legacyPeriodStatus === 'returned' ? 'hoan-tat'
    : legacyPeriodStatus === 'all' ? 'tat-ca' : undefined;
  const requestedTab = params.get('tab') ?? LEGACY_TAB[params.get('hop') ?? ''] ?? legacyPeriodTab;
  const activeTab: Tab = TABS.find((t) => t.key === requestedTab)?.key ?? 'xu-ly';
  const search = params.get('q') ?? '';
  const requestedDomain = params.get('nhom');
  const attention = params.get('chu-y');
  const selectedId = params.get('chon');
  const signingContractsOnly = scope === 'cho-ky' && params.get('loai') === 'hop-dong-phu-luc';
  const selectedKind = params.get('loai');
  const exitKind = scope === 'ra-soat-cham-dut' && (selectedKind === 'cancellation' || selectedKind === 'termination') ? selectedKind : '';
  const items = load.state === 'ready' ? load.data.items.filter(item =>
    (!signingContractsOnly || item.recordType === 'Hợp đồng' || item.recordType === 'Phụ lục')
    && (!exitKind || item.exitKind === exitKind)) : [];

  function update(changes: Record<string, string | string[] | null>) {
    setParams((current) => {
      const next = new URLSearchParams(current);
      next.delete('hop');
      if (changes.tab) next.delete('trang-thai');
      Object.entries(changes).forEach(([key, value]) => {
        next.delete(key);
        if (Array.isArray(value)) value.forEach((v) => next.append(key, v));
        else if (value) next.set(key, value);
      });
      return next;
    }, { replace: true });
  }

  const domains = scope ? [] : DOMAINS.filter((d) => items.some((i) => i.domain === d.key));
  const domain = domains.find((d) => d.key === requestedDomain)?.key ?? null;
  const pendingIn = (key: WorkDomain | null) => items.filter((i) => i.group === 'action' && (!key || i.domain === key)).length;
  const scoped = useMemo(() => domain ? items.filter((i) => i.domain === domain) : items, [items, domain]);
  const counts = useMemo(() => {
    const open = scoped.filter((i) => i.group !== 'done');
    return {
      action: scoped.filter((i) => i.group === 'action').length,
      dueSoon: open.filter((i) => i.attention === 'due-soon').length,
      overdue: open.filter((i) => i.attention === 'overdue').length,
      tracking: scoped.filter((i) => i.group === 'tracking').length,
      done: scoped.filter((i) => i.group === 'done').length,
    };
  }, [scoped]);

  const group = TABS.find((t) => t.key === activeTab)?.group;
  const visible = useMemo(() => {
    const term = search.trim().toLocaleLowerCase('vi');
    return sortWork(items.filter((i) => (!group || i.group === group)
      && (!domain || i.domain === domain)
      && (legacyPeriodStatus !== 'returned' || i.statusLabel === 'Đã yêu cầu hoàn thiện')
      && (legacyPeriodStatus !== 'Locked' || i.statusLabel === 'Đã khóa kỳ')
      && (!attention || (i.group !== 'done' && i.attention === attention))
      && (!term || [i.code, i.title, i.customer, i.content, i.from, i.holder].some((v) => v?.toLocaleLowerCase('vi').includes(term)))));
  }, [items, group, domain, attention, search, legacyPeriodStatus]);
  const sort = SORTS.find((o) => o.value === params.get('sx'))?.value ?? 'uu-tien';
  const sorted = useMemo(() => sort === 'uu-tien' ? visible
    : [...visible].sort((a, b) => compareWorkDate(b, a) * (sort === 'moi-nhat' ? 1 : -1)), [visible, sort]);
  const pages = Math.max(1, Math.ceil(sorted.length / PAGE_SIZE));
  const page = Math.min(pages, Math.max(1, Math.floor(Number(params.get('trang')) || 1)));
  const pageItems = sorted.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
  const byAttention = sort === 'uu-tien';
  const attentionItems = byAttention ? pageItems.filter((i) => i.group !== 'done' && i.attention) : [];
  const otherItems = byAttention ? pageItems.filter((i) => !(i.group !== 'done' && i.attention)) : pageItems;
  const selected = visible.find((i) => i.id === selectedId) ?? (operations ? pageItems[0] : undefined);
  const filtered = Boolean(search || attention || signingContractsOnly || exitKind);
  const incomplete = load.state === 'ready' && load.data.failed.length > 0;
  const accessDenied = scope && load.state === 'ready' && load.data.deniedScopes.some((key) => key === scope);
  const select = (id: string) => {
    update({ chon: id });
    if (operations && window.matchMedia('(max-width: 960px)').matches) detailRef.current?.scrollIntoView({ block: 'start' });
  };

  const summary: { key: string; label: string; value: number; icon: IconName; tone: string; onClick: () => void; pressed: boolean }[] = [
    { key: 'action', label: 'Cần xử lý', value: counts.action, icon: 'inbox', tone: 'info', pressed: activeTab === 'xu-ly' && !attention, onClick: () => update({ tab: 'xu-ly', 'chu-y': null, chon: null, trang: null }) },
    { key: 'due-soon', label: 'Sắp đến hạn', value: counts.dueSoon, icon: 'clock', tone: 'warning', pressed: attention === 'due-soon', onClick: () => update({ tab: 'tat-ca', 'chu-y': 'due-soon', chon: null, trang: null }) },
    { key: 'overdue', label: 'Quá hạn', value: counts.overdue, icon: 'alert', tone: 'danger', pressed: attention === 'overdue', onClick: () => update({ tab: 'tat-ca', 'chu-y': 'overdue', chon: null, trang: null }) },
    { key: 'tracking', label: 'Đang theo dõi', value: counts.tracking, icon: 'eye', tone: 'neutral', pressed: activeTab === 'theo-doi' && !attention, onClick: () => update({ tab: 'theo-doi', 'chu-y': null, chon: null, trang: null }) },
  ];

  if (accessDenied) return <div className="work-inbox">
    <div className="page-header"><div className="page-header__title"><h1>{heading}</h1></div></div>
    <section className="work-board work-empty" role="status">
      <Icon name="info" size={20} />
      <strong>Tài khoản chưa được cấp quyền cho công việc này</strong>
      <p>Liên hệ Quản trị hệ thống để kiểm tra quyền truy cập.</p>
    </section>
  </div>;

  return <div className={`work-inbox${operations ? ' work-inbox--operations' : ''}`}>
    <div className="page-header">
      <div className="page-header__title"><h1>{heading}</h1>
        {operations && !scope && <p>Công việc cần xử lý và yêu cầu liên phòng ban của Khai thác</p>}
      </div>
      <div className="page-header__actions">
        {loadedAt && <span className="work-inbox__updated">Cập nhật {formatDateTime(loadedAt)}</span>}
        <Button variant="secondary" disabled={refreshing} onClick={reload}><Icon name="refresh" size={16} />{refreshing ? 'Đang tải…' : 'Tải lại'}</Button>
      </div>
    </div>

    {(!operations || !scope) && <div className="work-summary" role="group" aria-label="Tổng quan công việc">
      {summary.map((card) => <button key={card.key} type="button" className={`work-summary__card work-summary__card--${card.tone}`}
        aria-pressed={card.pressed} onClick={card.onClick}>
        <Icon name={card.icon} size={16} />
        <strong>{load.state === 'ready' ? card.value : '–'}</strong>
        <span>{card.label}</span>
      </button>)}
    </div>}

    {load.state === 'ready' && load.data.failed.length > 0 && <Alert tone="warning" title="Một số nguồn công việc chưa tải được"
      action={<Button variant="secondary" onClick={reload}>Thử lại</Button>}>
      Chưa tải được: {load.data.failed.join(', ')}. Danh sách bên dưới có thể chưa đầy đủ.
    </Alert>}
    {load.state === 'error' && <Alert tone="danger" title="Không tải được công việc" action={<Button variant="secondary" onClick={reload}>Thử lại</Button>}>
      Kiểm tra kết nối rồi thử lại.
    </Alert>}

    <section className="work-board">
      {operations && scope && <div className="work-tabs" role="group" aria-label="Trạng thái xử lý">
        {TABS.filter((tab) => tab.group).map((tab) => <button key={tab.key} type="button" className="work-tabs__tab"
          aria-pressed={activeTab === tab.key} onClick={() => update({ tab: tab.key, 'chu-y': null, chon: null, trang: null })}>
          {tab.group === 'done' ? 'Lịch sử xử lý' : tab.label}
          {load.state === 'ready' && tab.group && <span className="work-tabs__count">({counts[tab.group]})</span>}
        </button>)}
      </div>}
      {domains.length > 0 && <div className="work-tabs" role="tablist" aria-label="Lĩnh vực">
        {[{ key: null, label: 'Tất cả' }, ...domains].map((d) => <button key={d.key ?? 'all'} type="button" role="tab" aria-selected={domain === d.key}
          className="work-tabs__tab" onClick={() => update({ nhom: d.key, chon: null, trang: null })}>
          {d.label}{load.state === 'ready' && pendingIn(d.key) > 0 && <span className="work-tabs__count">({pendingIn(d.key)})</span>}
        </button>)}
      </div>}
      <div className="work-board__toolbar">
        <SearchBox value={search} placeholder="Tìm mã hồ sơ, khách hàng hoặc nội dung công việc…" aria-label="Tìm kiếm công việc"
          onChange={(event) => update({ q: event.target.value || null, chon: null, trang: null })} />
        {(!operations || !scope) && <SingleChoiceFilter label="Trạng thái xử lý" value={activeTab} onChange={(value) => update({ tab: value, 'chu-y': null, chon: null, trang: null })}
          options={TABS.map((t) => ({ value: t.key, label: t.group && load.state === 'ready'
            ? `${t.label} (${counts[t.group]})` : t.label }))} />}
        {filtered && <Button variant="secondary" className="btn--icon" aria-label="Xóa điều kiện lọc" title="Xóa điều kiện lọc"
          onClick={() => update({ q: null, 'chu-y': null, loai: null, chon: null, trang: null })}><Icon name="x" size={16} /></Button>}
        {scope === 'cho-ky' && <SingleChoiceFilter label="Loại hồ sơ" value={signingContractsOnly ? 'hop-dong-phu-luc' : ''}
          options={[{ value: '', label: 'Tất cả loại hồ sơ' }, { value: 'hop-dong-phu-luc', label: 'Hợp đồng và phụ lục' }]}
          onChange={value => update({ loai: value, chon: null, trang: null })} />}
        {scope === 'ra-soat-cham-dut' && <SingleChoiceFilter label="Loại hồ sơ" value={exitKind}
          options={[{ value: '', label: 'Tất cả loại hồ sơ' }, { value: 'cancellation', label: 'Hủy ngang' }, { value: 'termination', label: 'Chấm dứt' }]}
          onChange={value => update({ loai: value, chon: null, trang: null })} />}
        {operations && !scope && <SingleChoiceFilter label="Mức độ chú ý" value={attention ?? ''} options={[
          { value: '', label: 'Mọi mức độ chú ý' },
          ...Object.entries(ATTENTION_LABEL).map(([value, label]) => ({ value, label })),
        ]} onChange={(value) => update({ 'chu-y': value || null, tab: value ? 'tat-ca' : activeTab, chon: null, trang: null })} />}
        <SingleChoiceFilter label="Sắp xếp" value={sort} options={SORTS}
          onChange={(value) => update({ sx: value === 'uu-tien' ? null : value, trang: null })} />
      </div>
      <div className={selected ? 'work-board__body work-board__body--detail' : 'work-board__body'}>
        <div className="work-list" ref={listRef} aria-busy={load.state === 'loading'}>
          {load.state === 'loading' && <WorkListSkeleton />}
          {load.state === 'ready' && visible.length === 0 && <div className="work-empty">
            <Icon name={filtered ? 'search' : 'check'} size={20} />
            <strong>{incomplete ? 'Chưa có kết quả từ các nguồn đã tải' : filtered ? 'Không có công việc phù hợp' : EMPTY[activeTab].title}</strong>
            <p>{incomplete ? 'Tải lại để kiểm tra các nguồn còn thiếu.' : filtered ? 'Thử đổi từ khóa hoặc bỏ bớt điều kiện lọc.' : EMPTY[activeTab].text}</p>
          </div>}
          {attentionItems.length > 0 && <WorkGroupList title="Cần chú ý" items={attentionItems} selectedId={selected?.id} onSelect={select} />}
          {otherItems.length > 0 && <WorkGroupList title={attentionItems.length ? 'Công việc khác' : undefined} items={otherItems}
            selectedId={selected?.id} onSelect={select} />}
          {sorted.length > PAGE_SIZE && <Pagination page={page} size={PAGE_SIZE} total={sorted.length} unit="việc" arrows
            onPageChange={(next) => update({ trang: next > 1 ? String(next) : null, chon: null })} />}
        </div>
        <div className="work-detail" ref={detailRef}>
          {selected ? <WorkDetail key={selected.id} item={selected} operations={operations} scope={scope}
            onBack={() => operations ? listRef.current?.scrollIntoView({ block: 'start' }) : update({ chon: null })} onChanged={reload} />
            : load.state === 'ready' && visible.length > 0 && <div className="work-empty work-empty--detail">
              <Icon name="inbox" size={20} /><strong>Chọn một công việc</strong><p>Chi tiết và hành động xử lý sẽ hiện tại đây.</p>
            </div>}
          {selectedId && !selected && load.state === 'ready' && <div className="work-empty work-empty--detail">
            <Icon name="info" size={20} /><strong>Công việc không còn trong danh sách</strong>
            <p>Công việc đã được xử lý, không còn hiệu lực hoặc không thuộc bộ lọc hiện tại.</p>
            <Button variant="secondary" onClick={() => update({ chon: null })}>Đóng</Button>
          </div>}
        </div>
      </div>
    </section>
  </div>;
}

function WorkListSkeleton() {
  return <div className="work-skeleton" aria-label="Đang tải công việc">{[0, 1, 2, 3].map((n) => <div key={n} className="work-skeleton__row"><span /><span /><span /></div>)}</div>;
}

function WorkGroupList({ title, items, selectedId, onSelect }: { title?: string; items: WorkItem[]; selectedId?: string; onSelect: (id: string) => void }) {
  return <div className="work-group">
    {title && <p className="work-group__title">{title}</p>}
    <ul>{items.map((item) => <li key={item.id}>
      <button type="button" className="work-row" aria-current={item.id === selectedId} onClick={() => onSelect(item.id)}>
        <span className="work-row__head">
          <span className="work-row__code"><Icon name={item.icon} size={14} /><span title={item.code}>{item.code}</span></span>
          {item.group !== 'done' && item.attention && <span className={`work-flag work-flag--${item.attention}`}>{ATTENTION_LABEL[item.attention]}</span>}
          {item.group === 'done' && <span className="work-flag work-flag--done">{item.statusLabel}</span>}
        </span>
        <strong className="work-row__title">{item.title}</strong>
        {(item.from || item.holder) && <span className="work-row__meta">{[item.from, item.holder].filter(Boolean).join(' → ')}</span>}
        {item.customer && <span className="work-row__meta">{item.customer}</span>}
        {item.dueAt && item.group !== 'done' && <span className={`work-row__due work-row__due--${item.attention ?? 'none'}`}>Hạn {formatDate(item.dueAt)}</span>}
      </button>
    </li>)}</ul>
  </div>;
}

function WorkDetail({ item, operations, scope, onBack, onChanged }: {
  item: WorkItem; operations?: boolean; scope?: WorkScope; onBack: () => void; onChanged: () => void;
}) {
  const [primary, ...rest] = item.actions;
  const [tab, setTab] = useState('info');
  const [fileError, setFileError] = useState(false);
  const showResourceError = useCallback(() => setFileError(true), []);
  const detailTabs = [
    { key: 'info', label: 'Thông tin' },
    { key: 'record', label: 'Hồ sơ liên quan' },
    ...(item.exit ? [{ key: 'files', label: 'Tài liệu' }] : []),
    { key: 'history', label: 'Lịch sử' },
  ];
  const show = (key: string) => !operations || tab === key;
  return <article className="work-detail__panel" aria-label={item.title}>
    <button type="button" className="work-detail__back" onClick={onBack}><Icon name="arrow-right" size={14} />Danh sách công việc</button>
    {(scope !== 'ra-soat-ky' || item.attention) && <header className="work-detail__header">
      {scope !== 'ra-soat-ky' && <span className="work-detail__kind">{item.kindLabel}</span>}
      {item.group !== 'done' && item.attention && <span className={`work-flag work-flag--${item.attention}`}>{ATTENTION_LABEL[item.attention]}</span>}
    </header>}
    <h2 className="work-detail__title">{item.title}</h2>
    {operations && <div className="work-detail__identity">
      <span title={item.code}>{item.code}</span><StatusBadge label={item.statusLabel} tone={item.statusTone} />
    </div>}
    {operations && item.coordination && <CoordinationReply item={item} onChanged={onChanged} />}
    {operations && <div className="work-tabs work-tabs--detail" role="group" aria-label="Nội dung công việc">
      {detailTabs.map((entry) => <button key={entry.key} type="button" className="work-tabs__tab" aria-pressed={tab === entry.key}
        onClick={() => { setTab(entry.key); setFileError(false); }}>{entry.label}</button>)}
    </div>}
    {show('info') && <dl className="work-detail__facts">
      {operations && <div><dt>Khách hàng</dt><dd>{item.customer ?? 'Chưa có thông tin'}</dd></div>}
      {item.exit && <><div><dt>Hợp đồng gốc</dt><dd>{item.exit.contractCode}</dd></div>
        <div><dt>Ngày dự kiến chấm dứt</dt><dd>{formatDate(item.exit.effectiveOn)}</dd></div></>}
      <div><dt>Yêu cầu từ</dt><dd>{item.from ?? 'Quy trình nghiệp vụ'}</dd></div>
      <div><dt>Trách nhiệm xử lý</dt><dd>{item.holder ?? 'Bạn'}</dd></div>
      {item.since && <div><dt>{item.group === 'done' ? 'Đã xử lý lúc' : 'Phát sinh'}</dt><dd>{formatDateTime(item.since)}</dd></div>}
      <div><dt>Hạn xử lý</dt><dd>{item.dueAt ? formatDate(item.dueAt) : 'Không quy định'}</dd></div>
    </dl>}

    {show('record') && <section className="work-record">
      <p className="work-section-title">Hồ sơ liên quan</p>
      <div className="work-record__body">
        <Icon name={item.icon} size={18} />
        <div>
          {item.record ? <Link to={item.record} className="work-record__code">{item.code}</Link> : <strong>{item.code}</strong>}
          <span>{[item.recordType, item.customer].filter(Boolean).join(' · ')}</span>
        </div>
        <StatusBadge label={item.statusLabel} tone={item.statusTone} />
      </div>
    </section>}

    {fileError && <Alert tone="danger" title="Không tải được dữ liệu liên quan">Hãy thử lại.</Alert>}
    {show('record') && item.exit && <ExitContextPanel code={item.code} version={item.exit.version} view="records" onError={showResourceError} />}

    {show('files') && item.exit && operations && <section className="work-exit-files">
      <h3 className="work-section-title">Tài liệu hồ sơ</h3>
      {item.exit.attachments.length ? <ul className="work-files">{item.exit.attachments.map((file) => <li key={file.id}>
        <Button variant="secondary" onClick={() => {
          setFileError(false);
          void contractExitApi.download(item.code, file).catch(() => setFileError(true));
        }}><Icon name="file" size={16} />{file.name}</Button>
      </li>)}</ul> : <p>Chưa có tài liệu.</p>}
      <ExitContextPanel code={item.code} version={item.exit.version} view="files" onError={showResourceError} />
    </section>}

    {show('info') && item.content && <section>
      <p className="work-section-title">Nội dung cần xử lý</p>
      <p className="work-detail__content">{item.content}</p>
    </section>}

    {show('info') && item.exit?.task.status === 'confirmed' && <ConfirmedResults kind={item.exit.kind} rows={[item.exit.task]} />}
    {scope === 'ra-soat-ky' && item.periodId && <div hidden={!show('info')}>
      <OutputPeriodRecord key={item.statusLabel} id={item.periodId} embedded />
    </div>}
    {scope === 'xac-nhan-san-luong' && <div hidden={!show('info')}>
      <VolumeReviewRecord key={item.statusLabel} code={item.code} embedded />
    </div>}

    {show('history') && (operations || item.history.length > 0) && <section>
      <p className="work-section-title">Lịch sử phối hợp</p>
      {item.history.length ? <ol className="work-history">{[...item.history].reverse().map((event, index) => <li key={`${event.at}-${index}`}>
        <span className="work-history__node"><Icon name={index === 0 && item.history.length > 1 ? 'check' : 'arrow-right'} size={12} /></span>
        <div>
          <strong>{event.title}</strong>
          <span>{[event.actor, formatDateTime(event.at)].filter(Boolean).join(' · ')}</span>
          {event.text && <p>{event.text}</p>}
        </div>
      </li>)}</ol> : <p>Chưa có sự kiện lịch sử cho công việc này.</p>}
    </section>}

    {!operations && item.coordination && <CoordinationReply item={item} onChanged={onChanged} />}

    {(primary || rest.length > 0) && <footer className="work-detail__actions">
      {rest.map((action) => action.to && <ButtonLink key={action.label} to={action.to} variant="secondary">{action.label}</ButtonLink>)}
      {primary?.to && <ButtonLink to={primary.to} variant={item.group === 'action' && !item.coordination ? 'primary' : 'secondary'}>{primary.label}</ButtonLink>}
    </footer>}
  </article>;
}

function CoordinationReply({ item, onChanged }: { item: WorkItem; onChanged: () => void }) {
  const [text, setText] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const inFlight = useRef(false);
  const source = item.coordination!;
  const canReply = source.kind === 'contract' ? Boolean(source.item.canReply) && !source.item.reply : !source.item.reply;
  if (!canReply) return null;

  async function submit() {
    const value = text.trim();
    if (!value || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setError('');
    try {
      if (source.kind === 'contract') await approvalApi.reply(source.item.documentId, source.item.id, value, crypto.randomUUID());
      else { await customerCoordinationApi.reply(source.item.id, value); notifyApprovalsChanged(); }
      setText('');
      onChanged();
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 409
        ? 'Yêu cầu đã được phản hồi hoặc không còn hiệu lực. Danh sách sẽ được tải lại.'
        : 'Không thể ghi nhận phản hồi. Hãy thử lại.');
      if (failure instanceof ApiError && failure.status === 409) onChanged();
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }

  return <form className="work-reply" onSubmit={(event) => { event.preventDefault(); void submit(); }}>
    <TextAreaField label="Phản hồi của phòng" required maxLength={4000} value={text} disabled={busy}
      hint={source.kind === 'contract' ? 'Phản hồi chỉ ghi nhận thông tin, không thay đổi trạng thái hồ sơ.' : 'Phản hồi của phòng là căn cứ để xem xét kích hoạt lại khách hàng.'} onChange={(event) => setText(event.target.value)} />
    {error && <Alert tone="danger" title={error} />}
    <div className="work-reply__actions"><Button type="submit" disabled={busy || !text.trim()}>{busy ? 'Đang gửi…' : 'Gửi phản hồi'}</Button></div>
  </form>;
}
