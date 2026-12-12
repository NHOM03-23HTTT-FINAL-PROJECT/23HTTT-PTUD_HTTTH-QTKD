import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { sessionStore } from '@/lib/auth/session';
import { Button, ButtonLink } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { areasApi } from '../api/areasApi';
import { areaImportApi, type AreaImportCheck, type AreaImportResult } from '../api/areaImportApi';
import { AreaImportDialog } from '../components/AreaImportDialog';
import { LevelBadge } from '../components/HierarchyChain';
import {
  AREA_PAGE_SIZE,
  AreaSearchError,
  type Area,
  type AreaListItem,
  type AreaSearchQuery,
  type AreaSearchResult,
  type AreaStaffingFilter,
  type AreaStatusFilter,
  type AreaTypeCode,
} from '../types/area';
import { AREA_TYPES, areaIcon, areaTypeLabel, formatAreaNumber, formatCapacity, getAreaStatusBadge } from '../utils/areaFormat';
import { Component, type ErrorInfo, type ReactNode } from 'react';
import { formatDateTime } from '@/utils/format';
import './Areas.css';


interface ErrorBoundaryProps {
  children: ReactNode;
}
interface ErrorBoundaryState {
  hasError: boolean;
}
class AreaErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  constructor(props: ErrorBoundaryProps) {
    super(props);
    this.state = { hasError: false };
  }
  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }
  componentDidCatch(error: Error, errorInfo: ErrorInfo) {
    console.error('AreaErrorBoundary caught error:', error, errorInfo);
  }
  render() {
    if (this.state.hasError) {
      return (
        <div className="area-empty area-empty--inline">
          <span className="area-empty__icon area-empty__icon--danger">
            <Icon name="x-circle" />
          </span>
          <h3>Không thể kết xuất dữ liệu khu vực</h3>
          <p>Định dạng dữ liệu không tương thích. Vui lòng thử lại hoặc tải lại trang.</p>
          <Button onClick={() => this.setState({ hasError: false })}>Thử lại</Button>
        </div>
      );
    }
    return this.props.children;
  }
}

type LookupVariant = 'list' | 'lookup' | 'hierarchy' | 'change-parent' | 'assign-staff';
type ViewMode = 'table' | 'tree';

const STATUS_OPTIONS: { value: AreaStatusFilter; label: string }[] = [
  { value: 'active', label: 'Hoạt động' },
  { value: 'suspended', label: 'Tạm ngưng' },
  { value: 'all', label: 'Tất cả' },
];

const STAFFING_OPTIONS: { value: AreaStaffingFilter; label: string }[] = [
  { value: '', label: 'Tất cả' },
  { value: 'unassigned', label: 'Chưa có người phụ trách' },
  { value: 'expiring', label: 'Sắp hết hạn (30 ngày)' },
];

const RESULT_SUFFIX: Record<AreaStatusFilter, string> = {
  active: 'khu vực đang hoạt động',
  suspended: 'khu vực tạm ngưng',
  all: 'khu vực',
};

const DEFAULT_QUERY: AreaSearchQuery = { keyword: '', status: 'active', type: '', parentCode: '', page: 1, customer: '', contract: '' };

const KEYWORD_MAX_LENGTH = 100;
const DEBOUNCE_MS = 400;

function readQuery(params: URLSearchParams): AreaSearchQuery {
  const status = params.get('status');
  const type = params.get('type');
  const staffing = params.get('staffing');
  return {
    keyword: (params.get('q') ?? '').slice(0, KEYWORD_MAX_LENGTH),
    status: status === 'suspended' || status === 'all' ? status : 'active',
    type: AREA_TYPES.some((t) => t.value === type) ? (type as AreaTypeCode) : '',
    parentCode: params.get('parent') ?? '',
    page: Math.max(1, Number(params.get('page')) || 1),
    incomplete: params.get('missing') === 'info',
    assignedOnly: params.get('scope') === 'assigned',
    staffing: staffing === 'unassigned' || staffing === 'expiring' ? staffing : '',
    customer: (params.get('customer') ?? '').slice(0, KEYWORD_MAX_LENGTH),
    contract: (params.get('contract') ?? '').slice(0, KEYWORD_MAX_LENGTH),
  };
}

