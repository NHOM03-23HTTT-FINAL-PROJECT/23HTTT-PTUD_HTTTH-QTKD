import { useState, useEffect } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import { useNotifications } from '@/features/notifications/hooks/useNotifications';
import { DashboardHeader, PendingTasksCard, StatGrid } from '../components/DashboardCards';
import {
  AccountingWorkspace,
  AdminWorkspace,
  ReviewWorkspace,
  OperationsManagerWorkspace,
  OperationsStaffWorkspace,
  OperationsWorkspace,
  SalesManagerWorkspace,
  SalesStaffWorkspace,
} from '../components/RoleWorkspaces';
import {
  areasApi,
  type AreaDashboardArea,
  type AreaDashboardDto,
  type AreaDashboardNode,
} from '@/features/areas/api/areasApi';
import { formatDateTime } from '@/utils/format';
import type { AreaRow, AreaTreeNode, DashboardBase, OperationsManagerDashboardData, OperationsStaffDashboardData } from '../types/dashboard';

/** Phần tĩnh của trang làm việc khi vai trò chưa có dữ liệu nghiệp vụ riêng (hoặc dữ liệu đang tải). */
const EMPTY_BASE: DashboardBase = { greeting: '', actions: {}, pending: { items: [], unread: 0 }, stats: [] };
const ACCOUNTING_BASE: DashboardBase = {
  greeting: 'Tài khoản đã sẵn sàng. Chức năng Kế toán sẽ hiển thị khi được cấp quyền.',
  actions: {},
  pending: { items: [], emptyText: 'Chưa có hồ sơ chờ xử lý – chức năng Bảng thanh toán, đối soát mở ở sprint sau.', unread: 0 },
  stats: [],
};

/** State gửi kèm khi bị chuyển về trang làm việc vì không có quyền với trang đã yêu cầu (01.9). */
export type ForbiddenRedirectState = { forbidden?: string };

function areaIsActive(status: number | string): boolean {
  return status === 0 || String(status).toLowerCase() === 'active';
}

function flattenAreaTree(nodes: AreaDashboardNode[], depth: 0 | 1 | 2 = 0): AreaTreeNode[] {
  const result: AreaTreeNode[] = [];
  for (const node of nodes) {
    const isActive = areaIsActive(node.status);
    let badge: { label: string; tone: 'accent' | 'warning' } | undefined = undefined;
    if (depth === 0) {
      badge = { label: 'Cấp 1', tone: 'accent' };
    } else if (!isActive) {
      badge = { label: 'Tạm ngưng', tone: 'warning' };
    }

    result.push({
      name: node.areaName,
      depth: depth as 0 | 1 | 2,
      badge,
    });

    if (node.children && node.children.length > 0 && depth < 2) {
      result.push(...flattenAreaTree(node.children, (depth + 1) as 1 | 2));
    }
  }
  return result;
}

function areaDashboardRow(dto: AreaDashboardArea, incomplete = false): AreaRow {
  let parentName = dto.parentAreaName || dto.parentAreaCode || '';
  if (!parentName && dto.hierarchyPath) {
    const parts = dto.hierarchyPath.split('/').filter(Boolean);
    if (parts.length > 1) parentName = parts[parts.length - 2];
  }
  const missing = [dto.areaM2 <= 0 ? 'diện tích' : '', dto.capacity <= 0 ? 'sức chứa' : ''].filter(Boolean);
  const change = incomplete
    ? `Thiếu ${missing.join(' và ')}`
    : dto.technicalDescription || `Diện tích ${dto.areaM2 || '—'} m² · Sức chứa ${dto.capacity || '—'}`;
  const active = areaIsActive(dto.status);
  return {
    code: dto.areaCode,
    name: dto.areaName,
    change,
    level: `Cấp ${dto.level}`,
    parent: parentName || '—',
    status: { label: active ? 'Đang hoạt động' : 'Tạm ngưng', tone: active ? 'success' : 'warning' },
  };
}

