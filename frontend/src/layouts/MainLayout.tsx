import { useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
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
  const { key: locationKey } = useLocation();
  const [openOnLocation, setOpenOnLocation] = useState<string>();
  const menuOpen = openOnLocation === locationKey;
  const closeMenu = () => setOpenOnLocation(undefined);
  if (!user) return null;
  const workspace = user.departmentInfo.workspace;

  return (
    <SessionProvider user={user}>
      <NotificationsProvider userId={user.id}>
      <div className="app-shell" data-accent={workspace} data-mobile-nav={menuOpen}>
        <Topbar user={user} menuOpen={menuOpen} toggleMenu={() => menuOpen ? closeMenu() : setOpenOnLocation(locationKey)} />
        <div className="app-shell__body">
          <Sidebar user={user} closeMenu={closeMenu} />
          {menuOpen && <button className="app-shell__nav-backdrop" type="button" onClick={closeMenu} aria-label="Đóng điều hướng" tabIndex={-1} />}
          <main className="app-shell__workspace">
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
function Sidebar({ user, closeMenu }: { user: CurrentUser; closeMenu: () => void }) {
  const inbox = useApprovalInboxCount(user);
  const areaRecordNavPath = user.departmentInfo.workspace === 'khai-thac' ? ROUTES.areas : ROUTES.areaLookup;
  const groups = WORKSPACE_NAV[user.departmentInfo.workspace]
    .map((group) => ({
      ...group,
      items: group.items.filter((item) => !item.permission || user.permissions.has(item.permission)),
    }))
    .filter((group) => group.items.length > 0);

  return (
    <nav id="workspace-navigation" className="sidebar" aria-label="Điều hướng chính"
      onClick={(event) => { if (event.target instanceof Element && event.target.closest("a")) closeMenu(); }}
      onKeyDown={(event) => { if (event.key === "Escape") closeMenu(); }}>
      <p className="sidebar__group">TỔNG QUAN</p>
      <SidebarLink item={{ label: 'Bảng điều khiển', path: ROUTES.dashboard, icon: 'grid', module: '' }} />
      <SidebarLink item={COORDINATION_INBOX} />

      {groups.map((group) => (
        <div key={group.title} className="sidebar__section">
          <p className="sidebar__group">{group.title}</p>
          {group.items.map((item) => (
            <SidebarLink
              key={item.path}
              item={{ ...item, badge: item.approvalStep
                ? item.approvalStep === inbox.step ? inbox.count : undefined
                : undefined }}
              activeForAreaRecord={item.path === areaRecordNavPath}
              activeForContractRecord={item.path === ROUTES.contracts}
              activeForTrackedProgress={item.path === ROUTES.approvalTracking}
              outputAccess={user.permissions.has('outputs.unlock.decide') ? 'board' :
                user.permissions.has('outputs.lock') ? 'manager' : user.permissions.has('outputs.adjust') ? 'staff' : undefined}
            />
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
    activeForContractRecord && (/^\/hop-dong\/HD-\d{4}-\d{3,}$/.test(pathname) || (isProgress && !fromTracking));
  const isTrackedProgress = activeForTrackedProgress && fromTracking;
  const outputRecord = pathname.startsWith(`${ROUTES.outputs}/`);
  const outputRequest = pathname === ROUTES.outputUnlocks || pathname.startsWith(`${ROUTES.outputUnlocks}/`);
  const outputHistory = pathname.endsWith('/lich-su');
  const outputEdit = pathname.endsWith('/dieu-chinh');
  const relatedOutputPath = !outputRecord ? undefined
    : outputRequest ? outputAccess === 'manager' ? ROUTES.outputReviewQueue : ROUTES.outputUnlocks
    : outputHistory ? ROUTES.outputs
    : outputAccess === 'staff' && outputEdit ? ROUTES.outputCreate
    : pathname.startsWith(`${ROUTES.outputPeriods}/`) ? outputAccess === 'manager' ? ROUTES.outputReviewQueue
      : outputAccess === 'staff' ? ROUTES.outputPeriods : ROUTES.outputs
    : /^\/san-luong\/[^/]+$/.test(pathname) ? ROUTES.outputs : undefined;
  const isOutputRecord = item.path === relatedOutputPath &&
    ![ROUTES.outputCreate, ROUTES.outputSources, ROUTES.outputPeriods, ROUTES.outputReviewQueue].some(path => path === pathname);

  return (
    <NavLink
      to={item.path}
      end
      className={({ isActive }) =>
        isActive || isAreaRecord || isContractRecord || isTrackedProgress || isOutputRecord ? 'sidebar__item sidebar__item--active' : 'sidebar__item'
      }
    >
      <Icon name={item.icon} />
      <span className="sidebar__label">{item.label}</span>
      {item.badge ? <span className="sidebar__badge" aria-label={`${item.badge} hồ sơ chờ xử lý`}>{item.badge}</span> : null}
    </NavLink>
  );
}