function toParams(query: AreaSearchQuery, view: ViewMode, defaultView: ViewMode): URLSearchParams {
  const params = new URLSearchParams();
  if (query.keyword) params.set('q', query.keyword);
  if (query.status !== 'active') params.set('status', query.status);
  if (query.type) params.set('type', query.type);
  if (query.parentCode) params.set('parent', query.parentCode);
  if (query.incomplete) params.set('missing', 'info');
  if (query.assignedOnly) params.set('scope', 'assigned');
  if (query.staffing) params.set('staffing', query.staffing);
  if (query.customer) params.set('customer', query.customer);
  if (query.contract) params.set('contract', query.contract);
  if (query.page > 1) params.set('page', String(query.page));
  if (view !== defaultView) params.set('view', view);
  return params;
}

const VARIANT_TEXT: Record<LookupVariant, { crumb: string; title: string; defaultView: ViewMode }> = {
  list: { crumb: 'Danh sách khu vực', title: 'Danh sách khu vực khai thác', defaultView: 'table' },
  lookup: { crumb: 'Tra cứu khu vực', title: 'Tra cứu khu vực khai thác', defaultView: 'table' },
  hierarchy: { crumb: 'Sơ đồ phân cấp', title: 'Sơ đồ phân cấp mặt bằng', defaultView: 'tree' },
  'change-parent': { crumb: 'Đổi khu vực cha', title: 'Chọn khu vực cần đổi khu vực cha', defaultView: 'table' },
  'assign-staff': { crumb: 'Phân công nhân sự', title: 'Chọn khu vực cần phân công nhân sự', defaultView: 'table' },
};

type LoadState = { kind: 'loading' } | { kind: 'ok'; result: AreaSearchResult } | { kind: 'error' } | { kind: 'forbidden' };

/**
 * UC-ARE-12 · Tra cứu danh sách và tìm kiếm khu vực khai thác (12.1 → 12.6), dùng chung cho "Danh sách khu vực" (01.0)
 * và "Sơ đồ phân cấp" (12.3 – dạng cây). Điều kiện tìm kiếm nằm trên URL để giữ khi quay lại từ trang chi tiết.
 */
