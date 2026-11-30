import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { actionLabel, entityTypeLabel } from '@/features/audit-logs/utils/auditLabels';
import type { AuditLogItem } from '@/features/audit-logs/types/auditLog';
import { USER_STATUS_BADGE, departmentName, roleName, usersPath } from '@/features/users/utils/userPresentation';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import type { ActivityItem, StatItem } from '../types/dashboard';
import { adminDashboardApi, notificationCode, type AdminDepartment, type AdminUser, type FailedNotification } from '../api/adminDashboardApi';
import { ActivityCard, DashboardHeader, PanelCard, StatGrid, TableCard } from './DashboardCards';
import { workspaceMeta } from './WorkQueue';
import { CodeLink, LOADING, Stack, waitingDays, type LoadState } from './workspaceShared';
import './AdminWorkspace.css';

const QUEUE_LIMIT = 8;
const MISSING_MANAGER_PATH = `${ROUTES.departments}?truong-phong=chua-co`;

type QueueType = 'notification' | 'department' | 'account';

type QueueRow = {
  type: QueueType;
  key: string;
  code: string;
  name: string;
  status: { label: string; tone: BadgeTone };
  note: string;
  task: string;
  since: string | null;
  priority: number;
  action: string;
  to: string;
};

const TYPE_LABEL: Record<QueueType, string> = { notification: 'Thông báo', department: 'Phòng ban', account: 'Tài khoản' };

function notificationRow(item: FailedNotification): QueueRow {
  return {
    type: 'notification', key: item.id, code: notificationCode(item.id), name: item.content,
    status: { label: 'Gửi lỗi', tone: 'danger' }, note: `${item.recipient} chưa nhận được`, task: 'Kiểm tra người nhận của thông báo',
    since: item.createdAt, priority: 1, action: 'Xem thông báo', to: ROUTES.failedNotifications,
  };
}

function departmentRow(item: AdminDepartment): QueueRow {
  return {
    type: 'department', key: item.departmentId, code: item.code, name: item.departmentName,
    status: { label: 'Chưa có TP', tone: 'warning' }, note: 'Hồ sơ không trình hoặc phân công được', task: 'Gán trưởng phòng cho phòng ban',
    since: null, priority: 3, action: 'Xem phòng ban', to: MISSING_MANAGER_PATH,
  };
}

function accountRow(item: AdminUser): QueueRow {
  return {
    type: 'account', key: item.id, code: item.username, name: `${item.fullName} · ${departmentName(item.department)}`,
    status: { label: 'Tạm khóa', tone: 'danger' }, note: roleName(item.roles[0]), task: 'Mở khóa hoặc vô hiệu hóa tài khoản',
    since: null, priority: 3, action: 'Xem tài khoản', to: usersPath('TemporarilyLocked', item.username),
  };
}

const waitingText = (since: string | null) => (since ? (waitingDays(since) === 0 ? 'Hôm nay' : `${waitingDays(since)} ngày`) : '—');

const QUEUE_COLUMNS: Column<QueueRow>[] = [
  { key: 'type', header: 'Loại hồ sơ', width: 110, render: (row) => <span className="queue-type">{TYPE_LABEL[row.type]}</span> },
  {
    key: 'code',
    header: 'Mã · tên hồ sơ',
    width: 220,
    render: (row) => <div className="cell-stack"><CodeLink code={row.code} to={row.to} /><span className="cell-stack__secondary">{row.name}</span></div>,
  },
  {
    key: 'status',
    header: 'Trạng thái',
    width: 210,
    render: (row) => <div className="cell-stack"><StatusBadge {...row.status} /><span className="cell-stack__secondary">{row.note}</span></div>,
  },
  { key: 'task', header: 'Việc cần làm', render: (row) => <span className="queue-task">{row.task}</span> },
  {
    key: 'wait',
    header: 'Chờ từ',
    width: 110,
    render: (row) => <div className="cell-stack"><span className="queue-wait">{waitingText(row.since)}</span><span className="cell-stack__secondary">Ưu tiên {row.priority}</span></div>,
  },
  { key: 'action', header: 'Thao tác', width: 160, render: (row) => <ButtonLink to={row.to} variant="secondary">{row.action}</ButtonLink> },
];

