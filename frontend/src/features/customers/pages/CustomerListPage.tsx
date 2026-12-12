import { ListFilters, SingleChoiceFilter } from '@/components/data-table/ListFilters';
import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { QuickPreview } from '@/components/data-table/RecordViews';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDateTime } from '@/utils/format';
import { customersApi } from '../api/customersApi';
import {
  CustomerSearchError,
  type CustomerListItem,
  type CustomerSearchQuery,
  type CustomerSearchResult,
  type CustomerSort,
  type CustomerStatusFilter,
} from '../types/customerList';
import {
  DEFAULT_CUSTOMER_QUERY,
  KEYWORD_MAX_LENGTH,
  readCustomerQuery,
  toCustomerQueryParams,
  validateCustomerQuery,
} from '../utils/customerSearch';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';
import { CustomerCreateForm } from '../components/CustomerCreateForm';
import './CustomerPages.css';
import './CustomerList.css';

const STATUS_OPTIONS: { value: CustomerStatusFilter; label: string }[] = [
  { value: 'active', label: 'Hoạt động' },
  { value: 'suspended', label: 'Tạm ngưng' },
  { value: 'all', label: 'Tất cả' },
];

const COLUMNS: Column<CustomerListItem>[] = [
  {
    key: 'code',
    header: 'Mã khách hàng',
    render: (row) => (
      <Link to={ROUTES.customerDetail(row.code)} className="customer-list__code">
        {row.code}
      </Link>
    ),
  },
  {
    key: 'name',
    header: 'Tên khách hàng',
    render: (row) => row.name,
  },
  { key: 'taxCode', header: 'Mã số thuế', render: (row) => row.taxCode },
  {
    key: 'status',
    header: 'Trạng thái',
    render: (row) => <StatusBadge label={CUSTOMER_STATUS_BADGE[row.status].label} tone={CUSTOMER_STATUS_BADGE[row.status].tone} />,
  },
  { key: 'updatedAt', header: 'Cập nhật lần cuối', render: (row) => row.updatedAt ? formatDateTime(row.updatedAt).slice(0, 10) : '—' },
];

type LoadState =
  | { kind: 'loading' }
  | { kind: 'ok'; result: CustomerSearchResult }
  | { kind: 'error'; reference?: string }
  | { kind: 'forbidden' };