function operationsStaffData(dto: AreaDashboardDto): OperationsStaffDashboardData {
  return {
    totalAreas: dto.totalAreas,
    activeCount: dto.activeCount,
    suspendedCount: dto.suspendedCount,
    incompleteCount: dto.incompleteCount,
    level1Count: dto.level1Count,
    level2Count: dto.level2Count,
    level3Count: dto.level3Count,
    recentAreas: (dto.recentAreas ?? []).map((area) => areaDashboardRow(area)),
    incompleteAreas: (dto.incompleteAreas ?? []).map((area) => areaDashboardRow(area, true)),
    areaTree: flattenAreaTree(dto.areaTree ?? []),
  };
}

function operationsManagerData(dto: AreaDashboardDto): OperationsManagerDashboardData {
  return {
    ...operationsStaffData(dto),
    unassignedAreas: (dto.unassignedAreas ?? []).map((area) => areaDashboardRow(area)),
    suspendedAreas: (dto.suspendedAreas ?? []).map((item) => ({
      area: areaDashboardRow(item.area),
      reason: item.reason || 'Chưa ghi nhận lý do',
      changedBy: item.changedBy || 'Chưa xác định',
      changedAt: item.changedAt ? formatDateTime(item.changedAt) : 'Chưa xác định',
    })),
  };
}

/** Trang làm việc theo vai trò sau đăng nhập (UC-CHUNG-01 bước 10, frame 05.1 → 05.6). */
let cachedOpsData: AreaDashboardDto | null = null;