const USER_COLUMNS: Column<AdminUser>[] = [
  { key: 'name', header: 'Họ tên', render: (row) => row.fullName },
  { key: 'username', header: 'Tên đăng nhập', width: 150, render: (row) => <CodeLink code={row.username} to={usersPath(undefined, row.username)} /> },
  { key: 'department', header: 'Phòng ban', width: 150, render: (row) => departmentName(row.department) },
  { key: 'role', header: 'Vai trò', width: 170, render: (row) => roleName(row.roles[0]) },
  { key: 'status', header: 'Trạng thái', width: 150, render: (row) => <StatusBadge {...(USER_STATUS_BADGE[row.status] ?? { label: row.status, tone: 'neutral' })} /> },
];

type PriceFlow = { name: string; steps: string; departments: string };

const OTHER_FLOWS: PriceFlow[] = [
  { name: 'Bảng giá', steps: 'Trưởng phòng Kinh doanh → Ban Giám đốc', departments: 'Kinh doanh · BGĐ' },
  { name: 'Bảng thanh toán', steps: 'Phòng Kế toán → Ban Giám đốc', departments: 'Kế toán · BGĐ' },
];

const FLOW_COLUMNS: Column<PriceFlow>[] = [
  { key: 'name', header: 'Quy trình', width: 160, render: (row) => row.name },
  { key: 'steps', header: 'Các bước', render: (row) => row.steps },
  { key: 'departments', header: 'Phòng phụ trách', width: 180, render: (row) => row.departments },
];

const QUICK_LINKS: { label: string; to: string; icon: IconName }[] = [
  { label: 'Tài khoản người dùng', to: ROUTES.users, icon: 'users' },
  { label: 'Vai trò và phân quyền', to: '/quan-tri/vai-tro', icon: 'shield' },
  { label: 'Nhật ký hệ thống', to: ROUTES.auditLogs, icon: 'history' },
  { label: 'Danh mục dùng chung', to: '/quan-tri/danh-muc', icon: 'list' },
];

function Block<T>({ state, onRetry, children }: { state: LoadState<T>; onRetry: () => void; children: (data: T) => ReactNode }) {
  if (state.kind === 'ready') return <>{children(state.data)}</>;
  return state.kind === 'error' ? (
    <div className="pending-records__message"><strong>Không tải được dữ liệu</strong><button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button></div>
  ) : (
    <p className="pending-records__message">Đang tải…</p>
  );
}

