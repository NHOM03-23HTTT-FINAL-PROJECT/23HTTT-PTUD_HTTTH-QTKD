import type { IconName } from '@/components/icon/Icon';
import type { Permission, WorkspaceKey } from './roles';
import { describeRecord, ROUTES } from './routes';

export type NavItem = {
  label: string;
  path: string;
  icon: IconName;
  permission?: Permission;
  badge?: number;
  approvalStep?: 'sales' | 'legal' | 'board';
  /** UC/module sẽ triển khai màn hình này; hiển thị trên trang giữ chỗ. */
  module: string;
};

export type NavGroup = {
  title: string;
  items: NavItem[];
};

const TRACK_PROGRESS: NavItem = {
  label: 'Theo dõi tiến độ',
  path: '/phe-duyet/tien-do',
  icon: 'clock',
  permission: 'approvals.track',
  module: 'Phê duyệt (APR)',
};

const APPROVAL_HISTORY: NavItem = {
  label: 'Lịch sử phê duyệt',
  path: '/phe-duyet/lich-su',
  icon: 'history',
  permission: 'approvals.track',
  module: 'Phê duyệt (APR)',
};

/** SYS-CTR-10 · Trưởng bộ phận phân công người duyệt cho bước của bộ phận mình. */
const APPROVAL_ASSIGNMENTS: NavItem = {
  label: 'Phân công người duyệt',
  path: '/phe-duyet/phan-cong',
  icon: 'users',
  permission: 'approvals.assign',
  module: 'Phê duyệt (APR)',
};

const CONTRACT_LIST: NavItem = {
  label: 'Danh sách hợp đồng',
  path: '/hop-dong',
  icon: 'file',
  permission: 'contracts.view',
  module: 'Hợp đồng (CTR)',
};

const AREA_LOOKUP: NavItem = {
  label: 'Tra cứu khu vực',
  path: '/khu-vuc/tra-cuu',
  icon: 'map-pin',
  permission: 'areas.view',
  module: 'Khu vực (ARE)',
};

const OUTPUT_LIST: NavItem = {
  label: 'Danh sách sản lượng', path: ROUTES.outputs, icon: 'list',
  permission: 'outputs.view', module: 'Sản lượng (OUT)',
};

const PRICE_LOOKUP: NavItem = {
  label: 'Tra cứu bảng giá', path: ROUTES.priceLookup, icon: 'search',
  permission: 'prices.view', module: 'Bảng giá (PRC)',
};

const PAYMENT_LOOKUP: NavItem = {
  label: 'Tra cứu bảng thanh toán', path: ROUTES.paymentLookup, icon: 'search',
  permission: 'payments.view', module: 'Thanh toán (PAY)',
};

export const COORDINATION_INBOX: NavItem = {
  label: 'Yêu cầu phối hợp phòng ban', path: ROUTES.coordinationInbox, icon: 'users',
  module: 'Phối hợp phòng ban',
};

