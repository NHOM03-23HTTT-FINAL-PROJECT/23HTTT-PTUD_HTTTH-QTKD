import type { IconName } from '@/components/icon/Icon';
import type { Permission, RoleCode, WorkspaceKey } from './roles';
import { describeRecord, ROUTES } from './routes';

export type NavItem = {
  label: string;
  path: string;
  icon: IconName;
  permission?: Permission;
  requires?: Permission;
  roles?: readonly RoleCode[];
  badge?: number;
  approvalStep?: 'sales' | 'legal' | 'board';
  /** UC/module sẽ triển khai màn hình này; hiển thị trên trang giữ chỗ. */
  module: string;
};

export type NavGroup = {
  title: string;
  icon?: IconName;
  items: NavItem[];
};

/** SYS-CTR-10 · Trưởng bộ phận phân công người duyệt cho bước của bộ phận mình. */
const APPROVAL_ASSIGNMENTS: NavItem = {
  label: 'Chờ phân công',
  path: '/phe-duyet/phan-cong',
  icon: 'users',
  permission: 'approvals.assign',
  module: 'Phê duyệt (APR)',
};

const CONTRACT_LIST: NavItem = {
  label: 'Hợp đồng',
  path: '/hop-dong',
  icon: 'file',
  permission: 'contracts.view',
  module: 'Hợp đồng (CTR)',
};

const AREA_LOOKUP: NavItem = {
  label: 'Khu vực',
  path: '/khu-vuc/tra-cuu',
  icon: 'map-pin',
  permission: 'areas.view',
  module: 'Khu vực (ARE)',
};

const OUTPUT_LIST: NavItem = {
  label: 'Sản lượng', path: ROUTES.outputs, icon: 'list',
  permission: 'outputs.view', module: 'Sản lượng (OUT)',
};

const PRICE_LOOKUP: NavItem = {
  label: 'Bảng giá', path: ROUTES.priceLookup, icon: 'list',
  permission: 'prices.view', module: 'Bảng giá (PRC)',
};

const PAYMENT_LOOKUP: NavItem = {
  label: 'Bảng thanh toán', path: ROUTES.paymentLookup, icon: 'file',
  permission: 'payments.view', module: 'Thanh toán (PAY)',
};

export const APPROVAL_CENTER: NavItem = {
  label: 'Trung tâm phê duyệt', path: ROUTES.approvalCenter, icon: 'inbox',
  permission: 'approvals.approve', module: 'Phê duyệt (APR)',
};

export const COORDINATION_INBOX: NavItem = {
  label: 'Yêu cầu phối hợp', path: ROUTES.coordinationInbox, icon: 'inbox',
  module: 'Phối hợp phòng ban',
};

const CONTRACTS_ONLY: NavItem = { ...CONTRACT_LIST, label: 'Danh sách hợp đồng', path: ROUTES.contracts + '?document=contract' };
const APPENDICES: NavItem = { ...CONTRACT_LIST, label: 'Phụ lục', path: ROUTES.contracts + '?document=appendix' };
const PAYMENT_LIST: NavItem = { ...PAYMENT_LOOKUP, label: 'Danh sách', path: ROUTES.payments };
const PAYMENT_ASSIGNMENTS: NavItem = {
  ...PAYMENT_LOOKUP, label: 'Chờ phân công', path: ROUTES.paymentAssignments,
  requires: 'approvals.assign', roles: ['TP_KTOAN', 'TGD'],
};

function exitLinks(path: string, permission: Permission, roles?: readonly RoleCode[]): NavItem[] {
  return [
    { label: 'Yêu cầu hủy ngang', kind: 'cancellation' },
    { label: 'Yêu cầu chấm dứt', kind: 'termination' },
  ].map(({ label, kind }) => ({
    ...CONTRACT_LIST, label, permission, roles, path: path + (path.includes('?') ? '&' : '?') + 'loai=' + kind,
  }));
}

function centerLink(label: string, group: string, requires?: Permission): NavItem {
  return { ...APPROVAL_CENTER, label, path: ROUTES.approvalCenter + '?nhom=' + group, requires };
}