export function DashboardPage() {
  const { user } = useAuth();
  const location = useLocation();
  const [opsData, setOpsData] = useState<AreaDashboardDto | null>(() => cachedOpsData || areasApi.getCachedDashboard());
  const [opsLoading, setOpsLoading] = useState(() => !opsData);
  const [opsError, setOpsError] = useState(false);
  const [opsRetry, setOpsRetry] = useState(0);
  const { unread, setPanelOpen } = useNotifications();

  const workspace = user?.departmentInfo.workspace;

  useEffect(() => {
    if (workspace === 'khai-thac') {
      let active = true;
      setOpsError(false);
      if (!cachedOpsData) setOpsLoading(true);
      areasApi.fetchDashboardAsync().then((res) => {
        if (!active) return;
        if (res) {
          cachedOpsData = res;
          setOpsData(res);
        } else {
          setOpsError(true);
        }
        setOpsLoading(false);
      });
      return () => {
        active = false;
      };
    }
  }, [opsRetry, workspace]);

  if (!user || !workspace) return null;

  const base = workspace === 'ke-toan' ? ACCOUNTING_BASE : EMPTY_BASE;
  const forbidden = (location.state as ForbiddenRedirectState | null)?.forbidden;
  const operations = opsData ? operationsStaffData(opsData) : null;
  const operationsManager = opsData ? operationsManagerData(opsData) : null;

  if (user.primaryRole.code === 'NV_KD') {
    return (
      <SalesStaffWorkspace
        user={user}
        forbidden={forbidden}
        unread={unread}
        onOpenNotifications={() => setPanelOpen(true)}
      />
    );
  }

  if (user.primaryRole.code === 'TP_KD') {
    return (
      <SalesManagerWorkspace
        user={user}
        forbidden={forbidden}
      />
    );
  }

  if (user.primaryRole.code === 'NV_KT') {
    return (
      <OperationsStaffWorkspace
        user={user}
        forbidden={forbidden}
        unread={unread}
        onOpenNotifications={() => setPanelOpen(true)}
        data={operations}
        loading={opsLoading}
        error={opsError}
        onRetry={() => setOpsRetry((value) => value + 1)}
      />
    );
  }

  if (user.primaryRole.code === 'TP_KT') {
    return (
      <OperationsManagerWorkspace
        user={user}
        forbidden={forbidden}
        unread={unread}
        onOpenNotifications={() => setPanelOpen(true)}
        data={operationsManager}
        loading={opsLoading}
        error={opsError}
        onRetry={() => setOpsRetry((value) => value + 1)}
      />
    );
  }

  if (user.primaryRole.code === 'NV_PC') {
    return (
      <ReviewWorkspace
        user={user}
        forbidden={forbidden}
      />
    );
  }

  if (user.primaryRole.code === 'TP_PC') {
    return (
      <ReviewWorkspace
        user={user}
        forbidden={forbidden}
        manager
      />
    );
  }

  if (user.primaryRole.code === 'GD' || user.primaryRole.code === 'TGD') {
    return (
      <ReviewWorkspace
        user={user}
        forbidden={forbidden}
        stepKey="board"
        manager={user.primaryRole.code === 'TGD'}
      />
    );
  }

  if (user.primaryRole.code === 'QTHT') {
    return <AdminWorkspace user={user} forbidden={forbidden} />;
  }

  const greeting = opsData
    ? `Danh mục mặt bằng hiện có ${opsData.totalAreas} khu vực trên 3 cấp phân cấp.`
    : base.greeting;

  const stats = opsData
    ? [
        {
          label: 'Tổng khu vực',
          value: String(opsData.totalAreas),
          hint: `${opsData.activeCount} Active · ${opsData.suspendedCount} tạm ngưng`,
          icon: 'map-pin' as const,
        },
        {
          label: 'Cấp 1 · Cảng',
          value: String(opsData.level1Count),
          hint: opsData.level1Names.length > 0 ? opsData.level1Names.join(', ') : 'Chưa có cảng',
          icon: 'building' as const,
        },
        {
          label: 'Cấp 2 · Bến / Bãi',
          value: String(opsData.level2Count),
          hint: `Thuộc ${opsData.level1Count} cảng`,
          icon: 'layers' as const,
        },
        {
          label: 'Cấp 3 · Ô / Vị trí',
          value: String(opsData.level3Count),
          hint: 'Đơn vị ghi nhận sản lượng',
          icon: 'grid' as const,
        },
      ]
    : base.stats;

  const pending = opsData
    ? {
        items: [
          { count: opsData.incompleteCount, label: 'khu vực cần cập nhật thông số' },
          { count: opsData.suspendedCount, label: 'đề xuất tạm ngưng chờ xác nhận' },
        ],
        unread: opsData.incompleteCount > 0 ? 1 : 0,
        viewAllTo: ROUTES.areaLookup,
      }
    : base.pending;

  const recentAreas: AreaRow[] | undefined = operations?.recentAreas;
  const treeNodes: AreaTreeNode[] | undefined = operations?.areaTree;

  return (
    <>
      <DashboardHeader
        name={user.fullName}
        greeting={greeting}
        actions={base.actions}
        customActions={
          workspace === 'khai-thac' ? (
            <>
              <div className="area-segmented" role="radiogroup" aria-label="Kiểu hiển thị">
                <Link to={ROUTES.areaLookup} className="area-segmented__option" role="radio">
                  Dạng bảng
                </Link>
                <Link to={ROUTES.areaHierarchy} className="area-segmented__option" role="radio">
                  Sơ đồ cây
                </Link>
              </div>
              <ButtonLink to={ROUTES.areaCreate}>Thêm mới khu vực</ButtonLink>
            </>
          ) : undefined
        }
      />
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập nội dung này">
          Đường dẫn bạn mở ({forbidden}) nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc
          theo vai trò.
        </Alert>
      )}
      <PendingTasksCard pending={pending} unread={unread} onOpenNotifications={() => setPanelOpen(true)} />
      <StatGrid stats={stats} />
      {workspace === 'khai-thac' && <OperationsWorkspace areas={recentAreas} areaTree={treeNodes} />}
      {workspace === 'ke-toan' && <AccountingWorkspace user={user} />}
    </>
  );
}