export function AreaLookupPage({ variant }: { variant: LookupVariant }) {
  const { user, can } = useAuth();
  const { endSession } = useSession();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const text = VARIANT_TEXT[variant];
  const query = useMemo(() => readQuery(searchParams), [searchParams]);
  const view: ViewMode = searchParams.get('view') === 'tree' ? 'tree' : searchParams.get('view') === 'table' ? 'table' : text.defaultView;
  const queryKey = `${searchParams.toString()}|${view}`;
  const canCreate = can('areas.create');
  const managerAction = variant === 'change-parent' ? 'parent' : variant === 'assign-staff' ? 'staff' : null;
  const detailTarget = (code: string) => `${ROUTES.areaDetail(code)}${managerAction ? `?action=${managerAction}` : ''}`;

  const [draft, setDraft] = useState(query.keyword);
  const [customerDraft, setCustomerDraft] = useState(query.customer ?? '');
  const [contractDraft, setContractDraft] = useState(query.contract ?? '');
  const [state, setState] = useState<LoadState>({ kind: 'loading' });
  const [retryCount, setRetryCount] = useState(0);
  const [importing, setImporting] = useState(false);
  const [imported, setImported] = useState<{ result: AreaImportResult; checked: AreaImportCheck } | null>(null);
  const lastResult = useRef<AreaSearchResult | null>(null);
  const requestId = useRef(0);
  const searchInput = useRef<HTMLInputElement>(null);
  const [tree, setTree] = useState<Area[]>(() => areasApi.getTree());
  useEffect(() => {
    areasApi.fetchTreeAsync?.().then((t) => {
      if (t?.length) setTree(t);
    });
  }, []);
  const parentOptions = useMemo(() => tree.filter((a) => a.level < 3), [tree]);

  useEffect(() => setDraft(query.keyword), [query.keyword]);
  useEffect(() => setCustomerDraft(query.customer ?? ''), [query.customer]);
  useEffect(() => setContractDraft(query.contract ?? ''), [query.contract]);

  // Tự tìm sau khi ngừng gõ (debounce – 12.2).
  useEffect(() => {
    if (draft.trim() === query.keyword) return;
    const timer = window.setTimeout(() => update({ keyword: draft.trim() }), DEBOUNCE_MS);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [draft]);

  useEffect(() => {
    if (!user) return;
    const id = ++requestId.current;
    setState({ kind: 'loading' });
    areasApi
      .search({ ...query, userId: user.id, signedInAt: user.signedInAt, all: view === 'tree', retry: retryCount > 0 })
      .then((result) => {
        if (id !== requestId.current) return;
        lastResult.current = result;
        setState({ kind: 'ok', result });
      })
      .catch((error) => {
        if (id !== requestId.current) return;
        if (error instanceof AreaSearchError && error.code === 'SESSION_ENDED' && sessionStore.isSignedOut()) endSession(error.sessionStatus ?? 'expired');
        else if (error instanceof AreaSearchError && error.code === 'FORBIDDEN') setState({ kind: 'forbidden' });
        else setState({ kind: 'error' });
      });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [queryKey, retryCount, user?.id]);

  function update(patch: Partial<AreaSearchQuery>, nextView: ViewMode = view) {
    const next = { ...query, ...patch };
    if (!('page' in patch)) next.page = 1;
    setRetryCount(0);
    setSearchParams(toParams(next, nextView, text.defaultView));
  }

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    update({ keyword: draft.trim(), customer: customerDraft.trim(), contract: contractDraft.trim() });
  }

  function reset() {
    setDraft('');
    setCustomerDraft('');
    setContractDraft('');
    setRetryCount(0);
    setSearchParams(toParams(DEFAULT_QUERY, view, text.defaultView));
  }

  const filtered = query.keyword !== '' || query.status !== DEFAULT_QUERY.status || query.type !== '' || query.parentCode !== '' || !!query.incomplete || !!query.assignedOnly || !!query.staffing
    || !!query.customer || !!query.contract;
  const shown = state.kind === 'ok' ? state.result : state.kind === 'loading' ? lastResult.current : null;
  const subtitle =
    variant === 'change-parent'
      ? 'Tìm và chọn khu vực cần điều chỉnh phân cấp. Hệ thống sẽ mở trực tiếp thao tác đổi khu vực cha.'
      : variant === 'assign-staff'
        ? 'Tìm và chọn khu vực đang hoạt động để mở trực tiếp thao tác phân công nhân sự phụ trách.'
        : variant === 'list'
      ? 'Danh mục mặt bằng, bến bãi do Phòng Khai thác quản lý. Chọn một dòng để xem chi tiết (UC-ARE-13).'
      : canCreate
        ? 'Tìm theo mã hoặc tên (không phân biệt hoa/thường, có dấu hoặc không dấu). Chọn một dòng để xem chi tiết (UC-ARE-13).'
        : 'Chế độ chỉ xem – dùng để chọn khu vực khi lập hợp đồng, bảng giá. Chọn một dòng để xem chi tiết (UC-ARE-13).';
  const parentLabel = parentOptions.find((a) => a.code === query.parentCode);

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Khu vực khai thác</span>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          {text.crumb}
        </span>
      </nav>

      <div className="page-header">
        <div className="page-header__title">
          <h1>{text.title}</h1>
          <p>{subtitle}</p>
        </div>
        <div className="page-header__actions">
          {variant === 'list' ? (
            <ButtonLink to={ROUTES.areaHierarchy} variant="secondary">
              Xem sơ đồ phân cấp
            </ButtonLink>
          ) : (
            <div className="area-segmented" role="radiogroup" aria-label="Kiểu hiển thị">
              {(['table', 'tree'] as ViewMode[]).map((mode) => (
                <button
                  key={mode}
                  type="button"
                  role="radio"
                  aria-checked={view === mode}
                  className={view === mode ? 'area-segmented__option area-segmented__option--active' : 'area-segmented__option'}
                  onClick={() => update({ page: 1 }, mode)}
                >
                  {mode === 'table' ? 'Dạng bảng' : 'Sơ đồ cây'}
                </button>
              ))}
            </div>
          )}
          {canCreate && !managerAction && <Button variant="secondary" onClick={() => setImporting(true)}>Nhập từ tập tin</Button>}
          {canCreate && !managerAction && <ButtonLink to={ROUTES.areaCreate}>Thêm mới khu vực</ButtonLink>}
        </div>
      </div>

      {imported && <ImportSummary {...imported} />}
      {importing && (
        <AreaImportDialog
          onClose={() => setImporting(false)}
          onImported={(result, checked) => {
            setImporting(false);
            setImported({ result, checked });
            setRetryCount((n) => n + 1);
            areasApi.fetchTreeAsync?.().then((t) => {
              if (t?.length) setTree(t);
            });
          }}
        />
      )}

      <form className="area-filters" role="search" onSubmit={handleSearch}>
        <div className="area-filters__row">
          <label className="area-filters__search">
            <Icon name="search" />
            <span className="visually-hidden">Từ khóa</span>
            <input
              ref={searchInput}
              type="search"
              value={draft}
              maxLength={KEYWORD_MAX_LENGTH}
              placeholder="Tìm theo mã hoặc tên khu vực (có dấu / không dấu)"
              onChange={(e) => setDraft(e.target.value)}
            />
            {draft && (
              <button type="button" className="area-filters__clear" aria-label="Xóa từ khóa" onClick={() => update({ keyword: '' })}>
                <Icon name="x" size={16} />
              </button>
            )}
          </label>
          <div className="area-segmented" role="radiogroup" aria-label="Trạng thái">
            {STATUS_OPTIONS.map((option) => (
              <button
                key={option.value}
                type="button"
                role="radio"
                aria-checked={query.status === option.value}
                className={query.status === option.value ? 'area-segmented__option area-segmented__option--active' : 'area-segmented__option'}
                onClick={() => update({ status: option.value, keyword: draft.trim() })}
              >
                {option.label}
              </button>
            ))}
          </div>
          <label className={query.type ? 'area-filters__select area-filters__select--active' : 'area-filters__select'}>
            <span className="visually-hidden">Loại mặt bằng</span>
            <select value={query.type} onChange={(e) => update({ type: e.target.value as AreaTypeCode | '' })}>
              <option value="">Loại mặt bằng: Tất cả</option>
              {AREA_TYPES.map((t) => (
                <option key={t.value} value={t.value}>
                  Loại mặt bằng: {t.label}
                </option>
              ))}
            </select>
            <Icon name="chevron" />
          </label>
          <label className={query.parentCode ? 'area-filters__select area-filters__select--active' : 'area-filters__select'}>
            <span className="visually-hidden">Khu vực cấp cha</span>
            <select value={query.parentCode} onChange={(e) => update({ parentCode: e.target.value })}>
              <option value="">Khu vực cấp cha: Tất cả</option>
              {parentOptions.map((a) => (
                <option key={a.code} value={a.code}>
                  {a.level === 2 ? '  ' : ''}
                  {a.code} · {a.name}
                </option>
              ))}
            </select>
            <Icon name="chevron" />
          </label>
          <label className={query.incomplete ? 'area-filters__select area-filters__select--active' : 'area-filters__select'}>
            <span className="visually-hidden">Thông số kỹ thuật</span>
            <select value={query.incomplete ? 'info' : ''} onChange={(e) => update({ incomplete: e.target.value === 'info' })}>
              <option value="">Thông số: Tất cả</option>
              <option value="info">Thông số: Thiếu diện tích hoặc sức chứa</option>
            </select>
            <Icon name="chevron" />
          </label>
          {user?.primaryRole.code === 'NV_KT' && (
            <label className={query.assignedOnly ? 'area-filters__select area-filters__select--active' : 'area-filters__select'}>
              <span className="visually-hidden">Phạm vi phân công</span>
              <select value={query.assignedOnly ? 'assigned' : ''} onChange={(e) => update({ assignedOnly: e.target.value === 'assigned' })}>
                <option value="">Phạm vi: Gồm khu vực con</option>
                <option value="assigned">Phạm vi: Phân công trực tiếp</option>
              </select>
              <Icon name="chevron" />
            </label>
          )}
          {user?.primaryRole.code === 'TP_KT' && (
            <label className={query.staffing ? 'area-filters__select area-filters__select--active' : 'area-filters__select'}>
              <span className="visually-hidden">Phân công nhân sự</span>
              <select value={query.staffing ?? ''} onChange={(e) => update({ staffing: e.target.value as AreaStaffingFilter })}>
                {STAFFING_OPTIONS.map((option) => (
                  <option key={option.value} value={option.value}>
                    Phân công: {option.label}
                  </option>
                ))}
              </select>
              <Icon name="chevron" />
            </label>
          )}
          <button type="button" className="area-filters__reset" onClick={reset}>
            Đặt lại
          </button>
          <Button type="submit">Tìm kiếm</Button>
        </div>
        <div className="area-filters__row">
          <label className="area-filters__search">
            <Icon name="users" />
            <span className="visually-hidden">Khách hàng</span>
            <input
              type="search"
              value={customerDraft}
              maxLength={KEYWORD_MAX_LENGTH}
              placeholder="Khách hàng: mã, tên hoặc mã số thuế"
              onChange={(e) => setCustomerDraft(e.target.value)}
            />
          </label>
          <label className="area-filters__search">
            <Icon name="file" />
            <span className="visually-hidden">Hợp đồng</span>
            <input
              type="search"
              value={contractDraft}
              maxLength={KEYWORD_MAX_LENGTH}
              placeholder="Hợp đồng: mã hoặc tiêu đề"
              onChange={(e) => setContractDraft(e.target.value)}
            />
          </label>
        </div>

        {filtered && (
          <div className="area-chips">
            <span className="area-chips__label">Đang lọc:</span>
            {query.keyword && <Chip label={`Từ khóa: "${query.keyword}"`} onRemove={() => update({ keyword: '' })} />}
            <Chip
              label={`Trạng thái: ${STATUS_OPTIONS.find((o) => o.value === query.status)!.label}`}
              onRemove={query.status === 'active' ? undefined : () => update({ status: 'active' })}
            />
            {query.staffing && <Chip label={`Phân công: ${STAFFING_OPTIONS.find((o) => o.value === query.staffing)!.label}`} onRemove={() => update({ staffing: '' })} />}
            {query.assignedOnly && <Chip label="Phân công trực tiếp" onRemove={() => update({ assignedOnly: false })} />}
            {query.incomplete && <Chip label="Thiếu diện tích hoặc sức chứa" onRemove={() => update({ incomplete: false })} />}
            {query.customer && <Chip label={`Khách hàng: "${query.customer}"`} onRemove={() => update({ customer: '' })} />}
            {query.contract && <Chip label={`Hợp đồng: "${query.contract}"`} onRemove={() => update({ contract: '' })} />}
            {query.type && <Chip label={`Loại:${areaTypeLabel(query.type)}`} onRemove={() => update({ type: '' })} />}
            {query.parentCode && (
              <Chip label={`Khu vực cha: ${parentLabel?.name ?? query.parentCode}`} onRemove={() => update({ parentCode: '' })} />
            )}
          </div>
        )}
      </form>

      {state.kind === 'forbidden' ? (
        <Alert tone="danger" title="Không có quyền tra cứu khu vực">
          Quyền của tài khoản đã thay đổi; hệ thống không hiển thị dữ liệu khu vực.
        </Alert>
      ) : (
        <section className="area-results" aria-busy={state.kind === 'loading'}>
          <div className="area-results__header">
            <h2>
              {state.kind === 'error'
                ? 'Kết quả'
                : !shown
                  ? 'Đang tải danh sách…'
                  : view === 'tree'
                    ? `Sơ đồ phân cấp mặt bằng · ${shown.total} ${RESULT_SUFFIX[query.status]}`
                    : `Kết quả: ${shown.total} ${RESULT_SUFFIX[query.status]}`}
            </h2>
            {state.kind !== 'error' && (
              <p>
                {view === 'tree'
                  ? 'Mở rộng / thu gọn từng nhánh'
                  : query.keyword
                    ? `Khớp không phân biệt dấu với "${query.keyword}"`
                    : 'Sắp xếp: Thứ tự phân cấp'}
              </p>
            )}
          </div>

          {state.kind === 'error' && (
            <div className="area-empty area-empty--inline">
              <span className="area-empty__icon area-empty__icon--danger">
                <Icon name="x-circle" />
              </span>
              <h3>Không tải được danh sách khu vực</h3>
              <p>Kết nối tới cơ sở dữ liệu bị gián đoạn. Điều kiện tìm kiếm của bạn được giữ nguyên.</p>
              <Button onClick={() => setRetryCount((n) => n + 1)}>Tải lại trang</Button>
            </div>
          )}

          {state.kind !== 'error' && shown && shown.total === 0 && (
            <div className="area-empty area-empty--inline">
              <span className="area-empty__icon area-empty__icon--neutral">
                <Icon name="search" />
              </span>
              <h3>Không tìm thấy khu vực nào phù hợp với điều kiện tìm kiếm</h3>
              <p>Vui lòng thử lại với từ khóa hoặc bộ lọc khác.</p>
              <div className="area-empty__actions">
                <Button variant="secondary" onClick={() => searchInput.current?.focus()}>
                  Điều chỉnh điều kiện
                </Button>
                <button type="button" className="area-filters__reset" onClick={reset}>
                  Đặt lại bộ lọc
                </button>
              </div>
            </div>
          )}

          {state.kind !== 'error' && shown && shown.total > 0 && view === 'table' && (
            <AreaErrorBoundary><LookupTable rows={shown.items} targetFor={detailTarget} onOpen={(code) => navigate(detailTarget(code))} /></AreaErrorBoundary>
          )}
          {state.kind !== 'error' && shown && shown.total > 0 && view === 'tree' && (
            <AreaErrorBoundary><LookupTree key={queryKey} result={shown} expandAll={filtered} onOpen={(code) => navigate(detailTarget(code))} /></AreaErrorBoundary>
          )}
        </section>
      )}

      {view === 'table' && state.kind !== 'error' && shown && shown.total > 0 && (
        <Pagination
          page={shown.page}
          total={shown.total}
          size={AREA_PAGE_SIZE}
          sizes={[AREA_PAGE_SIZE]}
          unit="khu vực"
          disabled={state.kind === 'loading'}
          onPageChange={(page) => update({ page })}
          onSizeChange={() => undefined}
        />
      )}
    </>
  );
}

