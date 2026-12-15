import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { ButtonLink } from '@/components/button/Button';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { PaymentLookupPanel } from '@/features/payments/pages/PaymentLookupPage';
import { formatDate, formatDateTime, todayIso } from '@/utils/format';
import { CurrentContactSummary } from '../components/CustomerDirectory';
import { customerStatusApi } from '../api/customerStatusApi';
import { ContractsTab, PriceListsTab } from '../components/CustomerRecordTabs';
import {
  CustomerActionsMenu,
  DecisionItem,
  DepartmentNoticesCard,
} from '../components/CustomerStatusPanels';
import {
  formatFieldValue,
  type CustomerCatalogs,
} from '../components/customerFormat';
import { useCustomerRecords, type CustomerRecordsState } from '../hooks/useCustomerRecords';
import { useCustomer } from '../hooks/useCustomer';
import { useCustomerCatalogs } from '../hooks/useCustomerCatalogs';
import { useCustomerStatusPermissions } from '../hooks/useCustomerStatusPermissions';
import type { Customer, CustomerField, CustomerStatus, EditableCustomerField } from '../types/customer';
import type { CustomerRecordGroup } from '../types/customerRecords';
import { CUSTOMER_FIELD_LABELS } from '../utils/customerChanges';
import { contractStatusAt, priceApplies } from '../utils/customerRecords';
import './CustomerPages.css';
import { CustomerCoordinationCard } from '../components/CustomerCoordinationPanels';
import { CustomerHistoryPanel } from '../components/CustomerHistoryPanel';
import './CustomerStatus.css';
import './CustomerList.css';
import './CustomerRecords.css';

/** State khi chuyển từ biểu mẫu tạo (01.7), chỉnh sửa (02.9), tạm ngưng (03.6/03.7) hay kích hoạt lại (04.5). */
export type CustomerDetailState = {
  created?: boolean;
  updated?: boolean;
  suspended?: boolean;
  /** Mở thao tác tạm ngưng khi khách hàng đã Tạm ngưng (03.7 – A2). */
  alreadySuspended?: boolean;
  reactivated?: boolean;
  /** Mở thao tác kích hoạt lại khi khách hàng đã Hoạt động (04 – A2). */
  alreadyActive?: boolean;
  /** Trường vừa cập nhật, gắn nhãn "Mới cập nhật". */
  changedFields?: EditableCustomerField[];
  /** Thao tác đã được lưu ở lần gửi trước (mất kết nối, thử lại – A6.4 / A6.3). */
  replayed?: boolean;
};

export const CUSTOMER_STATUS_BADGE: Record<CustomerStatus, { label: string; tone: 'success' | 'warning' }> = {
  active: { label: 'Hoạt động', tone: 'success' },
  suspended: { label: 'Tạm ngưng', tone: 'warning' },
};


type TabKey = 'tong-quan' | 'hop-dong' | 'bang-gia' | 'bang-thanh-toan' | 'lich-su';

const TABS: { key: TabKey; label: string; group?: CustomerRecordGroup }[] = [
  { key: 'tong-quan', label: 'Tổng quan' },
  { key: 'hop-dong', label: 'Hợp đồng', group: 'contracts' },
  { key: 'bang-gia', label: 'Bảng giá', group: 'priceLists' },
  { key: 'bang-thanh-toan', label: 'Bảng thanh toán' },
  { key: 'lich-su', label: 'Lịch sử' },
];

/**
 * UC-CUS-06 · Xem thông tin và hồ sơ khách hàng (06.1 → 06.10), đồng thời là trang đích của 01.7, 02.9, 03.6, 04.5.
 * Quyền xem được kiểm tra trên đúng khách hàng được yêu cầu, kể cả khi mở bằng đường dẫn trực tiếp.
 */
