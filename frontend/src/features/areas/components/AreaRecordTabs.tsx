import { useEffect, useState, type ReactNode } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { readsCustomerSummary } from '@/features/customers/utils/contractReaders';
import { Button } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { ContractStatus } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE, RENEWAL_BADGE, RENEWAL_FILTER_OPTIONS } from '@/features/contracts/utils/contractStatus';
import { formatDate, formatMoney } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { fetchAllAreaContracts, fetchAreaContracts } from '../api/areaRecordsApi';
import type { RecordState } from '../hooks/useAreaRecords';
import type { Area, AreaContractList, AreaContractQuery, AreaPriceList, AreaService, AreaStaff } from '../types/area';
import { areaTypeLabel, formatAreaNumber, formatCapacity, getAreaStatusBadge } from '../utils/areaFormat';

/* ---------- Khung chung của tab liên kết ---------- */

type RecordCardProps<T> = {
  title: (data: T | null) => string;
  state: RecordState<T>;
  /** Tên module nguồn dùng trong thông báo lỗi, ví dụ "bảng giá". */
  source: string;
  action?: ReactNode;
  onRetry: () => void;
  children: (data: T) => ReactNode;
};

/** Thẻ của một tab liên kết: đang tải, lỗi riêng kèm "Thử lại" (13.8) – không dùng "không có dữ liệu" thay cho lỗi. */
function RecordCard<T>({ title, state, source, action, onRetry, children }: RecordCardProps<T>) {
  return (
    <section className="area-card">
      <div className="area-card__heading-row">
        <div className="area-card__heading">
          <h2>{title(state.status === 'ok' ? state.data : null)}</h2>
        </div>
        {state.status === 'ok' && action}
      </div>
      {state.status === 'loading' && <p className="area-loading">Đang tải dữ liệu {source}…</p>}
      {state.status === 'error' && (
        <div className="area-empty area-empty--inline area-empty--plain">
          <span className="area-empty__icon area-empty__icon--danger">
            <Icon name="x-circle" />
          </span>
          <h3>Không tải được dữ liệu {source}</h3>
          <Button variant="secondary" onClick={onRetry}>
            Thử lại
          </Button>
        </div>
      )}
      {state.status === 'ok' && children(state.data)}
    </section>
  );
}

function EmptyRows({ icon, text }: { icon: IconName; text: string }) {
  return (
    <div className="area-empty area-empty--inline">
      <span className="area-empty__icon area-empty__icon--neutral">
        <Icon name={icon} />
      </span>
      <p>{text}</p>
    </div>
  );
}

export function AreaAccessDenied({ description }: { description: string }) {
  return <section className="area-card area-empty area-empty--inline">
    <Icon name="lock" />
    <h2>Không có quyền truy cập</h2>
    <p>{description}</p>
  </section>;
}

/* ---------- 13.2 · Phân khu con ---------- */

