import type { CurrentUser } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { AreaRow, AreaTreeNode, OperationsManagerDashboardData, OperationsStaffDashboardData, PendingRecord, StatItem, SuspendedAreaRow } from '../types/dashboard';
import { AreaTreeCard, DashboardHeader, PanelCard, PendingRecordsCard, QuickLinksCard, StatGrid, TableCard } from './DashboardCards';
import { CodeLink } from './workspaceShared';

/** Danh sách đã lọc khớp với thẻ "Thiếu thông tin" (gồm cả khu vực tạm ngưng). */
const MISSING_INFO_AREAS_PATH = `${ROUTES.areaLookup}?status=all&missing=info`;

const AREA_COLUMNS: Column<AreaRow>[] = [
  { key: 'code', header: 'Mã khu vực', width: 120, render: (r) => <CodeLink code={r.code} to={`/khu-vuc/${encodeURIComponent(r.code)}`} /> },
  { key: 'name', header: 'Tên khu vực', render: (r) => r.name },
  { key: 'level', header: 'Cấp', width: 70, render: (r) => r.level },
  { key: 'parent', header: 'Khu vực cha', width: 150, render: (r) => r.parent },
  { key: 'status', header: 'Trạng thái', width: 135, render: (r) => <StatusBadge label={r.status.label} tone={r.status.tone} /> },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (r) => <ButtonLink to={ROUTES.areaDetail(r.code)} variant="ghost">Xem</ButtonLink>,
  },
];

export const OPERATIONS_STAFF_QUICK_LINKS = [
  { label: 'Tra cứu khu vực', icon: 'search' as const, to: ROUTES.areaLookup },
  { label: 'Sơ đồ phân cấp', icon: 'layers' as const, to: ROUTES.areaHierarchy },
  { label: 'Tạo khu vực', icon: 'map-pin' as const, to: ROUTES.areaCreate },
];

export const OPERATIONS_MANAGER_QUICK_LINKS = [
  ...OPERATIONS_STAFF_QUICK_LINKS,
  { label: 'Đổi khu vực cha', icon: 'edit' as const, to: ROUTES.areaChangeParent },
  { label: 'Phân công nhân sự khu vực', icon: 'users' as const, to: ROUTES.areaAssignStaff },
];

const SUSPENDED_AREA_COLUMNS: Column<SuspendedAreaRow>[] = [
  {
    key: 'code',
    header: 'Khu vực',
    width: 210,
    render: (row) => (
      <div>
        <CodeLink code={row.area.code} to={ROUTES.areaDetail(row.area.code)} />
        <div>{row.area.name}</div>
      </div>
    ),
  },
  { key: 'reason', header: 'Lý do tạm ngưng', render: (row) => row.reason },
  { key: 'changedBy', header: 'Người chuyển', width: 170, render: (row) => row.changedBy },
  { key: 'changedAt', header: 'Thời điểm', width: 155, render: (row) => row.changedAt },
  {
    key: 'action',
    header: '',
    width: 80,
    align: 'end',
    render: (row) => <ButtonLink to={ROUTES.areaDetail(row.area.code)} variant="ghost">Xem</ButtonLink>,
  },
];