export function CustomerDetailPage() {
  const { code = '' } = useParams();
  const { customer, loading, failed } = useCustomer(code);
  if (loading) return <Alert tone="info" title="Đang tải hồ sơ khách hàng" />;
  if (failed) return <Alert tone="danger" title="Không tải được hồ sơ khách hàng">Vui lòng thử lại sau.</Alert>;
  if (!customer) return <CannotOpenProfile />;
  return <CustomerProfile key={customer.code} customer={customer} />;
}

/** 06.10 · Không thể mở hồ sơ: không tồn tại hoặc ngoài quyền – không trả thông tin chi tiết (A2 / A8.3). */
function CannotOpenProfile() {
  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={ROUTES.customers}>Khách hàng</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          Không thể mở hồ sơ
        </span>
      </nav>
      <section className="customer-results">
        <div className="customer-empty customer-empty--page">
          <span className="customer-empty__icon customer-empty__icon--neutral">
            <Icon name="lock" />
          </span>
          <h3>Không thể mở hồ sơ này</h3>
          <p>
            Hồ sơ không tồn tại hoặc bạn không có quyền truy cập. Hệ thống không hiển thị thông tin chi tiết. Nếu cần quyền xem, liên
            hệ người quản lý hoặc Quản trị hệ thống.
          </p>
          <div className="customer-empty__actions">

            <Link to={ROUTES.customers} className="btn btn--ghost">
              Tìm khách hàng khác
            </Link>
          </div>
        </div>
      </section>
    </>
  );
}

function CustomerProfile({ customer }: { customer: Customer }) {
  const location = useLocation();
  const { can, user } = useAuth();
  const canEdit = (can('customers.update') || can('customers.change-tax')) && (user?.roles.includes('TP_KD') || customer.ownerId === user?.id);
  const statusPermissions = useCustomerStatusPermissions(customer.code);
  const [searchParams, setSearchParams] = useSearchParams();
  const state = location.state as CustomerDetailState | null;
  const { catalogs } = useCustomerCatalogs();
  const canViewContracts = can('contracts.view');
  const canViewPrices = can('prices.view');
  const canViewHistory = can('customers.history');
  const records = useCustomerRecords(customer.code, canViewContracts, canViewPrices);

  const visibleTabs = TABS.filter(item => {
    if (item.key === 'hop-dong') return canViewContracts;
    if (item.key === 'lich-su') return canViewHistory;
    if (item.key === 'bang-thanh-toan') return can('payments.view');
    if (item.key === 'bang-gia') return canViewPrices && !(records.state.priceLists.status === 'error' && records.state.priceLists.reason === 'forbidden');
    return true;
  });
  const requestedTab = searchParams.get('tab');
  const tab = visibleTabs.find(item => item.key === requestedTab)?.key ?? 'tong-quan';
  // Giữ state điều hướng để banner kết quả thao tác không mất khi đổi tab.
  const selectTab = (key: TabKey) =>
    setSearchParams(key === 'tong-quan' ? {} : { tab: key }, { replace: true, state: location.state });

  const badge = CUSTOMER_STATUS_BADGE[customer.status];

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={ROUTES.customers}>Khách hàng</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          {customer.code}
        </span>
      </nav>

      <div className="page-header">
        <div className="page-header__title">
          <div className="customer-title">
            <h1>{customer.name}</h1>
            <StatusBadge label={badge.label} tone={badge.tone} />
          </div>
        </div>
        <div className="page-header__actions">

          {/* Menu "Chỉnh sửa thông tin ▾": Trưởng phòng KD có thêm thao tác trạng thái (03.0 / 04.0). */}
          {(canEdit || statusPermissions.canSuspend || statusPermissions.canReactivate) && <CustomerActionsMenu customer={customer} canEdit={canEdit} canSuspend={statusPermissions.canSuspend} canReactivate={statusPermissions.canReactivate} />}
        </div>
      </div>
      {statusPermissions.failed && <Alert tone="warning" title="Chưa kiểm tra được quyền đổi trạng thái" action={<button type="button" className="btn btn--secondary" onClick={statusPermissions.retry}>Thử lại</button>}>Các thao tác trạng thái tạm thời không hiển thị.</Alert>}

      <div className="profile-tabs" role="tablist" aria-label="Nhóm thông tin">
        {visibleTabs.map((item) => {
          const count = item.group ? groupCount(records.state, item.group) : undefined;
          return (
            <button
              key={item.key}
              type="button"
              role="tab"
              aria-selected={tab === item.key}
              className={tab === item.key ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
              onClick={() => selectTab(item.key)}
            >
              {item.label}
              {count !== undefined && ` (${count})`}
            </button>
          );
        })}
      </div>

      <ActionBanners customer={customer} state={state} />

      {tab === 'tong-quan' && (
        <OverviewTab customer={customer} catalogs={catalogs} state={state} records={records.state}
          groups={visibleTabs.flatMap(item => item.group ? [item.group] : [])} onOpenTab={selectTab} />
      )}
      {tab === 'hop-dong' && <ContractsTab state={records.state.contracts} onRetry={() => records.retry('contracts')} />}
      {tab === 'bang-gia' && (
        <>
          <div className="page-header__actions">
            <ButtonLink to={ROUTES.priceLookup + '?' + new URLSearchParams({ customer: customer.code })} variant="secondary">
              Tra cứu bảng giá
            </ButtonLink>
          </div>
          <PriceListsTab state={records.state.priceLists} onRetry={() => records.retry('priceLists')} />
        </>
      )}
      {tab === 'bang-thanh-toan' && <div className="sprint-stack"><PaymentLookupPanel customerCode={customer.code} /></div>}
      {tab === 'lich-su' && (
        <CustomerHistoryPanel code={customer.code} catalogs={catalogs} />
      )}
    </>
  );
}

