import { useEffect, useState } from 'react';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { DEPARTMENTS, ROLES, type DepartmentCode, type RoleCode } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { actionLabel, entityTypeLabel } from '@/features/audit-logs/utils/auditLabels';
import type { AuditLogItem } from '@/features/audit-logs/types/auditLog';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import type { ActivityItem, StatItem } from '../types/dashboard';
import { adminDashboardApi, type AdminDepartment, type AdminUser } from '../api/adminDashboardApi';
import { ActionQueueCard, ActivityCard, DashboardHeader, PanelCard, QuickLinksCard, type QueueTab, StatGrid, TableCard, WorkflowCard } from './DashboardCards';
import { CodeLink, LOADING, LoadState, Stack } from './workspaceShared';

const ADMIN_QUICK_LINKS = [
  { label: 'Tài khoản người dùng', icon: 'users' as const, to: '/quan-tri/tai-khoan' },
  { label: 'Vai trò và phân quyền', icon: 'shield' as const, to: '/quan-tri/vai-tro' },
  { label: 'Nhật ký hệ thống', icon: 'activity' as const, to: ROUTES.auditLogs },
  { label: 'Danh mục dùng chung', icon: 'list' as const, to: '/quan-tri/danh-muc' },
];

const USER_STATUS_BADGE: Record<string, { label: string; tone: 'success' | 'warning' | 'neutral' }> = {
  Active: { label: 'Hoạt động', tone: 'success' },
  TemporarilyLocked: { label: 'Tạm khóa', tone: 'warning' },
  Disabled: { label: 'Vô hiệu hóa', tone: 'neutral' },
};

const DEPARTMENT_COLOR: Record<string, string> = {
  KD: 'var(--dept-kinh-doanh)',
  KT: 'var(--dept-khai-thac)',
  KTOAN: 'var(--dept-ke-toan)',
  PC: 'var(--dept-phap-che)',
  BGD: 'var(--dept-bgd)',
};

const USER_COLUMNS: Column<AdminUser>[] = [
  { key: 'username', header: 'Tài khoản', width: 130, render: (r) => <CodeLink code={r.username} to="/quan-tri/tai-khoan" /> },
  { key: 'name', header: 'Họ tên', render: (r) => <Stack primary={r.fullName} secondary={r.email} /> },
  {
    key: 'department',
    header: 'Phòng ban',
    width: 130,
    render: (r) => (
      <span className="dept-badge">
        <span className="dept-badge__dot" style={{ background: DEPARTMENT_COLOR[r.department] ?? 'var(--text-secondary)' }} />
        {DEPARTMENTS[r.department as DepartmentCode]?.shortName ?? r.department}
      </span>
    ),
  },
  { key: 'role', header: 'Vai trò', width: 170, render: (r) => ROLES[r.roles[0] as RoleCode]?.name ?? r.roles[0] ?? '—' },
  {
    key: 'status',
    header: 'Trạng thái',
    width: 110,
    align: 'end',
    render: (r) => {
      const badge = USER_STATUS_BADGE[r.status] ?? { label: r.status, tone: 'neutral' as const };
      return <StatusBadge label={badge.label} tone={badge.tone} />;
    },
  },
];

const NO_MANAGER_COLUMNS: Column<AdminDepartment>[] = [
  { key: 'code', header: 'Mã', width: 90, render: (r) => r.code },
  { key: 'name', header: 'Phòng ban', render: (r) => <Stack primary={r.departmentName} secondary="Chưa có trưởng phòng: hồ sơ không trình hoặc phân công được" /> },
  { key: 'action', header: '', width: 120, align: 'end', render: () => <ButtonLink to="/quan-tri/tai-khoan" variant="secondary">Chỉ định</ButtonLink> },
];

const LOCKED_COLUMNS: Column<AdminUser>[] = [
  ...USER_COLUMNS.filter((column) => column.key !== 'status'),
  { key: 'action', header: '', width: 120, align: 'end', render: () => <ButtonLink to="/quan-tri/tai-khoan" variant="secondary">Mở tài khoản</ButtonLink> },
];