/** Sidebar theo vai trò, lấy theo các màn 05.x trên page Dùng chung (CHUNG). */
export const WORKSPACE_NAV: Record<WorkspaceKey, NavGroup[]> = {
  'kinh-doanh': [
    {
      title: 'KHÁCH HÀNG',
      items: [
        { label: 'Danh sách khách hàng', path: '/khach-hang', icon: 'users', permission: 'customers.view', module: 'Khách hàng (CUS)' },
        { label: 'Tạo khách hàng', path: '/khach-hang/tao-moi', icon: 'user-plus', permission: 'customers.create', module: 'Khách hàng (CUS)' },
      ],
    },
    {
      title: 'HỢP ĐỒNG',
      items: [
        { ...CONTRACT_LIST, label: 'Hợp đồng của tôi' },
        { label: 'Tạo hợp đồng', path: '/hop-dong/tao-moi', icon: 'file-plus', permission: 'contracts.create', module: 'Hợp đồng (CTR)' },
        { label: 'Hồ sơ hủy ngang / chấm dứt', path: ROUTES.contractExits, icon: 'file', permission: 'contracts.create', module: 'Hợp đồng (CTR)' },
        { label: 'Cần chỉnh sửa', path: '/hop-dong/can-chinh-sua', icon: 'edit', permission: 'contracts.create', badge: 1, module: 'Hợp đồng (CTR)' },
        { label: 'Hồ sơ chờ tôi duyệt', path: '/phe-duyet/cho-duyet', icon: 'inbox', permission: 'approvals.approve', approvalStep: 'sales', module: 'Phê duyệt (APR)' },
      ],
    },
    {
      title: 'BẢNG GIÁ',
      items: [
        { label: 'Danh sách bảng giá', path: '/bang-gia', icon: 'file', permission: 'contracts.view', module: 'Bảng giá (PRC)' },
        PRICE_LOOKUP,
        { label: 'Lập bảng giá', path: '/bang-gia/lap-moi', icon: 'file-plus', permission: 'contracts.create', module: 'Bảng giá (PRC)' },
      ],
    },
    { title: 'THANH TOÁN', items: [PAYMENT_LOOKUP] },
    { title: 'PHÊ DUYỆT', items: [APPROVAL_ASSIGNMENTS, TRACK_PROGRESS, APPROVAL_HISTORY] },
    { title: 'KHU VỰC', items: [AREA_LOOKUP] },
  ],
  'khai-thac': [
    { title: 'HỢP ĐỒNG', items: [{ label: 'Xác nhận sản lượng và chi phí', path: ROUTES.contractExits, icon: 'inbox', permission: 'outputs.view', module: 'Hợp đồng (CTR)' }] },
    {
      title: 'KHU VỰC',
      items: [
        { ...AREA_LOOKUP, icon: 'search' },
        { label: 'Sơ đồ phân cấp', path: '/khu-vuc/so-do', icon: 'layers', permission: 'areas.view', module: 'Khu vực (ARE)' },
        { label: 'Tạo khu vực', path: '/khu-vuc/tao-moi', icon: 'map-pin', permission: 'areas.create', module: 'Khu vực (ARE)' },
      ],
    },
    {
      title: 'QUẢN LÝ KHU VỰC',
      items: [
        { label: 'Đổi khu vực cha', path: '/khu-vuc/doi-khu-vuc-cha', icon: 'edit', permission: 'areas.manage', module: 'Khu vực (ARE)' },
        { label: 'Phân công nhân sự', path: '/khu-vuc/phan-cong-nhan-su', icon: 'users', permission: 'areas.manage', module: 'Khu vực (ARE)' },
      ],
    },
    {
      title: 'SẢN LƯỢNG',
      items: [
        OUTPUT_LIST,
        { ...OUTPUT_LIST, label: 'Ghi nhận sản lượng', path: ROUTES.outputCreate, icon: 'file-plus', permission: 'outputs.create' },
        { ...OUTPUT_LIST, label: 'Tiếp nhận dữ liệu khu vực', path: ROUTES.outputSources, icon: 'inbox', permission: 'outputs.create' },
        { ...OUTPUT_LIST, label: 'Chuẩn bị khóa kỳ', path: ROUTES.outputPeriods, icon: 'lock', permission: 'outputs.submit' },
        { ...OUTPUT_LIST, label: 'Kỳ chờ xem xét', path: ROUTES.outputReviewQueue, icon: 'inbox', permission: 'outputs.lock' },
        { ...OUTPUT_LIST, label: 'Chờ xác nhận sản lượng', path: ROUTES.volumeQueue, icon: 'inbox', permission: 'payments.confirm-volume' },
      ],
    },
    { title: 'THANH TOÁN', items: [PAYMENT_LOOKUP] },
  ],
  'ke-toan': [
    { title: 'HỢP ĐỒNG', items: [{ label: 'Xác nhận nghĩa vụ tài chính', path: ROUTES.contractExits, icon: 'inbox', permission: 'outputs.view', module: 'Hợp đồng (CTR)' }] },
    { title: 'SẢN LƯỢNG', items: [{ ...OUTPUT_LIST, label: 'Sản lượng đã khóa', icon: 'lock' }] },
    {
      title: 'THANH TOÁN',
      items: [
        { label: 'Bảng thanh toán', path: ROUTES.payments, icon: 'list', permission: 'payments.view', module: 'Thanh toán (PAY)' },
        PAYMENT_LOOKUP,
        { label: 'Lập bảng thanh toán', path: ROUTES.paymentCreate, icon: 'file-plus', permission: 'payments.create', module: 'Thanh toán (PAY)' },
        { label: 'Bảng thanh toán chờ duyệt', path: ROUTES.paymentApprovals, icon: 'inbox', permission: 'approvals.approve', module: 'Thanh toán (PAY)' },
        { label: 'Đề nghị hủy bảng thanh toán', path: ROUTES.paymentCancellations, icon: 'x-circle', permission: 'payments.cancel', module: 'Thanh toán (PAY)' },
      ],
    },
    { title: 'BẢNG GIÁ', items: [PRICE_LOOKUP] },
    { title: 'KHÁCH HÀNG', items: [{ label: 'Khách hàng tạm ngưng', path: ROUTES.billingDossiers, icon: 'users', permission: 'customers.billing-dossier', module: 'Khách hàng (CUS)' }] },
    { title: 'KHU VỰC', items: [AREA_LOOKUP] },
  ],
  'phap-che': [
    {
      title: 'RÀ SOÁT PHÁP LÝ',
      items: [
        APPROVAL_ASSIGNMENTS,
        { label: 'Rà soát hủy ngang / chấm dứt', path: ROUTES.contractExits, icon: 'inbox', permission: 'approvals.review-legal', module: 'Hợp đồng (CTR)' },
        { label: 'Chờ rà soát pháp lý', path: '/phe-duyet/cho-ra-soat', icon: 'shield', permission: 'approvals.review-legal', approvalStep: 'legal', module: 'Phê duyệt (APR)' },
        { label: 'Đã rà soát', path: '/phe-duyet/da-ra-soat', icon: 'check', permission: 'approvals.review-legal', module: 'Phê duyệt (APR)' },
      ],
    },
    { title: 'HỢP ĐỒNG', items: [CONTRACT_LIST] },
    {
      title: 'KHÁCH HÀNG',
      items: [{ label: 'Tra cứu khách hàng', path: ROUTES.contractCustomers, icon: 'users', permission: 'contracts.view', module: 'Khách hàng (CUS)' }],
    },
    { title: 'PHÊ DUYỆT', items: [TRACK_PROGRESS] },
    { title: 'KHU VỰC', items: [AREA_LOOKUP] },
  ],
  bgd: [
    {
      title: 'PHÊ DUYỆT',
      items: [
        APPROVAL_ASSIGNMENTS,
        { label: 'Hồ sơ chờ phê duyệt', path: '/phe-duyet/cho-phe-duyet', icon: 'inbox', permission: 'approvals.approve', approvalStep: 'board', module: 'Phê duyệt (APR)' },
        { label: 'Bảng thanh toán chờ duyệt', path: ROUTES.paymentApprovals, icon: 'inbox', permission: 'approvals.approve', module: 'Thanh toán (PAY)' },
        { label: 'Chờ ký', path: '/hop-dong/cho-ky', icon: 'edit', permission: 'contracts.view', module: 'Hợp đồng (CTR)' },
        { label: 'Đề nghị hủy chờ duyệt', path: ROUTES.paymentCancellationRequests, icon: 'x-circle', permission: 'payments.cancel-approve', module: 'Thanh toán (PAY)' },
        { label: 'Yêu cầu chỉnh sửa chờ duyệt', path: ROUTES.paymentRevisionRequests, icon: 'edit', permission: 'payments.approve-revision', module: 'Thanh toán (PAY)' },
      ],
    },
    {
      title: 'HỒ SƠ',
      items: [
        CONTRACT_LIST,
        { label: 'Bảng giá', path: '/bang-gia', icon: 'list', permission: 'contracts.view', module: 'Bảng giá (PRC)' },
        { label: 'Bảng thanh toán', path: ROUTES.payments, icon: 'mail', permission: 'payments.view', module: 'Thanh toán (PAY)' },
        PRICE_LOOKUP,
        PAYMENT_LOOKUP,
        { ...OUTPUT_LIST, label: 'Đề nghị mở khóa kỳ', path: ROUTES.outputUnlocks, icon: 'refresh', permission: 'outputs.unlock.decide' },
        TRACK_PROGRESS,
      ],
    },
    { title: 'KHU VỰC', items: [AREA_LOOKUP] },
  ],
  'quan-tri': [
    {
      title: 'NGƯỜI DÙNG',
      items: [
        { label: 'Tài khoản người dùng', path: '/quan-tri/tai-khoan', icon: 'users', permission: 'users.manage', module: 'Người dùng & phân quyền' },
        { label: 'Vai trò & phân quyền', path: '/quan-tri/vai-tro', icon: 'shield', permission: 'roles.manage', module: 'Người dùng & phân quyền' },
      ],
    },
    {
      title: 'HỆ THỐNG',
      items: [
        { label: 'Nhật ký hệ thống', path: '/quan-tri/nhat-ky', icon: 'activity', permission: 'audit.view', module: 'Nhật ký (Audit)' },
        { label: 'Danh mục dùng chung', path: '/quan-tri/danh-muc', icon: 'list', permission: 'catalogs.manage', module: 'Danh mục (CHUNG)' },
      ],
    },
  ],
};