/** Số trên tab chỉ đếm hồ sơ trong phạm vi quyền; chưa tải xong hoặc lỗi thì không hiển thị số. */
function groupCount(state: CustomerRecordsState, group: CustomerRecordGroup): number | undefined {
  const groupState = state[group];
  if (groupState.status !== 'ok') return undefined;
  if (group === 'priceLists') return new Set(state.priceLists.status === 'ok' ? state.priceLists.data.map((v) => v.chainId ?? v.code) : []).size;
  return groupState.data.length;
}

function ActionBanners({ customer, state }: { customer: Customer; state: CustomerDetailState | null }) {
  const latestSuspension = [...(customer.statusDecisions ?? [])].reverse().find((entry) => entry.type === 'Suspend');
  const suspensionAt = customer.suspension?.at ?? latestSuspension?.at;
  return (
    <>
      {state?.created && (
        <Alert tone="success" title="Tạo khách hàng thành công">
          {state.replayed && 'Hồ sơ đã được lưu ở lần gửi trước, hệ thống không tạo thêm hồ sơ. '}
          Hồ sơ đã được lưu với mã {customer.code}, trạng thái Hoạt động, nhân viên phụ trách {customer.ownerName}.
        </Alert>
      )}
      {state?.updated && (
        <Alert tone="success" title="Đã cập nhật thông tin khách hàng">
          {state.replayed && 'Thay đổi đã được lưu ở lần gửi trước, hệ thống không ghi thêm lịch sử. '}
          Hồ sơ đã lưu phiên bản {customer.version}. Hợp đồng, bảng giá và bảng thanh toán đã chốt tiếp tục dùng thông tin tại thời
          điểm lập hoặc chốt.
        </Alert>
      )}
      {state?.suspended && customer.status === 'suspended' && (
        <Alert tone="success" title="Đã tạm ngưng khách hàng">
          {state.replayed && 'Quyết định đã được ghi nhận ở lần gửi trước, hệ thống không ghi thêm lịch sử. '}
          {suspensionAt && `Thời điểm quyết định: ${formatDateTime(suspensionAt)}. `}
          Hồ sơ đã phát sinh giữ nguyên trạng thái và được xử lý theo phương án. Giao dịch mới cần được kiểm tra tại phân hệ liên quan.
        </Alert>
      )}
      {state?.alreadySuspended && customer.suspension && (
        <Alert
          tone="info"
          title="Khách hàng đang ở trạng thái Tạm ngưng"
          action={
            <a className="alert__link" href="#quyet-dinh-tam-ngung">
              Xem quyết định tạm ngưng
            </a>
          }
        >
          Khách hàng đã được tạm ngưng từ {formatDateTime(customer.suspension.at)} bởi {customer.suspension.decidedBy}. Hệ thống không
          thực hiện tạm ngưng lần nữa và không ghi thêm lịch sử chuyển trạng thái.
        </Alert>
      )}
      {state?.reactivated && (
        <Alert tone="success" title="Đã kích hoạt lại khách hàng">
          {state.replayed && 'Quyết định đã được ghi nhận ở lần gửi trước, hệ thống không ghi thêm lịch sử. '}
          Khách hàng được phép phát sinh giao dịch mới nếu đáp ứng điều kiện của từng phân hệ. Hợp đồng đã hủy hoặc hết hiệu lực
          không được tự khôi phục hay gia hạn.
        </Alert>
      )}
      {state?.alreadyActive && (
        <Alert tone="info" title="Khách hàng đang Hoạt động">
          Hệ thống không thực hiện kích hoạt lại và không ghi thêm lịch sử chuyển trạng thái.
        </Alert>
      )}
      {/* 06.7 – A3.1: vẫn xem theo quyền, không tự kích hoạt lại hay mở quyền giao dịch mới. */}
      {customer.status === 'suspended' && customer.suspension && !state?.suspended && !state?.alreadySuspended && (
        <Alert tone="warning" title={`Khách hàng đang Tạm ngưng từ ${formatDate(customer.suspension.at)}`}>
          Bạn vẫn xem được hồ sơ theo quyền. Khách hàng không được phát sinh hợp đồng, bảng giá cho giao dịch mới; việc xem không thay
          đổi trạng thái hay mở lại quyền giao dịch.
        </Alert>
      )}
      {customer.status === 'suspended' && !customer.suspension && !state?.suspended && (
        <Alert tone="warning" title="Khách hàng đang Tạm ngưng">
          Việc xem hoặc cập nhật hồ sơ không thay đổi trạng thái. Giao dịch mới cần được kiểm tra tại phân hệ liên quan.
        </Alert>
      )}
    </>
  );
}

