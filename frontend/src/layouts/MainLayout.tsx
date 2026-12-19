import { useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';
import { useAuth, type CurrentUser } from '@/app/providers/AuthProvider';
import { SessionProvider } from '@/app/providers/SessionProvider';
import { Icon } from '@/components/icon/Icon';
import { COORDINATION_INBOX, WORKSPACE_NAV, WORKSPACE_SEARCH_PLACEHOLDER, type NavItem } from '@/constants/navigation';
import { ROUTES } from '@/constants/routes';
import { NotificationBell } from '@/features/notifications/components/NotificationBell';
import { NotificationsProvider } from '@/features/notifications/hooks/useNotifications';
import { useApprovalInboxCount } from '@/features/contracts/hooks/useApprovalInboxCount';
import { AccountMenu } from './AccountMenu';
import './MainLayout.css';

/** App shell sau đăng nhập: Topbar + Sidebar theo vai trò + vùng làm việc (frame 05.x). */
export function MainLayout() {
  const { user } = useAuth();
  const { pathname, key: locationKey } = useLocation();
  const [openOnLocation, setOpenOnLocation] = useState<string>();
  const menuOpen = openOnLocation === locationKey;
  const closeMenu = () => setOpenOnLocation(undefined);
  if (!user) return null;
  const workspace = user.departmentInfo.workspace;
  const areaWorkspace = /^\/khu-vuc(\/|$)/.test(pathname);
  const customerWorkspace = /^\/khach-hang(\/|$)/.test(pathname);
  const dashboard = pathname === ROUTES.dashboard;
  const financeWorkspace = /^\/bang-thanh-toan(\/|$)/.test(pathname)
    || (workspace === 'ke-toan' && /^\/san-luong(\/|$)/.test(pathname));
  const outputWorkspace = workspace !== 'ke-toan' && /^\/san-luong(\/|$)/.test(pathname);
  const neutralTheme = dashboard || financeWorkspace || outputWorkspace || areaWorkspace || customerWorkspace || /^\/(hop-dong|phu-luc|de-xuat-gia-han|phe-duyet|bang-gia)(\/|$)/.test(pathname);

  return (
    <SessionProvider user={user}>
      <NotificationsProvider userId={user.id}>
      <div className="app-shell" data-accent={workspace} data-mobile-nav={menuOpen} data-ui-theme={neutralTheme ? 'contract' : undefined}>
        <Topbar user={user} menuOpen={menuOpen} toggleMenu={() => menuOpen ? closeMenu() : setOpenOnLocation(locationKey)} />
        <div className="app-shell__body">
          <Sidebar user={user} menuOpen={menuOpen} closeMenu={closeMenu} />
          {menuOpen && <button className="app-shell__nav-backdrop" type="button" onClick={closeMenu} aria-label="Đóng điều hướng" tabIndex={-1} />}
          <main className={['app-shell__workspace', dashboard && 'dashboard-workspace', financeWorkspace && 'finance-workspace', areaWorkspace && 'area-workspace', customerWorkspace && 'customer-workspace', outputWorkspace && 'output-workspace'].filter(Boolean).join(' ')}>
            <Outlet />
          </main>
        </div>
      </div>
      </NotificationsProvider>
    </SessionProvider>
  );
}

function Topbar({ user, menuOpen, toggleMenu }: { user: CurrentUser; menuOpen: boolean; toggleMenu: () => void }) {
  const workspace = user.departmentInfo.workspace;

  return (
    <header className="topbar">
      <button className="topbar__icon-button topbar__menu-toggle" type="button" onClick={toggleMenu}
        aria-label="Điều hướng chính" aria-controls="workspace-navigation" aria-expanded={menuOpen}>
        <Icon name={menuOpen ? 'x' : 'list'} />
      </button>
      <NavLink to={ROUTES.dashboard} className="topbar__logo">
        <span className="topbar__mark">
          <Icon name="layers" />
        </span>
        <span>
          <span className="topbar__brand">ABC Logistics</span>
          <span className="topbar__product">ERP Quản trị kinh doanh</span>
        </span>
      </NavLink>

      <label className="topbar__search">
        <Icon name="search" />
        <span className="visually-hidden">Tìm kiếm</span>
        <input type="search" placeholder={WORKSPACE_SEARCH_PLACEHOLDER[workspace]} />
      </label>

      <div className="topbar__spacer" />

      <span className="topbar__module">
        <span className="topbar__module-dot" />
        {user.departmentInfo.name}
      </span>

      <NotificationBell />

      <span className="topbar__divider" />

      <AccountMenu user={user} />
    </header>
  );
}

/** "Đổi mật khẩu" và "Đăng xuất" nằm trong menu tài khoản trên Topbar, không lặp lại ở Sidebar. */
function Sidebar({ user, menuOpen, closeMenu }: { user: CurrentUser; menuOpen: boolean; closeMenu: () => void }) {
  const { pathname, search } = useLocation();
  const isAccounting = user.departmentInfo.workspace === 'ke-toan';
  const paymentView = new URLSearchParams(search).get('view') ?? '';
  const [collapsed, setCollapsed] = useState(false);
  const showIconsOnly = collapsed && !menuOpen;
  const inbox = useApprovalInboxCount(user);
  const areaRecordNavPath = user.departmentInfo.workspace === 'khai-thac' ? ROUTES.areas : ROUTES.areaLookup;
  const groups = WORKSPACE_NAV[user.departmentInfo.workspace]
    .map((group) => ({
      ...group,
      items: group.items.filter((item) => !item.permission || user.permissions.has(item.permission)),
    }))
    .filter((group) => group.items.length > 0);

  return (
    <nav id="workspace-navigation" className={`sidebar${showIconsOnly ? ' sidebar--collapsed' : ''}`} aria-label="Điều hướng chính"
      onClick={(event) => { if (event.target instanceof Element && event.target.closest("a")) closeMenu(); }}
      onKeyDown={(event) => { if (event.key === "Escape") closeMenu(); }}>
      <div className="sidebar__header">
        <span>Điều hướng</span>
        <button className="sidebar__toggle" type="button" aria-expanded={!collapsed}
          aria-label={collapsed ? 'Mở rộng sidebar' : 'Thu gọn sidebar'}
          title={collapsed ? 'Mở rộng' : 'Thu gọn'} onClick={() => setCollapsed(value => !value)}>
          <span className="sidebar__toggle-glyph" aria-hidden="true" />
        </button>
      </div>
      <SidebarLink item={{ label: 'Tổng quan', path: ROUTES.dashboard, icon: 'grid', module: '' }} />
      <SidebarLink item={COORDINATION_INBOX} />

      {groups.map((group) => (
        <div key={group.title} className="sidebar__section">
          <p className="sidebar__group">{group.title}</p>
          {group.items.map((item) => (
            <div key={item.path} className="sidebar__entry"><SidebarLink
              item={{ ...item, badge: item.approvalStep
                ? item.approvalStep === inbox.step ? inbox.count : undefined
                : undefined }}
              activeForAreaRecord={item.path === areaRecordNavPath}
              activeForContractRecord={item.path === ROUTES.contracts}
              activeForTrackedProgress={item.path === ROUTES.approvalTracking}
              outputAccess={user.permissions.has('outputs.unlock.decide') ? 'board' :
                user.permissions.has('outputs.lock') ? 'manager' : user.permissions.has('outputs.adjust') ? 'staff' : undefined}
            />
            {isAccounting && !showIconsOnly && item.path === ROUTES.payments && <div className="sidebar__children">
              {[
                { view: '', label: 'Danh sách', show: true },
                { view: 'approval', label: 'Duyệt thanh toán', show: user.permissions.has('approvals.approve') },
                { view: 'cancel', label: 'Đề nghị hủy', show: user.permissions.has('payments.cancel') },
              ].filter(link => link.show).map(link => {
                const active = pathname === ROUTES.payments && paymentView === link.view;
                return <Link key={link.view} to={{ pathname: ROUTES.payments, search: link.view ? `?view=${link.view}` : '' }}
                  aria-current={active ? 'page' : undefined} className={`sidebar__item${active ? ' sidebar__item--active' : ''}`}>{link.label}</Link>;
              })}
            </div>}</div>
          ))}
        </div>
      ))}
    </nav>
  );
}

/**
 * Khớp chính xác các màn menu để "/khu-vuc" không sáng ở "/khu-vuc/so-do"; riêng hồ sơ động giữ sáng mục đã dẫn
 * người dùng tới hồ sơ (Danh sách với Phòng Khai thác, Tra cứu với các phòng chỉ xem). Màn tiến độ hợp đồng mở từ
 * "Theo dõi tiến độ" (state.backTo trỏ về danh sách đó) giữ sáng mục này; mở từ chi tiết thì giữ sáng danh sách hợp đồng.
 */
function SidebarLink({
  item,
  activeForAreaRecord = false,
  activeForContractRecord = false,
  activeForTrackedProgress = false,
  outputAccess,
}: {
  item: NavItem;
  activeForAreaRecord?: boolean;
  activeForContractRecord?: boolean;
  activeForTrackedProgress?: boolean;
  outputAccess?: 'board' | 'manager' | 'staff';
}) {
  const { pathname, state } = useLocation();
  const reservedAreaPaths = new Set<string>([
    ROUTES.areaCreate,
    ROUTES.areaHierarchy,
    ROUTES.areaLookup,
    ROUTES.areaChangeParent,
    ROUTES.areaAssignStaff,
  ]);
  const isAreaRecord =
    activeForAreaRecord &&
    !reservedAreaPaths.has(pathname) &&
    /^\/khu-vuc\/[^/]+(?:\/chinh-sua)?$/.test(pathname);
  const isProgress = /^\/hop-dong\/HD-\d{4}-\d{3,}\/tien-do$/.test(pathname);
  const fromTracking = isProgress && Boolean((state as { backTo?: string } | null)?.backTo?.startsWith(ROUTES.approvalTracking));
  const isContractRecord =
    activeForContractRecord && pathname.startsWith(ROUTES.contracts + '/') && !fromTracking;
  const isTrackedProgress = activeForTrackedProgress && fromTracking;
  const outputRecord = pathname.startsWith(`${ROUTES.outputs}/`);
  const outputRequest = pathname === ROUTES.outputUnlocks || pathname.startsWith(`${ROUTES.outputUnlocks}/`);
  const outputHistory = pathname.endsWith('/lich-su');
  const outputEdit = pathname.endsWith('/dieu-chinh');
  const relatedOutputPath = !outputRecord ? undefined
    : pathname === ROUTES.volumeQueue || pathname.startsWith(`${ROUTES.volumeQueue}/`) ? ROUTES.volumeQueue
    : outputRequest ? outputAccess === 'manager' ? ROUTES.outputReviewQueue : ROUTES.outputUnlocks
    : outputHistory ? ROUTES.outputs
    : outputAccess === 'staff' && outputEdit ? ROUTES.outputCreate
    : pathname.startsWith(`${ROUTES.outputPeriods}/`) ? outputAccess === 'manager' ? ROUTES.outputReviewQueue
      : outputAccess === 'staff' ? ROUTES.outputPeriods : ROUTES.outputs
    : /^\/san-luong\/[^/]+$/.test(pathname) ? ROUTES.outputs : undefined;
  const isOutputRecord = item.path === relatedOutputPath &&
    ![ROUTES.outputCreate, ROUTES.outputSources, ROUTES.outputPeriods, ROUTES.outputReviewQueue].some(path => path === pathname);
  const isCancellationDetail = item.path === ROUTES.paymentCancellations
    && pathname.startsWith(ROUTES.paymentCancellations + '/');
  const isPaymentDetail = item.path === ROUTES.payments
    && pathname.startsWith(ROUTES.payments + '/')
    && ![ROUTES.paymentApprovals, ROUTES.paymentCancellations, ROUTES.paymentCancellationRequests,
      ROUTES.paymentChangeRequests, ROUTES.paymentRevisionRequests].some(path => pathname === path || pathname.startsWith(path + '/'));
  const isAccountingCancellation = item.path === ROUTES.payments && pathname.startsWith(ROUTES.paymentCancellations + '/');

  return (
    <NavLink
      to={item.path}
      end
      title={item.label}
      className={({ isActive }) =>
        isActive || isAreaRecord || isContractRecord || isTrackedProgress || isOutputRecord || isCancellationDetail || isPaymentDetail || isAccountingCancellation
          ? 'sidebar__item sidebar__item--active' : 'sidebar__item'
      }
    >
      <Icon name={item.icon} size={16} />
      <span className="sidebar__label">{item.label}</span>
      {item.badge ? <span className="sidebar__badge" aria-label={`${item.badge} hồ sơ chờ xử lý`}>{item.badge}</span> : null}
    </NavLink>
  );
}