/** Trang làm việc của Quản trị hệ thống. */
export function AdminWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [users, setUsers] = useState<LoadState<AdminUser[]>>(LOADING);
  const [departments, setDepartments] = useState<LoadState<AdminDepartment[]>>(LOADING);
  const [failed, setFailed] = useState<LoadState<FailedNotification[]>>(LOADING);
  const [audit, setAudit] = useState<LoadState<AuditLogItem[]>>(LOADING);
  const [filter, setFilter] = useState<QueueType | 'all'>('all');

  useEffect(() => {
    const controller = new AbortController();
    function load<T>(request: Promise<T>, set: (state: LoadState<T>) => void) {
      set(LOADING);
      request
        .then((data) => { if (!controller.signal.aborted) set({ kind: 'ready', data }); })
        .catch((error: unknown) => {
          if (controller.signal.aborted) return;
          if (error instanceof ApiError && error.status === 401) endSession('expired');
          else set({ kind: 'error' });
        });
    }
    load(adminDashboardApi.users(controller.signal), setUsers);
    load(adminDashboardApi.departments(controller.signal), setDepartments);
    load(adminDashboardApi.failedNotifications(controller.signal), setFailed);
    load(adminDashboardApi.recentAudit(controller.signal).then((page) => page.items), setAudit);
    return () => controller.abort();
  }, [endSession, retry]);

  const retryAll = () => setRetry((value) => value + 1);
  const userRows = users.kind === 'ready' ? users.data : [];
  const departmentRows = departments.kind === 'ready' ? departments.data : [];
  const failedRows = failed.kind === 'ready' ? failed.data : [];
  const withStatus = (status: string) => userRows.filter((row) => row.status === status);
  const locked = withStatus('TemporarilyLocked');
  const noManager = departmentRows.filter((row) => !row.managerId);
  const count = (state: LoadState<unknown>, value: number) => (state.kind === 'ready' ? String(value) : state.kind === 'loading' ? '…' : '—');

  const stats: StatItem[] = [
    { label: 'Thông báo gửi lỗi', value: count(failed, failedRows.length), hint: 'Cần kiểm tra', icon: 'alert', to: ROUTES.failedNotifications, alert: failedRows.length > 0 },
    { label: 'Phòng chưa có trưởng phòng', value: count(departments, noManager.length), hint: 'Chặn trình, phân công', icon: 'building', to: MISSING_MANAGER_PATH },
    { label: 'Đang tạm khóa', value: count(users, locked.length), hint: 'Mở khóa hoặc vô hiệu', icon: 'lock', to: usersPath('TemporarilyLocked') },
    { label: 'Đang hoạt động', value: count(users, withStatus('Active').length), hint: 'Tài khoản', icon: 'users', to: usersPath('Active') },
    { label: 'Vô hiệu hóa', value: count(users, withStatus('Disabled').length), hint: 'Tài khoản', icon: 'pause', to: usersPath('Disabled') },
  ];

  const queue = [...failedRows.map(notificationRow), ...noManager.map(departmentRow), ...locked.map(accountRow)]
    .sort((a, b) => a.priority - b.priority);
  const sources = [failed, departments, users];
  const queueState: LoadState<QueueRow[]> = sources.some((state) => state.kind === 'loading')
    ? LOADING
    : sources.every((state) => state.kind === 'error') ? { kind: 'error' } : { kind: 'ready', data: queue };
  const incomplete = sources.some((state) => state.kind === 'error');
  const visible = queue.filter((row) => filter === 'all' || row.type === filter);
  const tabs = [{ key: 'all' as const, label: 'Tất cả', total: queue.length },
    ...(Object.keys(TYPE_LABEL) as QueueType[]).map((type) => ({ key: type, label: TYPE_LABEL[type], total: queue.filter((row) => row.type === type).length }))];
  const first = queue[0];

  const managerName = (code: string) => {
    const department = departmentRows.find((row) => row.code === code);
    return userRows.find((row) => row.id === department?.managerId)?.fullName ?? 'Chưa chỉ định';
  };
  const contractSteps = [
    { title: 'Rà soát kinh doanh', meta: `Phòng Kinh doanh · ${managerName('KD')}`, mode: 'Tự động', tone: 'success' as const },
    { title: 'Rà soát pháp lý', meta: `Phòng Pháp chế · ${managerName('PC')}`, mode: 'Phân công', tone: 'info' as const },
    { title: 'Phê duyệt', meta: `Ban Giám đốc · ${managerName('BGD')}`, mode: 'Phân công', tone: 'info' as const },
  ];
  const auditItems: ActivityItem[] = (audit.kind === 'ready' ? audit.data : []).map((item) => ({
    title: `${item.actorName ?? 'Hệ thống'} · ${actionLabel(item.action)} ${entityTypeLabel(item.entityType)}${item.entityCode ? ` ${item.entityCode}` : ''}`,
    meta: formatDateTime(item.actedAt),
    tone: 'info' as const,
  }));

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={queueState.kind === 'ready' && !incomplete
          ? `Có ${queue.length} mục cần xử lý: ${failedRows.length} thông báo gửi lỗi, ${noManager.length} phòng ban chưa có trưởng phòng, ${locked.length} tài khoản tạm khóa.`
          : 'Theo dõi tài khoản, phòng ban và nhật ký của hệ thống.'}
        meta={workspaceMeta(user)}
        customActions={
          <>
            <ButtonLink to={ROUTES.auditLogs} variant="secondary">Nhật ký hệ thống</ButtonLink>
            <ButtonLink to={ROUTES.users}>Tài khoản người dùng</ButtonLink>
          </>
        }
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <StatGrid stats={stats} />
      {first && queueState.kind === 'ready' && (
        <section className="first-task" aria-label="Việc nên làm đầu tiên">
          <div className="first-task__body">
            <p className="first-task__eyebrow">Việc nên làm đầu tiên</p>
            <div className="first-task__head">
              <span className="queue-type">{TYPE_LABEL[first.type]}</span>
              <Link to={first.to} className="first-task__code">{first.code} · {first.name}</Link>
              <StatusBadge {...first.status} />
            </div>
            <p className="first-task__task">{first.task}</p>
            <p className="first-task__meta">{first.since ? `Chờ: ${waitingText(first.since)} · ` : ''}Ưu tiên bậc {first.priority}</p>
          </div>
          <ButtonLink to={first.to}>{first.action}</ButtonLink>
        </section>
      )}
      <TableCard title={`Hồ sơ chờ tôi xử lý (${queue.length})`} subtitle="Sắp xếp theo mức ưu tiên, cũ nhất trước trong cùng bậc">
        <Block state={queueState} onRetry={retryAll}>
          {() => (
            <>
              <div className="action-queue__tabs" role="tablist" aria-label="Loại hồ sơ">
                {tabs.map((tab) => (
                  <button key={tab.key} type="button" role="tab" aria-selected={tab.key === filter}
                    className={`action-queue__tab${tab.key === filter ? ' action-queue__tab--active' : ''}`} onClick={() => setFilter(tab.key)}>
                    {tab.label}
                    <span className="action-queue__count">{tab.total}</span>
                  </button>
                ))}
              </div>
              {incomplete && <div className="pending-records__message"><strong>Một phần dữ liệu chưa tải được</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div>}
              <p className="queue-group">Cần tôi xử lý <span>Hiển thị tối đa {QUEUE_LIMIT} dòng · {visible.length} hồ sơ</span></p>
              <DataTable columns={QUEUE_COLUMNS} rows={visible.slice(0, QUEUE_LIMIT)} rowKey={(row) => `${row.type}:${row.key}`} emptyText="Không có mục nào cần xử lý." />
            </>
          )}
        </Block>
      </TableCard>
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard title="Tài khoản người dùng" subtitle="5 tài khoản đầu danh sách" viewAllTo={ROUTES.users}>
            <Block state={users} onRetry={retryAll}>
              {(rows) => <DataTable columns={USER_COLUMNS} rows={rows.slice(0, 5)} rowKey={(row) => row.id} emptyText="Chưa có tài khoản." />}
            </Block>
          </TableCard>
          <TableCard title="Quy trình phê duyệt Bảng giá và Bảng thanh toán" subtitle="Các bước và phòng phụ trách">
            <DataTable columns={FLOW_COLUMNS} rows={OTHER_FLOWS} rowKey={(row) => row.name} />
          </TableCard>
          {audit.kind === 'ready' && auditItems.length > 0 ? (
            <ActivityCard title="Nhật ký hệ thống" subtitle="5 dòng mới nhất" items={auditItems} />
          ) : (
            <PanelCard title="Nhật ký hệ thống">
              <Block state={audit} onRetry={retryAll}>{() => <p className="pending-records__message">Chưa có bản ghi nhật ký.</p>}</Block>
            </PanelCard>
          )}
        </div>
        <div className="dash-main__side">
          <PanelCard title="Quy trình phê duyệt Hợp đồng" subtitle="3 bước · phòng phụ trách và trưởng phòng hiện tại">
            <ol className="admin-flow">
              {contractSteps.map((step, index) => (
                <li key={step.title}>
                  <span className="workflow-step__number">{index + 1}</span>
                  <Stack primary={step.title} secondary={step.meta} />
                  <StatusBadge label={step.mode} tone={step.tone} />
                </li>
              ))}
            </ol>
          </PanelCard>
          <PanelCard title="Truy cập nhanh">
            <nav className="admin-links" aria-label="Truy cập nhanh">
              {QUICK_LINKS.map((link) => (
                <Link key={link.to} to={link.to}><Icon name={link.icon} size={16} />{link.label}<Icon name="arrow-right" size={16} /></Link>
              ))}
            </nav>
          </PanelCard>
        </div>
      </div>
    </>
  );
}