type OverviewProps = {
  customer: Customer;
  catalogs: CustomerCatalogs;
  state: CustomerDetailState | null;
  records: CustomerRecordsState;
  groups: CustomerRecordGroup[];
  onOpenTab: (tab: TabKey) => void;
};

function OverviewTab({ customer, catalogs, state, records, groups, onOpenTab }: OverviewProps) {
  const { can, user } = useAuth();
  const canEdit = can('customers.update') && (user?.roles.includes('TP_KD') || customer.ownerId === user?.id);
  const recentlyChanged = new Set<CustomerField>(state?.updated ? state.changedFields ?? [] : []);
  const last = customer.history.at(-1);
  const notices = latestNotices(customer);
  const today = todayIso();
  const contracts = records.contracts.status === 'ok' ? records.contracts.data : [];
  const prices = records.priceLists.status === 'ok' ? records.priceLists.data : [];
  const activeContracts = contracts.filter(contract => contractStatusAt(contract, today) === 'active').length;
  const activePrices = new Set(prices.filter(price => priceApplies(price, today)).map(price => price.chainId ?? price.code)).size;
  const field = (key: CustomerField, label = CUSTOMER_FIELD_LABELS[key]) => (
    <div key={key} className={key === 'name' ? 'customer-detail__item customer-detail__item--full' : 'customer-detail__item'}>
      <dt>{label}{recentlyChanged.has(key) && <span className="recent-tag">Mới cập nhật</span>}</dt>
      <dd>{formatFieldValue(key, customer[key], catalogs) || (key === 'serviceGroups' ? customer.legacyInterestedServices : '') || '—'}</dd>
    </div>
  );
  return <>
    <div className="customer-overview-metrics">
      {groups.includes('contracts') && <button type="button" onClick={() => onOpenTab('hop-dong')}>
        <span>Hợp đồng</span><strong>{groupCount(records, 'contracts') ?? '—'}</strong>
        {contracts.length > 0 && <small>{activeContracts} đang hiệu lực</small>}
      </button>}
      {groups.includes('priceLists') && <button type="button" onClick={() => onOpenTab('bang-gia')}>
        <span>Bảng giá</span><strong>{groupCount(records, 'priceLists') ?? '—'}</strong>
        {prices.length > 0 && <small>{activePrices} đang áp dụng</small>}
      </button>}
      <div><span>Hợp tác từ</span><strong>{customer.createdAt ? formatDate(customer.createdAt) : '—'}</strong></div>
    </div>
    <div className="customer-layout">
      <div className="customer-layout__main">
        <section className="customer-card">
          <div className="customer-card__heading"><h2>Thông tin doanh nghiệp</h2></div>
          <dl className="customer-detail__grid">
            {field('name', 'Tên doanh nghiệp')}
            {field('taxCode')}
            {field('customerGroup')}
            {field('address')}
            {field('serviceGroups', 'Dịch vụ quan tâm')}
          </dl>
          <hr className="customer-card__divider" />
          <div className="customer-card__heading"><h2>Thông tin người đại diện</h2></div>
          <dl className="customer-detail__grid">{field('representative')}</dl>
        </section>

        <section className="customer-card">
          <div className="record-card__title-row">
            <h2>Thông tin liên hệ</h2>
            {canEdit && <ButtonLink to={ROUTES.customerEdit(customer.code) + '#nguoi-lien-he'} variant="secondary">
              <Icon name="users" size={16} /> Quản lý liên hệ
            </ButtonLink>}
          </div>
          <CurrentContactSummary customer={customer} />
        </section>
        <StatusDecisionCards customer={customer} />
      </div>

      <aside className="customer-layout__side">
        <section className="side-card">
          <h2 className="side-card__title">Phụ trách khách hàng</h2>
          <span className="side-card__value">{customer.ownerName || '—'}</span>
          <span className="side-card__label">Phòng Kinh doanh</span>
        </section>
        <details className="side-card customer-management">
          <summary className="side-card__title">Thông tin quản lý</summary>
          <dl className="customer-detail__grid customer-detail__grid--single">
            <DecisionItem label="Phiên bản">{customer.version}</DecisionItem>
            <DecisionItem label="Người tạo">{customer.createdBy || '—'}</DecisionItem>
            <DecisionItem label="Thời điểm tạo">{customer.createdAt ? formatDateTime(customer.createdAt) : '—'}</DecisionItem>
            <DecisionItem label="Người cập nhật">{last?.by || '—'}</DecisionItem>
            <DecisionItem label="Cập nhật lần cuối">{last ? formatDateTime(last.at) : '—'}</DecisionItem>
          </dl>
        </details>
        <CustomerCoordinationCard code={customer.code} version={customer.version} />
        {notices && <DepartmentNoticesCard notices={notices} />}
      </aside>
    </div>
  </>;
}