/** UC-CUS-05 · Tìm khách hàng phục vụ công việc Kinh doanh – frame 05.1 → 05.4. */
export function CustomerListPage() {
  const { user, can } = useAuth();
  const [selectedCode, setSelectedCode] = useState<string>();
  const actorKey = user ? [user.id, user.signedInAt, user.department, ...user.roles, ...[...user.permissions].sort()].join('|') : '';
  const { endSession } = useSession();
  // Trưởng phòng (có quyền đổi trạng thái) xem cả phòng; nhân viên chỉ xem khách hàng mình phụ trách.
  const scopeText = can('customers.change-status') ? 'Phòng Kinh doanh' : 'Khách hàng bạn phụ trách';
  const [searchParams, setSearchParams] = useSearchParams();
  const query = useMemo(() => readCustomerQuery(searchParams), [searchParams]);
  const problems = useMemo(() => validateCustomerQuery(query), [query]);
  const queryKey = toCustomerQueryParams(query).toString();
  const createOpen = can('customers.create') && searchParams.get('tao') === '1';

  const [draft, setDraft] = useState(query.keyword);
  const [showUpdated, setShowUpdated] = useState(false);
  const [state, setState] = useState<LoadState>({ kind: 'loading' });
  // Kết quả cuối cùng hợp lệ, giữ hiển thị trong lúc tải trang mới.
  const lastResult = useRef<CustomerSearchResult | null>(null);
  const resultScope = useRef('');
  const [retryCount, setRetryCount] = useState(0);
  const [created, setCreated] = useState<{ actorKey: string; code: string; replayed: boolean } | null>(null);
  const requestId = useRef(0);

  function openCreate() {
    const params = new URLSearchParams(searchParams);
    params.set('tao', '1');
    setCreated(null);
    setSearchParams(params, { replace: true });
  }

  function closeCreate() {
    const params = new URLSearchParams(searchParams);
    params.delete('tao');
    setSearchParams(params, { replace: true });
  }

  useEffect(() => setDraft(query.keyword), [query.keyword]);

  useEffect(() => {
    if (!user || problems.length > 0) return;
    const id = ++requestId.current;
    setState({ kind: 'loading' });
    customersApi
      .search({ ...query, userId: user.id, signedInAt: user.signedInAt, retry: retryCount > 0 })
      .then((result) => {
        if (id !== requestId.current) return;
        resultScope.current = actorKey;
        lastResult.current = result;
        setState({ kind: 'ok', result });
      })
      .catch((error) => {
        if (id !== requestId.current) return;
        if (error instanceof CustomerSearchError && error.code === 'SESSION_ENDED') endSession(error.sessionStatus ?? 'expired');
        else if (error instanceof CustomerSearchError && error.code === 'FORBIDDEN') setState({ kind: 'forbidden' });
        else setState({ kind: 'error', reference: error instanceof CustomerSearchError ? error.reference : undefined });
      });
    return () => { requestId.current++; };
    // Actor scope and URL fully determine this read; never reuse another session's result.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [queryKey, retryCount, actorKey, endSession]);

  function update(patch: Partial<CustomerSearchQuery>) {
    const next = { ...query, ...patch };
    // Đổi điều kiện lọc hay số dòng thì về trang 1.
    if (!('page' in patch)) next.page = 1;
    setRetryCount(0);
    const target = toCustomerQueryParams(next);
    if (!('status' in patch)) searchParams.getAll('trang-thai-chon').forEach(status => target.append('trang-thai-chon', status));
    setSearchParams(target);
  }

  useEffect(() => {
    if (createOpen || draft.trim() === query.keyword) return;
    const timer = window.setTimeout(() => update({ keyword: draft.trim() }), 250);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [draft, queryKey, createOpen]);

  function clearFilters() {
    setDraft('');
    setRetryCount(0);
    setSearchParams(new URLSearchParams());
  }

  const filtered =
    query.keyword !== '' || query.status !== DEFAULT_CUSTOMER_QUERY.status || query.sort !== DEFAULT_CUSTOMER_QUERY.sort;
  const shown = resultScope.current !== actorKey ? null : state.kind === 'ok' ? state.result : state.kind === 'loading' ? lastResult.current : null;
  const selected = shown?.items.find(row => row.code === selectedCode);
  const statusLabel = STATUS_OPTIONS.find((o) => o.value === query.status)?.label ?? '';
  const columns = showUpdated ? COLUMNS : COLUMNS.filter(column => column.key !== 'updatedAt');

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Danh sách khách hàng</h1>
        </div>
        {can('customers.create') && !createOpen && (
          <div className="page-header__actions">
            <Button onClick={openCreate}><Icon name="user-plus" size={16} /> Thêm khách hàng</Button>
          </div>
        )}
      </div>

      {createOpen && <CustomerCreateForm onClose={closeCreate} onCreated={(code, replayed) => {
        setCreated({ actorKey, code, replayed });
        setRetryCount(count => count + 1);
        closeCreate();
      }} />}
      {created?.actorKey === actorKey && <Alert tone="success" title="Đã tạo khách hàng">
        {created.replayed && 'Đây là kết quả của yêu cầu đã xử lý trước đó. '}
        <Link className="alert__link" to={ROUTES.customerDetail(created.code)}>Xem {created.code}</Link>
      </Alert>}

      {!createOpen && <>
      <div className="customer-lookup-toolbar">
      <ListFilters search={
        <label className="customer-filters__search">
          <Icon name="search" />
          <span className="visually-hidden">Từ khóa</span>
          <input
            type="search"
            value={draft}
            maxLength={KEYWORD_MAX_LENGTH}
            placeholder="Tìm mã, tên khách hàng, mã số thuế…"
            onChange={(e) => setDraft(e.target.value)}
          />
          {draft && (
            <button type="button" className="customer-filters__clear" aria-label="Xóa từ khóa" onClick={() => setDraft('')}>
              <Icon name="x" size={16} />
            </button>
          )}
        </label>
      }>
        <SingleChoiceFilter label="Trạng thái" options={STATUS_OPTIONS} value={query.status} onChange={status => update({ status })} />
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới"
          disabled={state.kind === 'loading' || problems.length > 0} onClick={() => setRetryCount(n => n + 1)}><Icon name="refresh" size={16} /></Button>
      </ListFilters>
      </div>

      {problems.length > 0 && (
        <Alert
          tone="warning"
          title="Điều kiện tìm kiếm không hợp lệ"
          action={
            <button type="button" className="alert__link" onClick={clearFilters}>
              Đặt lại điều kiện
            </button>
          }
        >
          {problems.join(' ')} Hệ thống chưa chạy truy vấn cho tới khi điều kiện được sửa.
        </Alert>
      )}

      {problems.length === 0 && (
        <section className="customer-results customer-lookup-surface" aria-label="Kết quả tra cứu" aria-busy={state.kind === 'loading'}>
          <div className="customer-results__header">
            <h2>{shown ? `${shown.total} khách hàng` : state.kind === 'loading' ? 'Đang tải danh sách…' : 'Kết quả'}</h2>
            <div className="customer-results__controls">
              <p>{scopeText}</p>
              <Button variant="ghost" className="btn--icon" aria-label="Cột cập nhật lần cuối" title="Cập nhật lần cuối"
                aria-pressed={showUpdated} onClick={() => setShowUpdated(value => !value)}><Icon name="grid" size={16} /></Button>
            </div>
          </div>

          {state.kind === 'error' && (
            <div className="customer-results__message">
              <Alert
                tone="danger"
                title="Chưa truy xuất được danh sách khách hàng"
                action={
                  <button type="button" className="alert__link" onClick={() => setRetryCount((n) => n + 1)}>
                    Thử lại
                  </button>
                }
              >
                {state.reference ? `Mã lỗi ${state.reference}.` : 'Hãy thử lại.'}
              </Alert>
            </div>
          )}

          {state.kind === 'forbidden' && (
            <div className="customer-results__message">
              <Alert tone="danger" title="Không có quyền tra cứu khách hàng">
                Quyền của tài khoản đã thay đổi; hệ thống không hiển thị bản ghi hay số lượng ngoài quyền.
              </Alert>
            </div>
          )}

          {shown && state.kind !== 'error' && state.kind !== 'forbidden' && shown.total === 0 && (
            <div className="customer-empty">
              <span className="customer-empty__icon">
                <Icon name="search" />
              </span>
              <h3>Không tìm thấy khách hàng phù hợp</h3>
              <p>
                {query.keyword
                  ? `Không có khách hàng nào trong phạm vi của bạn khớp "${query.keyword}" với ${query.status === 'all' ? 'mọi trạng thái' : `trạng thái ${statusLabel}`}.`
                  : `Chưa có khách hàng ${query.status === 'all' ? '' : statusLabel} nào trong phạm vi của bạn.`}
                {query.status !== 'all' && ' Thử đổi từ khóa hoặc chọn "Tất cả" trạng thái.'}
              </p>
              <div className="customer-empty__actions">
                {filtered && (
                  <Button variant="secondary" onClick={clearFilters}>
                    Xóa bộ lọc
                  </Button>
                )}
              </div>
            </div>
          )}

          {shown && state.kind !== 'error' && state.kind !== 'forbidden' && shown.total > 0 && (
            <div className="record-preview-layout"><div className={showUpdated ? 'customer-lookup-table customer-lookup-table--updated' : 'customer-lookup-table'}>
            <DataTable columns={columns} rows={shown.items} rowKey={(row) => row.code}
              paginate={false} onRowClick={row => setSelectedCode(row.code)}
              rowClassName={row => row.code === selected?.code ? 'record-row--selected' : undefined}
              sortableKeys={columns.map(column => column.key)}
              sort={{ key: query.sort.startsWith("updated-") ? "updatedAt" : query.sort.split("-")[0], descending: query.sort.endsWith("-desc") }}
              onSort={sort => update({ sort: ((sort.key === "updatedAt" ? "updated" : sort.key) + (sort.descending ? "-desc" : "-asc")) as CustomerSort })} />
            </div>{selected && <QuickPreview title="Thông tin khách hàng" name={selected.name} code={selected.code}
              to={ROUTES.customerDetail(selected.code)} onClose={() => setSelectedCode(undefined)}
              fields={[['Trạng thái', <StatusBadge {...CUSTOMER_STATUS_BADGE[selected.status]} />],
                ['Mã số thuế', selected.taxCode], ['Địa chỉ', selected.address]]} />}</div>
          )}
      {shown && shown.total > 0 && (
        <Pagination
          page={shown.page}
          total={shown.total}
          size={shown.size}
          arrows
          unit={query.keyword ? 'kết quả' : 'khách hàng'}
          disabled={state.kind === 'loading'}
          onPageChange={(page) => update({ page })}
        />
      )}
        </section>
      )}
      </>}
    </>
  );
}
