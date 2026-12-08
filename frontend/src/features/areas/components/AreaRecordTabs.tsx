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
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import { fetchAllAreaContracts, fetchAreaContracts } from '../api/areaRecordsApi';
import type { RecordState } from '../hooks/useAreaRecords';
import type { Area, AreaContractList, AreaContractQuery, AreaHistoryEntry, AreaHistoryKind, AreaPriceList, AreaService, AreaStaff } from '../types/area';
import { AREA_FIELD_LABELS } from '../utils/areaChanges';
import { areaTypeLabel, formatAreaNumber, formatCapacity, getAreaStatusBadge } from '../utils/areaFormat';
import { LevelBadge } from './HierarchyChain';

const numberFormat = new Intl.NumberFormat('vi-VN');

/* ---------- Khung chung của tab liên kết ---------- */

type RecordCardProps<T> = {
  title: (data: T | null) => string;
  description: string;
  state: RecordState<T>;
  /** Tên module nguồn dùng trong thông báo lỗi, ví dụ "bảng giá". */
  source: string;
  action?: ReactNode;
  onRetry: () => void;
  children: (data: T) => ReactNode;
};

/** Thẻ của một tab liên kết: đang tải, lỗi riêng kèm "Thử lại" (13.8) – không dùng "không có dữ liệu" thay cho lỗi. */
function RecordCard<T>({ title, description, state, source, action, onRetry, children }: RecordCardProps<T>) {
  return (
    <section className="area-card">
      <div className="area-card__heading-row">
        <div className="area-card__heading">
          <h2>{title(state.status === 'ok' ? state.data : null)}</h2>
          {state.status !== 'error' && <p>{description}</p>}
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
          <p>
            Phân hệ {source.charAt(0).toUpperCase() + source.slice(1)} đang gặp sự cố truy vấn. Thông tin chung và các tab khác của khu
            vực vẫn sử dụng bình thường.
          </p>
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


/* ---------- 13.2 · Phân khu con ---------- */

export function ChildrenTab({ area, items, onOpen }: { area: Area; items: Area[]; onOpen: (code: string) => void }) {
  const totalSize = items.reduce((sum, a) => sum + (a.areaSize ?? 0), 0);
  const sameUnit = items.every((a) => a.capacityUnit === area.capacityUnit);
  const totalCapacity = items.reduce((sum, a) => sum + (a.capacity ?? 0), 0);
  const percent = area.areaSize ? Math.round((totalSize / area.areaSize) * 100) : null;

  return (
    <section className="area-card">
      <div className="area-card__heading">
        <h2>Phân khu con trực thuộc ({items.length})</h2>
        <p>Nhấp một dòng để mở hồ sơ chi tiết của phân khu con.</p>
      </div>
      {items.length === 0 ? (
        <EmptyRows
          icon="layers"
          text={
            area.level >= 3
              ? `Khu vực Cấp ${area.level} là cấp thấp nhất – không thể tạo phân khu con (ARE-03).`
              : `Chưa có phân khu con. Có thể tạo phân khu Cấp ${area.level + 1} và chọn ${area.code} làm khu vực cấp cha.`
          }
        />
      ) : (
        <>
          <div className="lookup-table__wrap">
            <table className="lookup-table">
              <thead>
                <tr>
                  <th scope="col">Mã khu vực</th>
                  <th scope="col">Tên khu vực</th>
                  <th scope="col">Loại mặt bằng</th>
                  <th scope="col">Cấp</th>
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
                    <td>
                      <LevelBadge level={child.level} />
                    </td>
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
          <p className="area-card__footnote">
            Tổng diện tích phân khu: {numberFormat.format(totalSize)} / {formatAreaNumber(area.areaSize)} m²
            {percent !== null && ` (${percent}%)`}
            {sameUnit && area.capacity !== null &&
              ` · Tổng sức chứa phân khu: ${numberFormat.format(totalCapacity)} / ${formatCapacity(area.capacity, area.capacityUnit)}.`}
          </p>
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
      title={(data) => `Dịch vụ được phép cung cấp tại khu vực${data ? ` (${data.length})` : ''}`}
      description="Chỉ dịch vụ trong danh mục này mới được chọn khi lập bảng giá, hợp đồng, ghi nhận sản lượng tại khu vực."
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
      title={(data) => `Nhân sự phụ trách địa bàn${data ? ` (${data.length})` : ''}`}
      description="Cán bộ khai thác được phân công phụ trách khu vực."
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
  draft: { label: 'Bản nháp', tone: 'neutral' },
  submitted: { label: 'Đã trình', tone: 'info' },
  underReview: { label: 'Đang thẩm định', tone: 'info' },
  revisionRequested: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  rejected: { label: 'Từ chối', tone: 'danger' },
  expired: { label: 'Hết hiệu lực', tone: 'neutral' },
  superseded: { label: 'Đã thay thế', tone: 'neutral' },
  cancelled: { label: 'Đã hủy', tone: 'neutral' },
};

export function PriceListsTab({ state, onRetry }: { state: RecordState<AreaPriceList[]>; onRetry: () => void }) {
  const { can } = useAuth();
  const [filter, setFilter] = useState({ customer: '', service: '', status: '' });

  if (!can('prices.view'))
    return (
      <section className="area-card">
        <EmptyRows icon="file" text="Bạn không có quyền xem bảng giá." />
      </section>
    );

  return (
    <RecordCard
      title={(data) => `Dòng giá tại khu vực${data ? ` (${data.length})` : ''}`}
      description="Dữ liệu từ module Bảng giá; nhấp mã để mở bảng giá."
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
                      <th scope="col">Khách hàng · Hợp đồng</th>
                      <th scope="col">Dịch vụ áp dụng</th>
                      <th scope="col">Đơn giá</th>
                      <th scope="col">Hiệu lực</th>
                      <th scope="col">Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((price, index) => (
                      <tr key={`${price.code}-${index}`} className={price.status === 'active' ? 'area-price-active' : undefined}>
                        <td>
                          <Link className="area-code" to={ROUTES.priceListDetail(price.code)}>
                            {price.code}
                          </Link>
                        </td>
                        <td>
                          <span className="lookup-table__stack">
                            <span>{price.customer}</span>
                            <small>{price.contract}</small>
                          </span>
                        </td>
                        <td>{price.services}</td>
                        <td>
                          {formatMoney(price.unitPrice)} / {price.unit}
                        </td>
                        <td>
                          {formatDate(price.from)} – {formatDate(price.to)}
                        </td>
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

const CONTRACT_SIZES = [10, 20] as const;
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
    size: params.get('size') === '20' ? 20 : 10,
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
          <h2>Hợp đồng có chỉ định khu vực{data ? ` (${data.total})` : ''}</h2>
          <p>Hợp đồng sắp hết hạn xếp trước.</p>
        </div>
        <form
          key={query.q}
          className="price-filter area-contract-filter"
          onSubmit={(e) => {
            e.preventDefault();
            apply({ q: String(new FormData(e.currentTarget).get('q')).trim() });
          }}
        >
          <input className="price-input" name="q" maxLength={200} defaultValue={query.q} aria-label="Tìm hợp đồng"
            placeholder={data?.level === 'limited' ? 'Khách hàng, số hợp đồng' : 'Khách hàng, số hợp đồng, mã số thuế'} />
          <Button type="submit" variant="secondary">Tìm</Button>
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
          <label>
            <input type="checkbox" checked={query.expiringOnly} onChange={(e) => apply({ expiring: e.target.checked ? '1' : '' })} /> Chỉ sắp hết hạn
          </label>
          <label>
            <input type="checkbox" checked={query.includeChildren} onChange={(e) => apply({ children: e.target.checked ? '1' : '' })} /> Bao gồm khu vực con
          </label>
          {filtered && (
            <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
          )}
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
                  <th scope="col">Dịch vụ tại khu vực</th>
                  <th scope="col">Hiệu lực</th>
                  <th scope="col">Trạng thái</th>
                  <th scope="col">Gia hạn</th>
                  <th scope="col">Phụ trách</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((contract) => (
                  <tr key={contract.code}>
                    <td>
                      <span className="lookup-table__stack">
                        {contract.canOpen && can('contracts.view') ? (
                          <Link to={ROUTES.contractDetail(contract.code)} className="area-code">{contract.code}</Link>
                        ) : (
                          <span>{contract.code}</span>
                        )}
                        {contract.contractType && <small>{contract.contractType}</small>}
                      </span>
                    </td>
                    <td>
                      <span className="lookup-table__stack">
                        {contract.customerCode && (can('customers.view') || readsCustomerSummary(user?.roles)) ? (
                          <Link to={ROUTES.customerDetail(contract.customerCode)} className="area-detail__link">{contract.customer}</Link>
                        ) : (
                          <span>{contract.customer}</span>
                        )}
                        {contract.taxCode && <small>MST {contract.taxCode}</small>}
                      </span>
                    </td>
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
                    <td>{formatDate(contract.from)} – {formatDate(contract.to)}</td>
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

export function SummaryCard({ label, value, note, icon, onClick }: { label: string; value: ReactNode; note: string; icon: IconName; onClick?: () => void }) {
  const content = (
    <>
      <span className="summary-card__text">
        <span className="summary-card__label">{label}</span>
        <span className="summary-card__value">{value}</span>
        <span className="summary-card__note">{note}</span>
      </span>
      <span className="summary-card__icon">
        <Icon name={icon} />
      </span>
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

/* ---------- 13.7 · Lịch sử biến động ---------- */

const KIND_FILTERS: { value: AreaHistoryKind | 'all'; label: string }[] = [
  { value: 'all', label: 'Tất cả' },
  { value: 'create', label: 'Tạo mới' },
  { value: 'update', label: 'Chỉnh sửa' },
  { value: 'status', label: 'Đổi trạng thái' },
  { value: 'assignment', label: 'Nhân sự & dịch vụ' },
];

function historyTag(entry: AreaHistoryEntry): { label: string; tone: BadgeTone } {
  switch (entry.kind) {
    case 'create':
      return { label: 'Tạo mới', tone: 'neutral' };
    case 'update':
      return { label: 'Chỉnh sửa', tone: 'info' };
    case 'status':
      return { label: 'Đổi trạng thái', tone: entry.detail.startsWith('Hoạt động →') ? 'warning' : 'success' };
    case 'assignment':
      return { label: 'Nhân sự & dịch vụ', tone: 'accent' };
  }
}

const HISTORY_PAGE = 6;

export function HistoryTab({ area }: { area: Area }) {
  const [kind, setKind] = useState<AreaHistoryKind | 'all'>('all');
  const [limit, setLimit] = useState(HISTORY_PAGE);
  const entries = [...area.history].reverse().filter((h) => kind === 'all' || h.kind === kind);
  const shown = entries.slice(0, limit);

  return (
    <section className="area-card">
      <div className="area-card__heading-row">
        <div className="area-card__heading">
          <h2>Lịch sử biến động ({area.history.length})</h2>
          <p>Nhật ký Audit log: người thao tác, thời điểm, hành động và giá trị trước/sau (ARE-11).</p>
        </div>
        <div className="area-segmented" role="radiogroup" aria-label="Loại hành động">
          {KIND_FILTERS.map((option) => (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={kind === option.value}
              className={kind === option.value ? 'area-segmented__option area-segmented__option--active' : 'area-segmented__option'}
              onClick={() => {
                setKind(option.value);
                setLimit(HISTORY_PAGE);
              }}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>
      {shown.length === 0 ? (
        <EmptyRows icon="history" text="Chưa có sự kiện nào thuộc loại hành động này." />
      ) : (
        <ol className="audit-timeline">
          {shown.map((entry, index) => {
            const tag = historyTag(entry);
            const detail = entry.changes?.length
              ? entry.changes.map((c) => `${AREA_FIELD_LABELS[c.field]} ${c.before} → ${c.after}`).join(' · ')
              : entry.detail;
            return (
              <li key={`${entry.at}-${index}`} className={`audit-timeline__item audit-timeline__item--${tag.tone}`}>
                <span className="audit-timeline__title">
                  {entry.action}
                  <StatusBadge label={tag.label} tone={tag.tone} />
                </span>
                <span className="audit-timeline__meta">
                  {formatDateTime(entry.at)} · {entry.by}
                  {entry.byTitle && ` · ${entry.byTitle}`}
                </span>
                <span className="audit-timeline__detail">
                  {entry.reason ? `${detail.replace(/\.?$/, '.')} Lý do: ${entry.reason}` : detail}
                </span>
              </li>
            );
          })}
        </ol>
      )}
      <div className="area-card__footer">
        <span>
          Hiển thị {shown.length} / {entries.length} sự kiện{kind === 'all' ? ' gần nhất' : ''}
        </span>
        {shown.length < entries.length && (
          <button type="button" className="area-filters__reset" onClick={() => setLimit((n) => n + HISTORY_PAGE)}>
            Xem thêm
          </button>
        )}
      </div>
    </section>
  );
}

/* ---------- Ranh giới & bản đồ mô phỏng (13.1) ---------- */

/** Sơ đồ mô phỏng vị trí: khu vực đang xem (viền nét đứt), các phân khu con bên trong, một khu vực lân cận cùng cấp. */
export function AreaMap({ area, items, neighbor }: { area: Area; items: Area[]; neighbor?: Area }) {
  return (
    <section className="area-card">
      <div className="area-card__heading">
        <h2>Ranh giới &amp; bản đồ mô phỏng</h2>
        <p>
          Tọa độ tâm {area.gps || 'chưa cập nhật'} · Diện tích {formatAreaNumber(area.areaSize)} m²
        </p>
      </div>
      <div className="area-map" role="img" aria-label={`Sơ đồ mô phỏng ${area.name} và ${items.length} phân khu con`}>
        <div className="area-map__zone">
          <span className="area-map__zone-label">{area.name}</span>
          <div className="area-map__children">
            {items.length === 0 ? (
              <span className="area-map__empty">Không có phân khu con</span>
            ) : (
              items.slice(0, 4).map((child) => (
                <span key={child.code} className="area-map__child">
                  {child.name} · {child.code}
                </span>
              ))
            )}
          </div>
          <span className="area-map__pin">
            <Icon name="map-pin" size={18} />
          </span>
        </div>
        {neighbor && <div className="area-map__neighbor">{neighbor.name}</div>}
        <div className="area-map__road">Đường nội bộ cảng</div>
      </div>
    </section>
  );
}
