import { useEffect, useState } from 'react';
import { useSession } from '@/app/providers/SessionProvider';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { departmentName, roleName, usersPath } from '@/features/users/utils/userPresentation';
import { ApiError } from '@/lib/http/client';
import { adminDashboardApi, notificationCode, type AdminDepartment, type AdminUser, type FailedNotification } from '../api/adminDashboardApi';
import { typeSlices } from '../utils/taskCharts';
import { TableCard } from './DashboardCards';
import { TypeDonut } from './TaskCharts';
import { CodeLink, LOADING, waitingDays, type LoadState } from './workspaceShared';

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
    render: (row) => <span className="queue-wait">{waitingText(row.since)}</span>,
  },
];

/** Việc cần làm của Quản trị hệ thống; một nguồn lỗi không làm mất các nguồn còn lại. */
export function AdminTodo() {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [users, setUsers] = useState<LoadState<AdminUser[]>>(LOADING);
  const [departments, setDepartments] = useState<LoadState<AdminDepartment[]>>(LOADING);
  const [failed, setFailed] = useState<LoadState<FailedNotification[]>>(LOADING);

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
    return () => controller.abort();
  }, [endSession, retry]);

  const sources = [failed, departments, users];
  const loading = sources.some((state) => state.kind === 'loading');
  const incomplete = sources.some((state) => state.kind === 'error');
  const queue = [
    ...(failed.kind === 'ready' ? failed.data.map(notificationRow) : []),
    ...(departments.kind === 'ready' ? departments.data.filter((row) => !row.managerId).map(departmentRow) : []),
    ...(users.kind === 'ready' ? users.data.filter((row) => row.status === 'TemporarilyLocked').map(accountRow) : []),
  ].sort((a, b) => a.priority - b.priority);

  return (
    <div className="admin-todo">
      <TableCard title={loading ? 'Việc cần làm' : `Việc cần làm (${queue.length})`}>
        {incomplete && <div className="pending-records__message"><strong>Một phần dữ liệu chưa tải được</strong><button type="button" className="btn btn--ghost" onClick={() => setRetry((value) => value + 1)}>Tải lại</button></div>}
        {loading
          ? <p className="pending-records__message">Đang tải…</p>
          : <DataTable openRowLink columns={QUEUE_COLUMNS} rows={queue} rowKey={(row) => `${row.type}:${row.key}`} paginationUnit="mục" emptyText={incomplete ? 'Chưa có dữ liệu.' : 'Không có mục nào cần xử lý.'} />}
      </TableCard>
      <TypeDonut slices={typeSlices(queue.map((row) => ({ recordType: row.type, recordLabel: TYPE_LABEL[row.type] })))} />
    </div>
  );
}