export const WORKSPACE_NAV: Record<WorkspaceKey, NavGroup[]> = {
  'kinh-doanh': [
    { title: 'Khách hàng', icon: 'users', items: [
      { label: 'Danh sách khách hàng', path: '/khach-hang', icon: 'users', permission: 'customers.view', module: 'Khách hàng (CUS)' },
    ] },
    { title: 'Hợp đồng', icon: 'file', items: [
      CONTRACTS_ONLY, APPENDICES,
      { label: 'Duyệt hồ sơ', path: ROUTES.approvalSales, icon: 'inbox', permission: 'approvals.approve', approvalStep: 'sales', module: 'Phê duyệt (APR)' },
      APPROVAL_ASSIGNMENTS,
      ...exitLinks(ROUTES.contractExits, 'contracts.create', ['NV_KD']),
    ] },
    { title: 'Bảng giá', icon: 'list', items: [
      { ...PRICE_LOOKUP, label: 'Tra cứu bảng giá' },
      { ...PRICE_LOOKUP, label: 'Bảng giá cần xử lý', path: ROUTES.priceLists + '?trang-thai=cho-toi-xu-ly', permission: 'contracts.view' },
    ] },
    { title: 'Bảng thanh toán', icon: 'file', items: [{ ...PAYMENT_LOOKUP, label: 'Tra cứu bảng thanh toán' }] },
    { title: 'Tra cứu', items: [AREA_LOOKUP] },
  ],
  'khai-thac': [
    { title: 'Hợp đồng', icon: 'file', items: exitLinks(ROUTES.contractExits, 'outputs.view') },
    { title: 'Sản lượng', icon: 'list', items: [
      { ...OUTPUT_LIST, label: 'Rà soát kỳ sản lượng', path: ROUTES.outputReviewQueue, icon: 'lock', permission: 'outputs.lock' },
      { ...OUTPUT_LIST, label: 'Xác nhận sản lượng', path: ROUTES.volumeQueue, icon: 'check', permission: 'payments.confirm-volume' },
      { ...OUTPUT_LIST, label: 'Tra cứu sản lượng' },
    ] },
    { title: 'Bảng thanh toán', icon: 'file', items: [{ ...PAYMENT_LOOKUP, label: 'Tra cứu bảng thanh toán' }] },
    { title: 'Tra cứu', items: [AREA_LOOKUP] },
  ],
  'ke-toan': [
    { title: 'Bảng thanh toán', icon: 'file', items: [
      PAYMENT_LIST,
      { ...PAYMENT_LIST, label: 'Duyệt thanh toán', path: ROUTES.payments + '?view=approval', requires: 'approvals.approve' },
      { ...PAYMENT_LIST, label: 'Đề nghị hủy', path: ROUTES.payments + '?view=cancel', requires: 'payments.cancel' },
      PAYMENT_ASSIGNMENTS,
    ] },
    { title: 'Hợp đồng', icon: 'file', items: exitLinks(ROUTES.contractExits, 'outputs.view', ['NV_KTOAN', 'TP_KTOAN']) },
    { title: 'Tra cứu', items: [
      { ...OUTPUT_LIST, label: 'Sản lượng đã khóa', icon: 'lock' },
      PRICE_LOOKUP,
      { label: 'Khách hàng tạm ngưng', path: ROUTES.billingDossiers, icon: 'users', permission: 'customers.billing-dossier', module: 'Khách hàng (CUS)' },
      AREA_LOOKUP,
    ] },
  ],
  'phap-che': [
    { title: 'Hợp đồng', icon: 'file', items: [
      CONTRACTS_ONLY, APPENDICES, APPROVAL_ASSIGNMENTS,
      { label: 'Rà soát pháp lý', path: ROUTES.approvalLegal, icon: 'shield', permission: 'approvals.review-legal', approvalStep: 'legal', module: 'Phê duyệt (APR)' },
      ...exitLinks(ROUTES.approvalLegal + '?tab=exits', 'approvals.review-legal'),
    ] },
    { title: 'Tra cứu', items: [
      { label: 'Tra cứu khách hàng', path: ROUTES.contractCustomers, icon: 'users', permission: 'contracts.view', module: 'Khách hàng (CUS)' },
      AREA_LOOKUP,
    ] },
  ],
  bgd: [
    { title: 'Hợp đồng', icon: 'file', items: [
      CONTRACTS_ONLY, APPENDICES,
      centerLink('Duyệt hồ sơ', 'ho-so'),
      centerLink('Đề nghị hủy hồ sơ', 'huy-hd', 'contracts.view'),
      { ...centerLink('Văn bản hủy ngang / chấm dứt', 'ho-so'), path: ROUTES.approvalCenter + '?nhom=ho-so&loai=van-ban-cham-dut' },
      { ...centerLink('Hồ sơ hợp đồng chờ ký', 'ky', 'contracts.view'), path: ROUTES.signingInbox + '?tab=xu-ly&loai=hop-dong-phu-luc' },
    ] },
    { title: 'Bảng thanh toán', icon: 'file', items: [
      PAYMENT_LIST,
      centerLink('Duyệt thanh toán', 'thanh-toan', 'payments.view'),
      centerLink('Duyệt đề nghị hủy', 'huy', 'payments.cancel-approve'),
      centerLink('Duyệt yêu cầu chỉnh sửa', 'chinh-sua', 'payments.approve-revision'),
      PAYMENT_ASSIGNMENTS,
    ] },
    { title: 'Sản lượng', icon: 'list', items: [
      { ...OUTPUT_LIST, label: 'Tra cứu sản lượng' },
      { ...OUTPUT_LIST, label: 'Đề nghị mở khóa kỳ', path: ROUTES.outputUnlocks, requires: 'outputs.unlock.decide' },
    ] },
    { title: 'Tra cứu', items: [{ ...PRICE_LOOKUP, path: ROUTES.priceLists, permission: 'contracts.view' }, AREA_LOOKUP] },
  ],
  'quan-tri': [
    { title: 'Người dùng', icon: 'users', items: [
      { label: 'Tài khoản người dùng', path: '/quan-tri/tai-khoan', icon: 'users', permission: 'users.manage', module: 'Người dùng & phân quyền' },
      { label: 'Vai trò & phân quyền', path: '/quan-tri/vai-tro', icon: 'shield', permission: 'roles.manage', module: 'Người dùng & phân quyền' },
    ] },
    { title: 'Hệ thống', icon: 'file', items: [
      { label: 'Nhật ký hệ thống', path: '/quan-tri/nhat-ky', icon: 'activity', permission: 'audit.view', module: 'Nhật ký (Audit)' },
      { label: 'Danh mục dùng chung', path: '/quan-tri/danh-muc', icon: 'list', permission: 'catalogs.manage', module: 'Danh mục (CHUNG)' },
    ] },
  ],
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
  if (pathname === APPROVAL_CENTER.path) return APPROVAL_CENTER;
  const shared = Object.values(ACCOUNT_NAV).find((item) => item.path === pathname);
  if (shared) return shared;
  const ordered = workspace
    ? [WORKSPACE_NAV[workspace], ...Object.values(WORKSPACE_NAV)]
    : Object.values(WORKSPACE_NAV);
  for (const groups of ordered) {
    for (const group of groups) {
      const item = group.items.find((i) => i.path === pathname) ?? group.items.find(i => i.path.split('?')[0] === pathname);
      if (item) return item;
    }
  }
  return undefined;
}