function Chip({ label, onRemove }: { label: string; onRemove?: () => void }) {
  return (
    <span className="area-chip">
      {label}
      {onRemove && (
        <button type="button" aria-label={`Bỏ điều kiện ${label}`} onClick={onRemove}>
          <Icon name="x" size={14} />
        </button>
      )}
    </span>
  );
}

function openOnKey(event: KeyboardEvent, open: () => void) {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault();
    open();
  }
}

/** 12.1 · Bảng kết quả: nhấp một dòng để mở chi tiết khu vực (UC-ARE-13). */
function LookupTable({ rows, targetFor, onOpen }: { rows: AreaListItem[]; targetFor: (code: string) => string; onOpen: (code: string) => void }) {
  return (
    <div className="lookup-table__wrap">
      <table className="lookup-table">
        <thead>
          <tr>
            <th scope="col">Mã khu vực</th>
            <th scope="col">Tên khu vực</th>
            <th scope="col">Loại mặt bằng</th>
            <th scope="col">Khu vực cấp cha</th>
            <th scope="col">Cấp</th>
            <th scope="col">Diện tích (m²)</th>
            <th scope="col">Sức chứa</th>
            <th scope="col">Phân khu con</th>
            <th scope="col">Trạng thái</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.code} tabIndex={0} onClick={() => onOpen(row.code)} onKeyDown={(e) => openOnKey(e, () => onOpen(row.code))}>
              <td>
                <Link to={targetFor(row.code)} className="area-code" onClick={(e) => e.stopPropagation()}>
                  {row.code}
                </Link>
              </td>
              <td>{row.name}</td>
              <td>{areaTypeLabel(row.type)}</td>
              <td>{row.parentCode ?? '—'}</td>
              <td>{row.level}</td>
              <td>{formatAreaNumber(row.areaSize)}</td>
              <td>{formatCapacity(row.capacity, row.capacityUnit)}</td>
              <td>{row.childCount}</td>
              <td>
                {(() => { const b = getAreaStatusBadge(row.status); return <StatusBadge label={b.label} tone={b.tone} />; })()}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

type LookupTreeProps = {
  result: AreaSearchResult;
  /** Đang lọc: mở hết các nhánh để thấy mọi kết quả; mặc định chỉ mở nhánh đầu tiên. */
  expandAll: boolean;
  onOpen: (code: string) => void;
};

/** 12.3 · Sơ đồ cây Cấp 1 → Cấp 2 → Cấp 3 theo đúng bộ lọc; khu vực cha không khớp điều kiện hiển thị mờ để giữ ngữ cảnh. */
function LookupTree({ result, expandAll, onOpen }: LookupTreeProps) {
  const nodes = useMemo(() => {
    const matched = new Set(result.items.map((a) => a.code));
    const all = [...result.items, ...result.context];
    const byParent = new Map<string | null, AreaListItem[]>();
    const codes = new Set(all.map((a) => a.code));
    for (const area of all) {
      // Khu vực có cha không nằm trong kết quả (lọc theo khu vực cha) được đặt ở gốc của cây.
      const parent = area.parentCode && codes.has(area.parentCode) ? area.parentCode : null;
      byParent.set(parent, [...(byParent.get(parent) ?? []), area]);
    }
    for (const list of byParent.values()) list.sort((a, b) => a.code.localeCompare(b.code));
    return { matched, byParent };
  }, [result]);

  const [expanded, setExpanded] = useState<Set<string>>(() => {
    const parents = [...nodes.byParent.keys()].filter((k): k is string => k !== null);
    if (expandAll) return new Set(parents);
    const first = nodes.byParent.get(null)?.[0];
    if (!first) return new Set();
    return new Set([first.code, ...(nodes.byParent.get(first.code) ?? []).map((c) => c.code)]);
  });

  function toggle(code: string) {
    setExpanded((current) => {
      const next = new Set(current);
      if (next.has(code)) next.delete(code);
      else next.add(code);
      return next;
    });
  }

  const rows: { area: AreaListItem; depth: number }[] = [];
  const visitedNodes = new Set<string>();
  const visit = (parent: string | null, depth: number) => {
    if (depth > 10) return;
    for (const area of nodes.byParent.get(parent) ?? []) {
      if (visitedNodes.has(area.code)) continue;
      visitedNodes.add(area.code);
      rows.push({ area, depth });
      if (expanded.has(area.code)) visit(area.code, depth + 1);
    }
  };
  visit(null, 0);

  return (
    <div className="lookup-table__wrap">
      <table className="lookup-table lookup-tree" role="treegrid">
        <thead>
          <tr>
            <th scope="col">Khu vực (Cấp 1 → Cấp 2 → Cấp 3)</th>
            <th scope="col">Loại mặt bằng</th>
            <th scope="col">Cấp</th>
            <th scope="col">Diện tích (m²)</th>
            <th scope="col">Sức chứa</th>
            <th scope="col">Phân khu con</th>
            <th scope="col">Trạng thái</th>
          </tr>
        </thead>
        <tbody>
          {rows.map(({ area, depth }) => {
            const hasChildren = (nodes.byParent.get(area.code) ?? []).length > 0;
            const open = expanded.has(area.code);
            const context = !nodes.matched.has(area.code);
            return (
              <tr key={area.code} aria-level={depth + 1} aria-expanded={hasChildren ? open : undefined} className={context ? 'lookup-tree__context' : undefined}>
                <td>
                  <span className="lookup-tree__cell" style={{ paddingLeft: depth * 28 }}>
                    {hasChildren ? (
                      <button
                        type="button"
                        className={open ? 'area-tree__toggle area-tree__toggle--open' : 'area-tree__toggle'}
                        aria-label={open ? `Thu gọn ${area.name}` : `Mở rộng ${area.name}`}
                        onClick={() => toggle(area.code)}
                      >
                        <Icon name="chevron" size={16} />
                      </button>
                    ) : (
                      <span className="area-tree__toggle-space" aria-hidden />
                    )}
                    <Icon name={areaIcon(area)} className="area-tree__icon" />
                    <button type="button" className="lookup-tree__name" onClick={() => onOpen(area.code)}>
                      <span>{area.name}</span>
                      <span className="area-code">{area.code}</span>
                    </button>
                  </span>
                </td>
                <td>{areaTypeLabel(area.type)}</td>
                <td>
                  <LevelBadge level={area.level} />
                </td>
                <td>{formatAreaNumber(area.areaSize)}</td>
                <td>{formatCapacity(area.capacity, area.capacityUnit)}</td>
                <td>{area.childCount}</td>
                <td>
                  {(() => { const b = getAreaStatusBadge(area.status); return <StatusBadge label={b.label} tone={b.tone} />; })()}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

/** Kết quả lượt nhập; dòng hợp lệ lúc kiểm tra nhưng lỗi lúc lưu được nêu riêng. */
function ImportSummary({ result, checked }: { result: AreaImportResult; checked: AreaImportCheck }) {
  const [reportFailed, setReportFailed] = useState(false);
  const wasValid = new Set(checked.rows.filter((r) => r.valid).map((r) => r.row));
  const changed = result.rows.filter((r) => !r.valid && wasValid.has(r.row));
  const title = `Đã nhập ${result.createdCount} khu vực, ${result.errorCount} dòng lỗi`;
  const unlocated = result.rows.filter((r) => r.valid && r.note).length;
  const located = unlocated > 0 ? ` ${unlocated} khu vực chưa có tọa độ vì không tìm được từ địa chỉ, chọn vị trí trên bản đồ ở màn hình sửa khu vực.` : '';
  async function downloadReport() {
    setReportFailed(false);
    try {
      await areaImportApi.report(result.importCode);
    } catch {
      setReportFailed(true);
    }
  }

  const report = (
    <>
      <button type="button" className="alert__link" onClick={downloadReport}>
        Tải báo cáo kết quả
      </button>
      {reportFailed && <p className="area-inline-error" role="alert">Không tải được báo cáo kết quả. Vui lòng thử lại.</p>}
    </>
  );
  if (changed.length > 0) {
    const [first] = changed;
    const more = changed.length > 1 ? ` và ${changed.length - 1} dòng khác` : '';
    return (
      <Alert tone="warning" title={title} action={report}>
        Dòng {first.row} ({first.code}){more} chuyển sang Lỗi vì {first.note?.toLowerCase()}. Các dòng còn hợp lệ vẫn được tạo.{located}
      </Alert>
    );
  }
  return (
    <Alert tone="success" title={title} action={report}>
      Lượt nhập {result.importCode} · {result.fileName} · {result.importedBy} · {formatDateTime(result.importedAt)}. Mỗi khu vực mới có nhật ký
      "Tạo mới" ghi nguồn là lượt nhập.{located}
    </Alert>
  );
}