/** Gợi ý ô tìm kiếm trên Topbar theo phân hệ. */
export const WORKSPACE_SEARCH_PLACEHOLDER: Record<WorkspaceKey, string> = {
  'kinh-doanh': 'Tìm khách hàng, hợp đồng, khu vực…',
  'khai-thac': 'Tìm khu vực theo mã, tên, khu vực cha…',
  'ke-toan': 'Tìm kiếm…',
  'phap-che': 'Tìm khách hàng, hợp đồng, khu vực…',
  bgd: 'Tìm khách hàng, hợp đồng, khu vực…',
  'quan-tri': 'Tìm tài khoản, vai trò, quy trình…',
};

/** Màn hình dùng chung cho mọi vai trò (không cần quyền nghiệp vụ). */
export const ACCOUNT_NAV = {
  profile: { label: 'Thông tin cá nhân', path: '/tai-khoan/thong-tin', icon: 'user', module: 'Tài khoản cá nhân' },
  changePassword: { label: 'Đổi mật khẩu', path: '/doi-mat-khau', icon: 'lock', module: 'UC-CHUNG-04 · Đổi mật khẩu' },
  contactAdmin: { label: 'Liên hệ Quản trị hệ thống', path: '/lien-he-quan-tri', icon: 'mail', module: 'Hỗ trợ người dùng' },
} satisfies Record<string, NavItem>;