/** UC-CHUNG-07 A3 · Trang làm việc của Nhân viên Khai thác trên toàn bộ phạm vi khu vực. */
export function OperationsStaffWorkspace({
  user,
  forbidden,
  unread,
  onOpenNotifications,
  data,
  loading,
  error,
  onRetry,
  manager = false,
}: {
  user: CurrentUser;
  forbidden?: string;
  unread: number | null;
  onOpenNotifications: () => void;
  data: OperationsStaffDashboardData | OperationsManagerDashboardData | null;
  loading: boolean;
  error: boolean;
  onRetry: () => void;
  manager?: boolean;
}) {
  const managerData = manager ? data as OperationsManagerDashboardData | null : null;
  const incompleteRecords: PendingRecord[] = (data?.incompleteAreas ?? []).map((area) => ({
    kind: 'Khu vực',
    code: area.code,
    title: area.name,
    status: { label: 'Thiếu thông tin', tone: 'warning' },
    assignedAt: '',
    waitingDays: 0,
    to: ROUTES.areaEdit(area.code),
    actionLabel: 'Cập nhật',
    meta: area.change,
  }));
  const unassignedRecords: PendingRecord[] = (managerData?.unassignedAreas ?? []).map((area) => ({
    kind: 'Khu vực',
    code: area.code,
    title: area.name,
    status: { label: 'Chưa có người phụ trách', tone: 'danger' },
    assignedAt: '',
    waitingDays: 0,
    to: ROUTES.areaDetail(area.code),
    actionLabel: 'Phân công',
    meta: 'Khu vực đang hoạt động chưa có nhân sự phụ trách',
  }));
  const pendingRecords = [...incompleteRecords, ...unassignedRecords];
  const stats: StatItem[] = data
    ? [
        {
          label: 'Tổng khu vực',
          value: String(data.totalAreas),
          hint: 'Toàn bộ phạm vi khai thác',
          icon: 'map-pin',
          to: `${ROUTES.areaLookup}?status=all`,
        },
        {
          label: 'Đang hoạt động',
          value: String(data.activeCount),
          hint: 'Khu vực có thể sử dụng',
          icon: 'check',
          to: `${ROUTES.areaLookup}?status=active`,
        },
        {
          label: 'Tạm ngưng',
          value: String(data.suspendedCount),
          hint: 'Khu vực đang ngừng khai thác',
          icon: 'alert',
          to: `${ROUTES.areaLookup}?status=suspended`,
        },
        {
          label: 'Thiếu thông tin',
          value: String(data.incompleteCount),
          hint: 'Chưa có diện tích hoặc sức chứa',
          icon: 'edit',
          to: MISSING_INFO_AREAS_PATH,
        },
      ]
    : [];
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={manager
          ? 'Quản lý toàn bộ khu vực khai thác, phân công nhân sự và theo dõi các khu vực tạm ngưng.'
          : 'Theo dõi toàn bộ khu vực khai thác và cập nhật các hồ sơ còn thiếu thông tin.'}
        meta={`${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`}
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      <PendingRecordsCard
        records={pendingRecords}
        unread={unread}
        loading={loading}
        error={error}
        onRetry={onRetry}
        onOpenNotifications={onOpenNotifications}
        subtitle={manager
          ? 'Khu vực thiếu thông tin hoặc đang hoạt động nhưng chưa có nhân sự phụ trách'
          : 'Khu vực chưa có diện tích hoặc sức chứa, sắp xếp theo mã khu vực'}
        viewAllTo={manager ? ROUTES.areaLookup : MISSING_INFO_AREAS_PATH}
      />
      {error ? (
        <Alert tone="danger" title="Không tải được các chỉ số khu vực" action={<button type="button" onClick={onRetry}>Tải lại</button>}>
          Kiểm tra kết nối rồi thử lại; dữ liệu nghiệp vụ không bị thay đổi.
        </Alert>
      ) : loading ? (
        <section className="card pending-records__message" aria-busy="true">Đang tải các chỉ số khu vực…</section>
      ) : (
        <StatGrid stats={stats} />
      )}
      <div className="dash-main">
        <div className="dash-main__primary">
          <TableCard
            title="Khu vực cập nhật gần đây"
            subtitle="5 khu vực được tạo hoặc thay đổi gần nhất"
            viewAllTo={ROUTES.areaLookup}
          >
            {error ? (
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
              </div>
            ) : loading ? (
              <p className="pending-records__message">Đang tải khu vực…</p>
            ) : data && data.recentAreas.length > 0 ? (
              <DataTable columns={AREA_COLUMNS} rows={data.recentAreas} rowKey={(row) => row.code} />
            ) : (
              <p className="pending-records__message">Chưa có khu vực nào.</p>
            )}
          </TableCard>
          {manager && (
            <TableCard
              title="Khu vực tạm ngưng"
              subtitle="Lý do, người và thời điểm chuyển trạng thái gần nhất"
              viewAllTo={`${ROUTES.areaLookup}?status=suspended`}
            >
              {error ? (
                <div className="pending-records__message">
                  <strong>Không tải được dữ liệu</strong>
                  <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
                </div>
              ) : loading ? (
                <p className="pending-records__message">Đang tải khu vực tạm ngưng…</p>
              ) : managerData && managerData.suspendedAreas.length > 0 ? (
                <DataTable columns={SUSPENDED_AREA_COLUMNS} rows={managerData.suspendedAreas} rowKey={(row) => row.area.code} />
              ) : (
                <p className="pending-records__message">Không có khu vực tạm ngưng.</p>
              )}
            </TableCard>
          )}
        </div>
        <div className="dash-main__side">
          <QuickLinksCard links={manager ? OPERATIONS_MANAGER_QUICK_LINKS : OPERATIONS_STAFF_QUICK_LINKS} />
          {error ? (
            <PanelCard title="Sơ đồ phân cấp mặt bằng">
              <div className="pending-records__message">
                <strong>Không tải được dữ liệu</strong>
                <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
              </div>
            </PanelCard>
          ) : loading || !data ? (
            <PanelCard title="Sơ đồ phân cấp mặt bằng">
              <p className="pending-records__message">Đang tải sơ đồ…</p>
            </PanelCard>
          ) : (
            <AreaTreeCard
              nodes={data.areaTree}
              counts={{ level1: data.level1Count, level2: data.level2Count, level3: data.level3Count }}
            />
          )}
        </div>
      </div>
    </>
  );
}

/** UC-CHUNG-07 A4 · Trang làm việc của Trưởng phòng Khai thác. */
export function OperationsManagerWorkspace(props: Omit<Parameters<typeof OperationsStaffWorkspace>[0], 'manager'>) {
  return <OperationsStaffWorkspace {...props} manager />;
}

export function OperationsWorkspace({
  areas,
  areaTree,
}: {
  areas?: AreaRow[];
  areaTree?: AreaTreeNode[];
} = {}) {
  const currentAreas = areas ?? [];
  const currentTree = areaTree ?? [];

  return (
    <div className="dash-main">
      <div className="dash-main__primary">
        <TableCard title="Khu vực cập nhật gần đây" subtitle="Tạo mới hoặc chỉnh sửa thông số trong 7 ngày qua" viewAllTo={ROUTES.areaLookup}>
          <DataTable columns={AREA_COLUMNS} rows={currentAreas} rowKey={(r) => r.code} />
        </TableCard>
      </div>
      <div className="dash-main__side">
        <AreaTreeCard nodes={currentTree} />
      </div>
    </div>
  );
}

/* ---------- 05.3 · Kế toán ---------- */
