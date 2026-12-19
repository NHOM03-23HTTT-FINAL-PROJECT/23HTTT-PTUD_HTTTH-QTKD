import { useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';
import { useAuth, type CurrentUser } from '@/app/providers/AuthProvider';
import { SessionProvider } from '@/app/providers/SessionProvider';
import { Icon } from '@/components/icon/Icon';
import { APPROVAL_CENTER, COORDINATION_INBOX, WORKSPACE_NAV, type NavItem } from '@/constants/navigation';
import { useApprovalCenter } from '@/features/approval-center/useApprovalCenter';
import { ROUTES } from '@/constants/routes';
import { NotificationBell } from '@/features/notifications/components/NotificationBell';
import { NotificationsProvider } from '@/features/notifications/hooks/useNotifications';
import { useApprovalInboxCount } from '@/features/contracts/hooks/useApprovalInboxCount';
import { useWorkInboxCount } from '@/features/coordination/useWorkInboxCount';
import { AccountMenu } from './AccountMenu';
import './MainLayout.css';

/** App shell sau đăng nhập: Topbar + Sidebar theo vai trò + vùng làm việc (frame 05.x). */
export function MainLayout() {
  const { user } = useAuth();
  const approvalCenter = useApprovalCenter();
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
  const operationsWorkspace = workspace === 'khai-thac' && (
    areaWorkspace || financeWorkspace || pathname === ROUTES.outputs || pathname.startsWith(ROUTES.outputs + '/')
    || pathname === ROUTES.coordinationInbox || pathname === ROUTES.contractExits || pathname.startsWith(ROUTES.contractExits + '/')
  );

  return (
    <SessionProvider user={user}>
      <NotificationsProvider userId={user.id}>
      <div className="app-shell" data-accent={workspace} data-mobile-nav={menuOpen} data-ui-theme="contract">
        <Topbar user={user} menuOpen={menuOpen} toggleMenu={() => menuOpen ? closeMenu() : setOpenOnLocation(locationKey)} />
        <div className="app-shell__body">
          <Sidebar user={user} menuOpen={menuOpen} closeMenu={closeMenu} showApprovalCenter={approvalCenter.enabled} approvalCount={approvalCenter.badge} />
          {menuOpen && <button className="app-shell__nav-backdrop" type="button" onClick={closeMenu} aria-label="Đóng điều hướng" tabIndex={-1} />}
          <main className={['app-shell__workspace', operationsWorkspace && 'operations-workspace', dashboard && 'dashboard-workspace', financeWorkspace && 'finance-workspace', areaWorkspace && 'area-workspace', customerWorkspace && 'customer-workspace'].filter(Boolean).join(' ')}>
            <Outlet context={approvalCenter} />
          </main>
        </div>
      </div>
      </NotificationsProvider>
    </SessionProvider>
  );
}

function Topbar({ user, menuOpen, toggleMenu }: { user: CurrentUser; menuOpen: boolean; toggleMenu: () => void }) {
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
function Sidebar({ user, menuOpen, closeMenu, showApprovalCenter, approvalCount }: {
  user: CurrentUser; menuOpen: boolean; closeMenu: () => void; showApprovalCenter: boolean; approvalCount?: number;
}) {
  const isOperations = user.departmentInfo.workspace === 'khai-thac';
  const [collapsed, setCollapsed] = useState(false);
  const showIconsOnly = collapsed && !menuOpen;
  const inbox = useApprovalInboxCount(user);
  const showCoordination = user.primaryRole.code !== 'QTHT';
  const isBoard = user.departmentInfo.workspace === 'bgd';
  const workCount = useWorkInboxCount(showCoordination);
  const operationsBadges: Record<string, number | undefined> = {
    [ROUTES.outputReviewQueue]: workCount?.period,
    [ROUTES.volumeQueue]: workCount?.volume,
    [ROUTES.contractExits]: workCount?.exit,
  };
  const workspaceLinks = <>
    <SidebarLink item={{ label: 'Tổng quan', path: ROUTES.dashboard, icon: 'grid', module: '' }} />
    {showApprovalCenter && <SidebarLink item={{ ...APPROVAL_CENTER, badge: approvalCount }} />}
    {showCoordination && <SidebarLink item={{ ...COORDINATION_INBOX, badge: workCount?.total }} />}
  </>;
  const areaRecordNavPath = ROUTES.areaLookup;
  const groups = WORKSPACE_NAV[user.departmentInfo.workspace]
    .map((group) => ({
      ...group,
      items: group.items.filter(item => (!item.permission || user.permissions.has(item.permission))
        && (!item.requires || user.permissions.has(item.requires))
        && (!item.roles || item.roles.includes(user.primaryRole.code))),
    }))
    .filter((group) => group.items.length > 0);

  return (
    <nav id="workspace-navigation" className={`sidebar${isOperations ? ' sidebar--operations' : ''}${showIconsOnly ? ' sidebar--collapsed' : ''}`} aria-label="Điều hướng chính"
      onClick={(event) => { if (event.target instanceof Element && event.target.closest("a")) closeMenu(); }}
      onKeyDown={(event) => { if (event.key === "Escape") closeMenu(); }}>
      <div className="sidebar__header">
        {!isOperations && <span>Điều hướng</span>}
        <button className="sidebar__toggle" type="button" aria-expanded={!collapsed}
          aria-label={collapsed ? 'Mở rộng sidebar' : 'Thu gọn sidebar'}
          title={collapsed ? 'Mở rộng' : 'Thu gọn'} onClick={() => setCollapsed(value => !value)}>
          <span className="sidebar__toggle-glyph" aria-hidden="true" />
        </button>
      </div>
      {isBoard || isOperations ? <div className="sidebar__section sidebar__section--first">
        <p className="sidebar__group">{isOperations ? 'ĐIỀU HƯỚNG' : 'KHÔNG GIAN LÀM VIỆC'}</p>
        {workspaceLinks}
      </div> : workspaceLinks}

      {groups.map(group => {
        const links = group.items.map(item => <SidebarLink key={item.path}
              item={{ ...item, badge: item.approvalStep
                ? item.approvalStep === inbox.step ? inbox.count : undefined
                : isOperations ? operationsBadges[item.path] : undefined }}
              activeForAreaRecord={item.path === areaRecordNavPath}
              activeForContractRecord={item.path === ROUTES.contracts + '?document=contract'}
              activeForTrackedProgress={item.path === ROUTES.approvalTracking}
              operations={isOperations}
              nested={!!group.icon}
              outputAccess={user.permissions.has('outputs.unlock.decide') ? 'board' :
                user.permissions.has('outputs.lock') ? 'manager' : user.permissions.has('outputs.adjust') ? 'staff' : undefined}
        />);
        return <div key={group.title} className="sidebar__section">
          {group.icon ? showIconsOnly ? (
            <button type="button" className="sidebar__item sidebar__branch-toggle" title={group.title}
              aria-label={`Mở nhóm ${group.title}`} onClick={() => setCollapsed(false)}><Icon name={group.icon} size={16} /></button>
          ) : (
            <details className="sidebar__tree" open>
              <summary className="sidebar__item sidebar__tree-title">
                <Icon name={group.icon} size={16} />
                <span className="sidebar__label">{group.title}</span>
                <Icon name="chevron" size={14} className="sidebar__tree-chevron" />
              </summary>
              <div className="sidebar__children">{links}</div>
            </details>
          ) : <><p className="sidebar__group">{group.title}</p>{links}</>}
        </div>;
      })}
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
  operations = false,
  nested = false,
  outputAccess,
}: {
  item: NavItem;
  activeForAreaRecord?: boolean;
  activeForContractRecord?: boolean;
  activeForTrackedProgress?: boolean;
  operations?: boolean;
  nested?: boolean;
  outputAccess?: 'board' | 'manager' | 'staff';
}) {
  const { pathname, state, search } = useLocation();
  const [target, query] = item.path.split('?');
  const params = new URLSearchParams(search);
  const expected = new URLSearchParams(query);
  const queryKeys = target === ROUTES.payments ? ['view'] : target === ROUTES.approvalLegal ? ['tab', 'loai']
    : target === ROUTES.approvalCenter ? ['nhom', 'loai'] : target === ROUTES.contracts ? ['document']
    : target === ROUTES.contractExits || target === ROUTES.signingInbox ? ['loai'] : [];
  const queryMatches = queryKeys.every(key => params.get(key) === expected.get(key)
    || (target === ROUTES.contracts && key === 'document' && !params.has(key) && expected.get(key) === 'contract'))
    && (!expected.has('trang-thai') || params.get('trang-thai') === expected.get('trang-thai'));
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
    activeForContractRecord && pathname.startsWith(ROUTES.contracts + '/') && !pathname.startsWith(ROUTES.contractExits) && !fromTracking;
  const isAppendixRecord = expected.get('document') === 'appendix' && pathname.startsWith('/phu-luc/');
  const isTrackedProgress = activeForTrackedProgress && fromTracking;
  const outputRecord = pathname.startsWith(`${ROUTES.outputs}/`);
  const outputRequest = pathname === ROUTES.outputUnlocks || pathname.startsWith(`${ROUTES.outputUnlocks}/`);
  const outputHistory = pathname.endsWith('/lich-su');
  const outputEdit = pathname.endsWith('/dieu-chinh');
  const relatedOutputPath = !outputRecord ? undefined
    : operations && pathname.startsWith(ROUTES.volumeQueue + '/') ? ROUTES.volumeQueue
    : operations && pathname === ROUTES.outputPeriods ? ROUTES.outputs
    : operations && (pathname === ROUTES.outputCreate || pathname === ROUTES.outputSources || outputEdit) ? ROUTES.outputs
    : outputRequest ? outputAccess === 'manager' ? ROUTES.outputReviewQueue : ROUTES.outputUnlocks
    : outputHistory ? ROUTES.outputs
    : outputAccess === 'staff' && outputEdit ? ROUTES.outputCreate
    : pathname.startsWith(`${ROUTES.outputPeriods}/`) ? outputAccess === 'manager' ? ROUTES.outputReviewQueue
      : outputAccess === 'staff' && !operations ? ROUTES.outputPeriods : ROUTES.outputs
    : /^\/san-luong\/[^/]+$/.test(pathname) ? ROUTES.outputs : undefined;
  const isOutputRecord = item.path === relatedOutputPath && pathname !== ROUTES.outputReviewQueue &&
    (operations || ![ROUTES.outputCreate, ROUTES.outputSources, ROUTES.outputPeriods].some(path => path === pathname));
  const isOperationsExit = operations && item.path === ROUTES.contractExits && pathname.startsWith(ROUTES.contractExits + '/');
  const isCancellationDetail = item.path === ROUTES.paymentCancellations
    && pathname.startsWith(ROUTES.paymentCancellations + '/');
  const isPaymentDetail = item.path === ROUTES.payments
    && pathname.startsWith(ROUTES.payments + '/')
    && ![ROUTES.paymentApprovals, ROUTES.paymentCancellations, ROUTES.paymentCancellationRequests,
      ROUTES.paymentRevisionRequests].some(path => pathname === path || pathname.startsWith(path + '/'));
  const isAccountingCancellation = target === ROUTES.payments && expected.get('view') === 'cancel'
    && pathname.startsWith(ROUTES.paymentCancellations + '/');
  const isOperationsPayment = operations && item.path === ROUTES.paymentLookup && pathname.startsWith(ROUTES.paymentWorkflow(''));

  return (
    <Link
      to={item.path}
      title={item.label}
      aria-current={pathname === target && queryMatches ? 'page' : undefined}
      className={pathname === target && queryMatches || isAreaRecord || isContractRecord || isAppendixRecord || isTrackedProgress || isOutputRecord || isOperationsExit || isOperationsPayment || isCancellationDetail || isPaymentDetail || isAccountingCancellation
        ? 'sidebar__item sidebar__item--active' : 'sidebar__item'}
    >
      {!nested && <Icon name={item.icon} size={16} />}
      <span className="sidebar__label">{item.label}</span>
      {item.badge ? <span className="sidebar__badge" aria-label={`${item.badge} hồ sơ chờ xử lý`}>{item.badge}</span> : null}
    </Link>
  );
}