/** Tên dễ đọc của một đường dẫn, ví dụ "Hợp đồng HD-2026-013" hoặc "Danh sách khách hàng" (03.4). */
export function describePath(path: string, workspace?: WorkspaceKey): string {
  const record = describeRecord(path);
  if (record) return `${record.name} ${record.code}`;
  const pathname = path.split(/[?#]/)[0];
  return findNavItem(pathname, workspace)?.label ?? 'Bảng điều khiển';
}

/**
 * Tra mục menu theo đường dẫn để trang giữ chỗ biết tên màn hình và quyền cần có.
 * Ưu tiên menu của phân hệ hiện tại vì cùng một đường dẫn có thể mang nhãn khác nhau.
 */
export function findNavItem(pathname: string, workspace?: WorkspaceKey): NavItem | undefined {
  if (pathname === COORDINATION_INBOX.path) return COORDINATION_INBOX;
  const shared = Object.values(ACCOUNT_NAV).find((item) => item.path === pathname);
  if (shared) return shared;
  const ordered = workspace
    ? [WORKSPACE_NAV[workspace], ...Object.values(WORKSPACE_NAV)]
    : Object.values(WORKSPACE_NAV);
  for (const groups of ordered) {
    for (const group of groups) {
      const item = group.items.find((i) => i.path === pathname);
      if (item) return item;
    }
  }
  return undefined;
}