/** UC-CHUNG-07 A10 · Trang làm việc của Quản trị hệ thống, đọc tài khoản, phòng ban và nhật ký từ BE. */
export function AdminWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [users, setUsers] = useState<LoadState<AdminUser[]>>(LOADING);
  const [departments, setDepartments] = useState<LoadState<AdminDepartment[]>>(LOADING);
  const [audit, setAudit] = useState<LoadState<AuditLogItem[]>>(LOADING);
  const [tabChoice, setTabChoice] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const guard = (setter: (state: { kind: 'error' }) => void) => (error: unknown) => {
      if (controller.signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) {
        endSession('expired');
        return;
      }
      setter({ kind: 'error' });
    };
    setUsers(LOADING);
    setDepartments(LOADING);
    setAudit(LOADING);
    adminDashboardApi.users(controller.signal)
      .then((data) => !controller.signal.aborted && setUsers({ kind: 'ready', data }))
      .catch(guard(setUsers));
    adminDashboardApi.departments(controller.signal)
      .then((data) => !controller.signal.aborted && setDepartments({ kind: 'ready', data }))
      .catch(guard(setDepartments));
    adminDashboardApi.recentAudit(controller.signal)
      .then((page) => !controller.signal.aborted && setAudit({ kind: 'ready', data: page.items }))
      .catch(guard(setAudit));
    return () => controller.abort();
  }, [endSession, retry]);

  const retryAll = () => setRetry((value) => value + 1);
  const userRows = users.kind === 'ready' ? users.data : [];
  const departmentRows = departments.kind === 'ready' ? departments.data : [];
  const lockedUsers = userRows.filter((row) => row.status === 'TemporarilyLocked');
  const noManager = departmentRows.filter((row) => !row.managerId);
  const countStatus = (status: string) => userRows.filter((row) => row.status === status).length;
  const managerName = (code: string) => {
    const department = departmentRows.find((row) => row.code === code);
    return userRows.find((row) => row.id === department?.managerId)?.fullName ?? 'Chưa chỉ định';
  };

  const tab = tabChoice ?? (lockedUsers.length === 0 && noManager.length > 0 ? 'no-manager' : 'locked');
  const queueStatus = tab === 'locked' ? users.kind : departments.kind;
  const tabs: QueueTab[] = [
    { key: 'locked', label: 'Tài khoản tạm khóa', count: users.kind === 'ready' ? lockedUsers.length : null, urgent: true },
    { key: 'no-manager', label: 'Phòng ban chưa có trưởng phòng', count: departments.kind === 'ready' ? noManager.length : null, urgent: true },
  ];
  const stats: StatItem[] = [
    { label: 'Tài khoản đang hoạt động', value: String(countStatus('Active')), hint: `Trên tổng ${userRows.length} tài khoản`, icon: 'users', to: '/quan-tri/tai-khoan' },
    { label: 'Tạm khóa', value: String(lockedUsers.length), hint: 'Đăng nhập sai quá số lần', icon: 'lock', to: '/quan-tri/tai-khoan' },
    { label: 'Vô hiệu hóa', value: String(countStatus('Disabled')), hint: 'Không thể đăng nhập', icon: 'alert', to: '/quan-tri/tai-khoan' },
  ];
  const auditItems: ActivityItem[] = (audit.kind === 'ready' ? audit.data : []).map((item) => ({
    title: `${item.actorName ?? 'Hệ thống'} · ${actionLabel(item.action)} ${entityTypeLabel(item.entityType)}${item.entityCode ? ` ${item.entityCode}` : ''}`,
    meta: formatDateTime(item.actedAt),
    tone: 'info' as const,
  }));
  const workflowSteps = [
    { title: 'Rà soát kinh doanh', description: `Phòng Kinh doanh · Trưởng phòng: ${managerName('KD')}` },
    { title: 'Rà soát pháp lý', description: `Phòng Pháp chế · Trưởng phòng: ${managerName('PC')}` },
    { title: 'Phê duyệt', description: `Ban Giám đốc · Tổng Giám đốc: ${managerName('BGD')}` },
  ];
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());
  const statsReady = users.kind === 'ready';

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting="Theo dõi tài khoản, phòng ban và nhật ký của hệ thống."
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
        customActions={
          <>
            <ButtonLink to={ROUTES.auditLogs} variant="secondary">Xem nhật ký</ButtonLink>
            <ButtonLink to="/quan-tri/tai-khoan">Tài khoản người dùng</ButtonLink>
          </>
        }
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <ActionQueueCard
        title="Việc cần làm"
        subtitle="Tài khoản bị khóa và phòng ban thiếu trưởng phòng làm hồ sơ không trình hoặc phân công được"
        tabs={tabs}
        activeKey={tab}
        onTabChange={setTabChoice}
        status={queueStatus}
        onRetry={retryAll}
        empty={tab === 'locked' ? lockedUsers.length === 0 : noManager.length === 0}
        emptyText={tab === 'locked' ? 'Không có tài khoản nào đang tạm khóa.' : 'Mọi phòng ban đều đã có trưởng phòng.'}
        viewAllTo="/quan-tri/tai-khoan"
      >
        {tab === 'locked'
          ? <DataTable columns={LOCKED_COLUMNS} rows={lockedUsers} rowKey={(r) => r.id} />
          : <DataTable columns={NO_MANAGER_COLUMNS} rows={noManager} rowKey={(r) => r.departmentId} />}
      </ActionQueueCard>
      {users.kind === 'error' ? null : statsReady ? <StatGrid stats={stats} /> : (
        <section className="card pending-records__message" aria-busy="true">Đang tải số liệu tài khoản…</section>
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard
            title="Tài khoản người dùng"
            subtitle="5 tài khoản đầu danh sách; mỗi tài khoản gắn với một phòng ban và vai trò"
            viewAllTo="/quan-tri/tai-khoan"
          >
            {users.kind === 'error' ? (
              <div className="pending-records__message"><strong>Không tải được tài khoản</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div>
            ) : users.kind === 'loading' ? (
              <p className="pending-records__message">Đang tải tài khoản…</p>
            ) : (
              <DataTable columns={USER_COLUMNS} rows={userRows.slice(0, 5)} rowKey={(r) => r.id} />
            )}
          </TableCard>
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={ADMIN_QUICK_LINKS} />
          <WorkflowCard
            title="Quy trình phê duyệt Hợp đồng"
            version="Trưởng phòng hiện tại của từng bước"
            steps={workflowSteps}
            editTo="/quan-tri/quy-trinh"
          />
          {audit.kind === 'error' ? (
            <PanelCard title="Nhật ký gần đây"><div className="pending-records__message"><strong>Không tải được nhật ký</strong><button type="button" className="btn btn--ghost" onClick={retryAll}>Tải lại</button></div></PanelCard>
          ) : audit.kind === 'loading' ? (
            <PanelCard title="Nhật ký gần đây"><p className="pending-records__message">Đang tải nhật ký…</p></PanelCard>
          ) : auditItems.length === 0 ? (
            <PanelCard title="Nhật ký gần đây"><p className="pending-records__message">Chưa có bản ghi nhật ký.</p></PanelCard>
          ) : (
            <ActivityCard title="Nhật ký gần đây" items={auditItems} />
          )}
        </div>
      </div>
    </>
  );
}