export function ChildrenTab({ items, onOpen }: { items: Area[]; onOpen: (code: string) => void }) {
  const sizes = items.flatMap(item => item.areaSize == null ? [] : [item.areaSize]);
  const capacities = new Map<Area['capacityUnit'], number>();
  for (const item of items) {
    if (item.capacity != null) capacities.set(item.capacityUnit, (capacities.get(item.capacityUnit) ?? 0) + item.capacity);
  }

  return (
    <section className="area-card">
      <div className="area-card__heading">
        <h2>Phân khu con trực thuộc ({items.length})</h2>
      </div>
      {items.length === 0 ? (
        <EmptyRows icon="layers" text="Chưa có phân khu trực thuộc." />
      ) : (
        <>
          <div className="lookup-table__wrap">
            <table className="lookup-table">
              <thead>
                <tr>
                  <th scope="col">Mã khu vực</th>
                  <th scope="col">Tên khu vực</th>
                  <th scope="col">Loại mặt bằng</th>
                  <th scope="col">Diện tích (m²)</th>
                  <th scope="col">Sức chứa</th>
                  <th scope="col">Trạng thái</th>
                  <th scope="col" aria-label="Mở" />
                </tr>
              </thead>
              <tbody>
                {items.map((child) => (
                  <tr
                    key={child.code}
                    tabIndex={0}
                    onClick={() => onOpen(child.code)}
                    onKeyDown={(e) => (e.key === 'Enter' || e.key === ' ') && (e.preventDefault(), onOpen(child.code))}
                  >
                    <td>
                      <span className="area-code">{child.code}</span>
                    </td>
                    <td>{child.name}</td>
                    <td>{areaTypeLabel(child.type)}</td>
                    <td>{formatAreaNumber(child.areaSize)}</td>
                    <td>{formatCapacity(child.capacity, child.capacityUnit)}</td>
                    <td>
                      {(() => { const b = getAreaStatusBadge(child.status); return <StatusBadge label={b.label} tone={b.tone} />; })()}
                    </td>
                    <td className="lookup-table__arrow">
                      <Icon name="arrow-right" size={16} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <dl className="area-detail__grid area-child-totals">
            <div className="area-detail__item"><dt>Diện tích phân khu đã ghi nhận</dt>
              <dd>{sizes.length ? `${formatAreaNumber(sizes.reduce((sum, size) => sum + size, 0))} m²` : '—'}</dd>
            </div>
            <div className="area-detail__item"><dt>Sức chứa phân khu đã ghi nhận</dt>
              <dd>{capacities.size ? [...capacities].map(([unit, value]) => <div key={unit}>{formatCapacity(value, unit)}</div>) : '—'}</dd>
            </div>
          </dl>
        </>
      )}
    </section>
  );
}

/* ---------- 13.3 · Dịch vụ khai thác ---------- */

type ServicesTabProps = {
  state: RecordState<AreaService[]>;
  /** Chỉ Trưởng phòng Khai thác thấy "Gán dịch vụ" (13.3 / 13.9). */
  onAssign?: () => void;
  onRetry: () => void;
};

export function ServicesTab({ state, onAssign, onRetry }: ServicesTabProps) {
  return (
    <RecordCard
      title={() => 'Dịch vụ được phép cung cấp'}
      state={state}
      source="dịch vụ"
      action={
        onAssign && (
          <Button variant="secondary" onClick={onAssign}>
            Gán dịch vụ
          </Button>
        )
      }
      onRetry={onRetry}
    >
      {(data) =>
        data.length === 0 ? (
          <EmptyRows icon="list" text="Chưa gán dịch vụ nào cho khu vực này." />
        ) : (
          <div className="lookup-table__wrap">
            <table className="lookup-table lookup-table--static">
              <thead>
                <tr>
                  <th scope="col">Dịch vụ</th>
                  <th scope="col">Nhóm dịch vụ</th>
                  <th scope="col">Đơn vị tính</th>
                  <th scope="col">Áp dụng từ</th>
                  <th scope="col">Trạng thái</th>
                </tr>
              </thead>
              <tbody>
                {data.map((service) => (
                  <tr key={service.name}>
                    <td>{service.name}</td>
                    <td>{service.group}</td>
                    <td>{service.unit}</td>
                    <td>{formatDate(service.since)}</td>
                    <td>
                      <StatusBadge label="Được phép" tone="success" />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )
      }
    </RecordCard>
  );
}

/* ---------- 13.4 · Nhân sự phụ trách ---------- */

type StaffTabProps = {
  state: RecordState<AreaStaff[]>;
  /** Chỉ Trưởng phòng Khai thác thấy "Phân công nhân sự" và "Kết thúc" (13.4 / 13.9). */
  onAssign?: () => void;
  onEnd?: (person: AreaStaff) => void;
  onRetry: () => void;
};

export function StaffTab({ state, onAssign, onEnd, onRetry }: StaffTabProps) {
  return (
    <RecordCard
      title={() => 'Nhân sự phụ trách'}
      state={state}
      source="nhân sự"
      action={
        onAssign && (
          <Button variant="secondary" onClick={onAssign}>
            Phân công nhân sự
          </Button>
        )
      }
      onRetry={onRetry}
    >
      {(data) =>
        data.length === 0 ? (
          <EmptyRows icon="users" text="Chưa phân công nhân sự phụ trách khu vực này." />
        ) : (
          <div className="lookup-table__wrap">
            <table className="lookup-table lookup-table--static">
              <thead>
                <tr>
                  <th scope="col">Nhân viên</th>
                  <th scope="col">Phụ trách từ</th>
                  <th scope="col">Liên hệ</th>
                  {onEnd && <th scope="col" aria-label="Thao tác" />}
                </tr>
              </thead>
              <tbody>
                {data.map((person) => (
                  <tr key={person.staffCode}>
                    <td>
                      <span className="lookup-table__stack">
                        <span>{person.name}</span>
                        <small>{person.staffCode}</small>
                      </span>
                    </td>
                    <td>{formatDate(person.since)}</td>
                    <td>{person.phone}</td>
                    {onEnd && (
                      <td className="lookup-table__action">
                        <button type="button" className="area-filters__reset" onClick={() => onEnd(person)}>
                          Kết thúc
                        </button>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )
      }
    </RecordCard>
  );
}

/* ---------- 13.5 · Bảng giá dịch vụ ---------- */

const PRICE_STATUS: Record<AreaPriceList['status'], { label: string; tone: BadgeTone }> = {
  active: { label: 'Đang áp dụng', tone: 'success' },
  approved: { label: 'Đã duyệt', tone: 'info' },
  draft: { label: 'Dự thảo', tone: 'neutral' },
  submitted: { label: 'Đã trình', tone: 'info' },
  underReview: { label: 'Đang thẩm định', tone: 'info' },
  revisionRequested: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  rejected: { label: 'Từ chối', tone: 'danger' },
  expired: { label: 'Hết hiệu lực', tone: 'neutral' },
  superseded: { label: 'Đã thay thế', tone: 'neutral' },
  cancelled: { label: 'Đã hủy', tone: 'neutral' },
};

export function PriceListsTab({ state, onRetry }: { state: RecordState<AreaPriceList[]>; onRetry: () => void }) {
  const [filter, setFilter] = useState({ customer: '', service: '', status: '' });

  return (
    <RecordCard
      title={() => 'Bảng giá tại khu vực'}
      state={state}
      source="bảng giá"
      onRetry={onRetry}
    >
      {(data) => {
        if (data.length === 0) return <EmptyRows icon="file" text="Chưa có bảng giá nào áp dụng tại khu vực này." />;
        const rows = data.filter(
          (p) =>
            (!filter.customer || p.customer === filter.customer) &&
            (!filter.service || p.services === filter.service) &&
            (!filter.status || p.status === filter.status),
        );
        const select = (key: keyof typeof filter, label: string, all: string, values: string[], text = (v: string) => v) => (
          <select className="price-input" aria-label={label} value={filter[key]} onChange={(e) => setFilter({ ...filter, [key]: e.target.value })}>
            <option value="">{all}</option>
            {[...new Set(values)].map((v) => (
              <option key={v} value={v}>
                {text(v)}
              </option>
            ))}
          </select>
        );
        return (
          <>
            <div className="price-filter">
              {select('customer', 'Lọc theo khách hàng', 'Tất cả khách hàng', data.map((p) => p.customer))}
              {select('service', 'Lọc theo dịch vụ', 'Tất cả dịch vụ', data.map((p) => p.services))}
              {select('status', 'Lọc theo trạng thái', 'Tất cả trạng thái', data.map((p) => p.status), (v) => PRICE_STATUS[v as AreaPriceList['status']].label)}
            </div>
            {rows.length === 0 ? (
              <EmptyRows icon="file" text="Không có dòng giá phù hợp bộ lọc." />
            ) : (
              <div className="lookup-table__wrap">
                <table className="lookup-table lookup-table--static">
                  <thead>
                    <tr>
                      <th scope="col">Mã bảng giá</th>
                      <th scope="col">Khách hàng</th>
                      <th scope="col">Dịch vụ áp dụng</th>
                      <th scope="col">Đơn giá</th>
                      <th scope="col">Đơn vị tính</th>
                      <th scope="col">Bắt đầu</th>
                      <th scope="col">Kết thúc</th>
                      <th scope="col">Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((price, index) => (
                      <tr key={`${price.code}-${index}`}>
                        <td>
                          <Link className="area-code" to={ROUTES.priceListDetail(price.code)}>
                            {price.code}
                          </Link>
                        </td>
                        <td>{price.customer}</td>
                        <td>{price.services}</td>
                        <td>{formatMoney(price.unitPrice)}</td>
                        <td>{price.unit}</td>
                        <td>{formatDate(price.from)}</td>
                        <td>{formatDate(price.to)}</td>
                        <td>
                          <StatusBadge label={PRICE_STATUS[price.status].label} tone={PRICE_STATUS[price.status].tone} />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        );
      }}
    </RecordCard>
  );
}

/* ---------- 13.6 · Hợp đồng & Sản lượng ---------- */

const CONTRACT_SIZES = [20] as const;
const HIDDEN_STATUSES: ContractStatus[] = ['rejected', 'cancelled'];
const NO_FILTER = { q: '', status: '', type: '', renewal: '', expiring: '' };

export function ContractsTab({ area }: { area: Area }) {
  const { can, user } = useAuth();
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const query: AreaContractQuery = {
    q: params.get('q') ?? '',
    status: params.get('status') ?? '',
    contractType: params.get('type') ?? '',
    renewalStatus: params.get('renewal') ?? '',
    expiringOnly: params.get('expiring') === '1',
    includeChildren: params.get('children') === '1',
    page: Math.max(1, Math.floor(Number(params.get('page'))) || 1),
    size: CONTRACT_SIZES[0],
  };
  const [state, setState] = useState<RecordState<AreaContractList | null>>({ status: 'loading' });
  const [types, setTypes] = useState<string[]>([]);
  const [attempt, setAttempt] = useState(0);
  const key = JSON.stringify(query);

  useEffect(() => {
    let current = true;
    setState({ status: 'loading' });
    fetchAreaContracts(area.id, query)
      .then((data) => current && setState({ status: 'ok', data }))
      .catch(() => current && setState({ status: 'error' }));
    return () => {
      current = false;
    };
    // key thay cho query vì query là đối tượng mới ở mỗi lần dựng.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [area.id, key, attempt]);

  useEffect(() => {
    let current = true;
    fetchAllAreaContracts(area.id, query.includeChildren)
      .then((data) => current && setTypes([...new Set((data?.items ?? []).flatMap((c) => c.contractType ?? []))].sort()))
      .catch(() => undefined);
    return () => {
      current = false;
    };
  }, [area.id, query.includeChildren]);

  /** Mọi thay đổi điều kiện trở về trang đầu. */
  function apply(changes: Record<string, string>) {
    const next = new URLSearchParams(params);
    next.delete('page');
    Object.entries(changes).forEach(([name, value]) => (value ? next.set(name, value) : next.delete(name)));
    setParams(next, { replace: true, state: location.state });
  }

  const data = state.status === 'ok' ? state.data : null;
  const filtered = !!(query.q || query.status || query.contractType || query.renewalStatus || query.expiringOnly);

  if (state.status === 'ok' && !state.data)
    return (
      <section className="area-card">
        <EmptyRows icon="file" text="Bạn không có quyền xem hợp đồng." />
      </section>
    );

  return (
    <>
      {data && (
        <div className="summary-cards">
          <SummaryCard label="Hợp đồng đang khai thác" value={data.summary.active} note={`tại khu vực ${area.code}`} icon="list"
            onClick={() => apply({ ...NO_FILTER, status: 'active' })} />
          <SummaryCard label="Sắp hết hạn" value={data.summary.expiring} note="trong 30 ngày tới" icon="clock"
            onClick={() => apply({ ...NO_FILTER, expiring: '1' })} />
          <SummaryCard label="Cần phối hợp" value={data.summary.needsCoordination} note="sắp hết hạn, chưa có phụ lục gia hạn" icon="users"
            onClick={() => apply({ ...NO_FILTER, expiring: '1', renewal: 'none' })} />
          {!!data.summary.outOfScopeActive && (
            <SummaryCard label="Ngoài phạm vi của bạn" value={data.summary.outOfScopeActive}
              note={`${data.summary.outOfScopeExpiring} hợp đồng sắp hết hạn`} icon="file" />
          )}
        </div>
      )}
      <section className="area-card">
        <div className="area-card__heading">
          <h2>Hợp đồng tại khu vực{data ? ` (${data.total})` : ''}</h2>
        </div>
        <form
          key={query.q}
          className="area-contract-filter"
          onSubmit={(e) => {
            e.preventDefault();
            apply({ q: String(new FormData(e.currentTarget).get('q')).trim() });
          }}
        >
          <div className="area-contract-filter__search">
            <input className="price-input" name="q" maxLength={200} defaultValue={query.q} aria-label="Tìm hợp đồng"
              placeholder="Tìm khách hàng, số hợp đồng…" />
            <Button type="submit" variant="ghost" className="btn--icon" aria-label="Tìm hợp đồng" title="Tìm hợp đồng"><Icon name="search" size={16} /></Button>
          </div>
          {data?.level !== 'limited' && (
            <>
              <select className="price-input" aria-label="Lọc theo trạng thái" value={query.status} onChange={(e) => apply({ status: e.target.value })}>
                <option value="">Tất cả trạng thái</option>
                {(Object.keys(CONTRACT_STATUS_BADGE) as ContractStatus[]).filter((s) => !HIDDEN_STATUSES.includes(s)).map((s) => (
                  <option key={s} value={s}>{CONTRACT_STATUS_BADGE[s].label}</option>
                ))}
              </select>
              <select className="price-input" aria-label="Lọc theo loại hợp đồng" value={query.contractType} onChange={(e) => apply({ type: e.target.value })}>
                <option value="">Tất cả loại hợp đồng</option>
                {types.map((type) => (
                  <option key={type} value={type}>{type}</option>
                ))}
              </select>
            </>
          )}
          <select className="price-input" aria-label="Lọc theo tình trạng gia hạn" value={query.renewalStatus} onChange={(e) => apply({ renewal: e.target.value })}>
            <option value="">Mọi tình trạng gia hạn</option>
            {RENEWAL_FILTER_OPTIONS.map((option) => (
              <option key={option.value} value={option.value}>{option.label}</option>
            ))}
          </select>
          <div className="area-contract-filter__options">
          <label>
            <input type="checkbox" checked={query.expiringOnly} onChange={(e) => apply({ expiring: e.target.checked ? '1' : '' })} /> Chỉ sắp hết hạn
          </label>
          <label>
            <input type="checkbox" checked={query.includeChildren} onChange={(e) => apply({ children: e.target.checked ? '1' : '' })} /> Bao gồm khu vực con
          </label>
          {filtered && (
            <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
          )}
          </div>
        </form>

        {state.status === 'loading' && <p className="area-loading">Đang tải dữ liệu hợp đồng…</p>}
        {state.status === 'error' && (
          <div className="area-empty area-empty--inline area-empty--plain">
            <span className="area-empty__icon area-empty__icon--danger"><Icon name="x-circle" /></span>
            <h3>Không tải được dữ liệu hợp đồng</h3>
            <p>Điều kiện lọc được giữ nguyên.</p>
            <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
          </div>
        )}
        {data && data.items.length === 0 && (
          <EmptyRows icon="file" text={filtered ? 'Không có hợp đồng đáp ứng điều kiện lọc.' : 'Không có hợp đồng gắn với khu vực trong phạm vi bạn được xem.'} />
        )}
        {data && data.items.length > 0 && (
          <div className="lookup-table__wrap">
            <table className="lookup-table lookup-table--static">
              <thead>
                <tr>
                  <th scope="col">Số hợp đồng</th>
                  <th scope="col">Khách hàng</th>
                  <th scope="col">Loại hợp đồng</th>
                  <th scope="col">Dịch vụ tại khu vực</th>
                  <th scope="col">Bắt đầu</th>
                  <th scope="col">Kết thúc</th>
                  <th scope="col">Trạng thái</th>
                  <th scope="col">Gia hạn</th>
                  <th scope="col">Phụ trách</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((contract) => (
                  <tr key={contract.code}>
                    <td>
                        {contract.canOpen && can('contracts.view') ? (
                          <Link to={ROUTES.contractDetail(contract.code)} className="area-code">{contract.code}</Link>
                        ) : (
                          <span>{contract.code}</span>
                        )}
                    </td>
                    <td>
                        {contract.customerCode && (can('customers.view') || readsCustomerSummary(user?.roles)) ? (
                          <Link to={ROUTES.customerDetail(contract.customerCode)} className="area-detail__link">{contract.customer}</Link>
                        ) : (
                          <span>{contract.customer}</span>
                        )}
                    </td>
                    <td>{contract.contractType || '—'}</td>
                    <td>
                      <span className="lookup-table__stack">
                        {contract.services.map((service) => (
                          <span key={`${service.serviceName}-${service.areaCode}`}>
                            {service.serviceName}
                            {query.includeChildren && ` · ${service.areaCode}`}
                          </span>
                        ))}
                      </span>
                    </td>
                    <td>{formatDate(contract.from)}</td>
                    <td>{formatDate(contract.to)}</td>
                    <td>
                      <span className="lookup-table__stack lookup-table__stack--badges">
                        <StatusBadge {...CONTRACT_STATUS_BADGE[contract.status]} />
                        {contract.daysRemaining !== null && (
                          <StatusBadge label={contract.daysRemaining === 0 ? 'Hết hạn hôm nay' : `Hết hạn sau ${contract.daysRemaining} ngày`} tone="warning" />
                        )}
                        {contract.needsCoordination && <StatusBadge label="Cần phối hợp" tone="danger" />}
                      </span>
                    </td>
                    <td>{contract.renewalStatus ? <StatusBadge {...RENEWAL_BADGE[contract.renewalStatus]} /> : '—'}</td>
                    <td>{contract.owner}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {data && data.total > 0 && (
          <Pagination
            page={query.page}
            total={data.total}
            size={query.size}
            sizes={CONTRACT_SIZES}
            unit="hợp đồng"
            onPageChange={(page) => apply({ page: String(page) })}
            onSizeChange={(size) => apply({ size: String(size) })}
          />
        )}
      </section>
    </>
  );
}

export function SummaryCard({ label, value, note, icon, onClick }: { label: string; value: ReactNode; note: string; icon?: IconName; onClick?: () => void }) {
  const content = (
    <>
      <span className="summary-card__text">
        <span className="summary-card__label">{label}</span>
        <span className="summary-card__value">{value}</span>
        <span className="summary-card__note">{note}</span>
      </span>
      {icon && (
        <span className="summary-card__icon">
          <Icon name={icon} />
        </span>
      )}
    </>
  );
  return onClick ? (
    <button type="button" className="summary-card summary-card--action" onClick={onClick}>
      {content}
    </button>
  ) : (
    <div className="summary-card">{content}</div>
  );
}