/** Thông báo bộ phận của quyết định trạng thái hiện hành. */
function latestNotices(customer: Customer) {
  if (customer.status === 'suspended') return customer.suspension?.notices.length ? customer.suspension.notices : null;
  return customer.reactivation?.notices ?? null;
}

function evidenceNames(files: { name: string }[]) {
  return files.length ? files.map((f) => f.name).join(', ') : '—';
}

/** Quyết định tạm ngưng hiện hành + phương án (03.6 / 03.7) hoặc quyết định kích hoạt lại gần nhất (04.5). */
function StatusDecisionCards({ customer }: { customer: Customer }) {
  const { suspension, reactivation } = customer;
  if (customer.status === 'suspended' && suspension) {
    const reasonGroup = customerStatusApi.getSuspensionReasonGroups().find((g) => g.code === suspension.reasonGroup)?.label;
    return (
      <>
        <section id="quyet-dinh-tam-ngung" className="customer-card">
          <div className="customer-card__heading">
            <h2>Quyết định tạm ngưng hiện hành</h2>
          </div>
          <dl className="customer-detail__grid customer-detail__grid--single">
            <DecisionItem label="Trạng thái">Hoạt động → Tạm ngưng</DecisionItem>
            <DecisionItem label="Nhóm lý do">{reasonGroup ?? suspension.reasonGroup}</DecisionItem>
            <DecisionItem label="Nội dung">{suspension.reason}</DecisionItem>
            <DecisionItem label="Căn cứ">{evidenceNames(suspension.evidence)}</DecisionItem>
            <DecisionItem label="Người xác nhận">
              {suspension.decidedBy} · {suspension.decidedByTitle}
            </DecisionItem>
            <DecisionItem label="Thời điểm áp dụng">{formatDateTime(suspension.at)}</DecisionItem>
            {suspension.coordinationNote && <DecisionItem label="Ghi chú phối hợp">{suspension.coordinationNote}</DecisionItem>}
          </dl>
        </section>
        {suspension.plan.length > 0 && (
          <section className="customer-card">
            <div className="customer-card__heading">
              <h2>Phương án xử lý đã ghi nhận</h2>
            </div>
            <ul className="check-list">
              {suspension.plan.map((item) => (
                <li key={item.id} className="check-list__item">
                  <Icon name="info" className="icon-tone--info" />
                  <span className="check-list__text">
                    <span className="check-list__label">
                      {item.code} · {item.option}
                    </span>
                    <span className="check-list__detail">{item.planNote}</span>
                  </span>
                  <StatusBadge label={item.department} tone="info" />
                </li>
              ))}
            </ul>
          </section>
        )}
      </>
    );
  }
  if (customer.status === 'active' && reactivation) {
    return (
      <>
        <section className="customer-card">
          <div className="customer-card__heading">
            <h2>Quyết định kích hoạt lại</h2>
          </div>
          <dl className="customer-detail__grid customer-detail__grid--single">
            <DecisionItem label="Trạng thái">Tạm ngưng → Hoạt động</DecisionItem>
            <DecisionItem label="Lý do">{reactivation.reason}</DecisionItem>
            {reactivation.exception && (
              <DecisionItem label="Quyết định ngoại lệ">
                {reactivation.exception.decisionNo} · {reactivation.exception.content}
              </DecisionItem>
            )}
            <DecisionItem label="Căn cứ">{evidenceNames(reactivation.evidence)}</DecisionItem>
            <DecisionItem label="Người xác nhận">
              {reactivation.decidedBy} · {reactivation.decidedByTitle}
            </DecisionItem>
            <DecisionItem label="Thời điểm">{formatDateTime(reactivation.at)}</DecisionItem>
          </dl>
        </section>
        {(customer.closedRecords?.length ?? 0) > 0 && (
          <section className="customer-card">
            <div className="customer-card__heading">
              <h2>Hồ sơ đã đóng</h2>
            </div>
            <ul className="check-list">
              {customer.closedRecords!.map((record) => (
                <li key={record.code} className="check-list__item">
                  <Icon name="info" className="icon-tone--neutral" />
                  <span className="check-list__text">
                    <span className="check-list__label">
                      {record.code} · {record.title}
                    </span>
                    <span className="check-list__detail">{record.note}</span>
                  </span>
                  <StatusBadge label={record.status} tone="neutral" />
                </li>
              ))}
            </ul>
          </section>
        )}
      </>
    );
  }
  return null;
}
