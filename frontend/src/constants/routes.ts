export type SigningKind = 'contract' | 'appendix' | 'exit';
export const PAYMENT_ASSIGNMENT_QUERY = 'phan-cong';
const signingBase = (kind: SigningKind) => kind === 'appendix' ? '/phu-luc' : kind === 'exit' ? '/hop-dong/huy-ngang-cham-dut' : '/hop-dong';

export const ROUTES = {
  login: '/dang-nhap',
  forgotPassword: '/quen-mat-khau',
  dashboard: '/',
  changePassword: '/doi-mat-khau',
  forcedPasswordChange: '/doi-mat-khau-lan-dau',
  customers: '/khach-hang',
  customerCreate: '/khach-hang?tao=1',
  customerDetail: (code: string) => `/khach-hang/${code}`,
  customerEdit: (code: string) => `/khach-hang/${code}/chinh-sua`,
  customerSuspend: (code: string) => `/khach-hang/${code}/tam-ngung`,
  customerReactivate: (code: string) => `/khach-hang/${code}/kich-hoat-lai`,
  contractCustomers: '/phap-che/khach-hang',
  contractCustomerDetail: (code: string) => `/phap-che/khach-hang/${encodeURIComponent(code)}`,
  areas: '/khu-vuc',
  areaCreate: '/khu-vuc/tao-moi',
  areaHierarchy: '/khu-vuc/so-do',
  areaLookup: '/khu-vuc/tra-cuu',
  areaChangeParent: '/khu-vuc/doi-khu-vuc-cha',
  areaAssignStaff: '/khu-vuc/phan-cong-nhan-su',
  areaDetail: (code: string) => `/khu-vuc/${code}`,
  areaEdit: (code: string) => `/khu-vuc/${code}/chinh-sua`,
  contracts: '/hop-dong',
  contractCreate: '/hop-dong/tao-moi',
  contractRevision: '/hop-dong/can-chinh-sua',
  contractDetail: (code: string) => `/hop-dong/${code}`,
  renewalCreate: (contractCode: string) => `/hop-dong/${encodeURIComponent(contractCode)}/de-xuat-gia-han`,
  renewalDetail: (code: string) => `/de-xuat-gia-han/${encodeURIComponent(code)}`,
  renewalEdit: (code: string) => `/de-xuat-gia-han/${encodeURIComponent(code)}/sua`,
  contractEdit: (code: string) => `/hop-dong/${code}/chinh-sua`,
  contractProgress: (code: string) => `/hop-dong/${code}/tien-do`,
  appendixCreate: (parentCode: string) => `/hop-dong/${encodeURIComponent(parentCode)}/phu-luc/tao-moi`,
  appendixDetail: (code: string) => `/phu-luc/${encodeURIComponent(code)}`,
  appendixEdit: (code: string) => `/phu-luc/${encodeURIComponent(code)}/chinh-sua`,
  signing: (code: string, kind: SigningKind = 'contract') => `${signingBase(kind)}/${encodeURIComponent(code)}/gui-ky`,
  signingProgress: (code: string, kind: SigningKind = 'contract') => `${signingBase(kind)}/${encodeURIComponent(code)}/ky-ket`,
  approvalSales: '/phe-duyet/cho-duyet',
  approvalLegal: '/phe-duyet/cho-ra-soat',
  approvalLegalDone: '/phe-duyet/da-ra-soat',
  approvalBoard: '/phe-duyet/cho-phe-duyet',
  signingInbox: '/hop-dong/cho-ky',
  contractExits: '/hop-dong/huy-ngang-cham-dut',
  contractExit: (code: string) => `/hop-dong/huy-ngang-cham-dut/${encodeURIComponent(code)}`,
  contractExitCreate: (code: string, kind: 'cancellation' | 'termination') =>
    `/hop-dong/${encodeURIComponent(code)}/${kind === 'cancellation' ? 'lap-ho-so-huy-ngang' : 'lap-ho-so-cham-dut'}`,
  approvalBoardDone: '/phe-duyet/da-phe-duyet',
  users: '/quan-tri/tai-khoan',
  departments: '/quan-tri/phong-ban',
  failedNotifications: '/quan-tri/thong-bao-loi',
  approvalTracking: '/phe-duyet/tien-do',
  approvalAssignments: '/phe-duyet/phan-cong',
  approvalAssignment: (documentId?: string | null): string => documentId
    ? `${ROUTES.approvalAssignments}?${new URLSearchParams({ 'ho-so': documentId })}`
    : ROUTES.approvalAssignments,
  coordinationInbox: '/phe-duyet/phoi-hop',
  approvalCenter: '/phe-duyet/trung-tam',
  priceLists: '/bang-gia',
  priceLookup: '/bang-gia/tra-cuu',
  priceListHistory: (code: string) => `/bang-gia/${encodeURIComponent(code)}/lich-su`,
  priceListCreate: '/bang-gia/lap-moi',
  priceListDetail: (code: string) => `/bang-gia/${encodeURIComponent(code)}`,
  paymentCancellations: '/bang-thanh-toan/huy',
  paymentCancellationRequests: '/bang-thanh-toan/de-nghi-huy',
  paymentCancellationDetail: (id: string) => `/bang-thanh-toan/huy/${encodeURIComponent(id)}`,
  outputs: '/san-luong',
  outputCreate: '/san-luong/ghi-nhan',
  outputSources: '/san-luong/tiep-nhan',
  outputPeriods: '/san-luong/ky',
  outputUnlocks: '/san-luong/de-nghi-mo-khoa',
  outputUnlock: (id: string) => `/san-luong/de-nghi-mo-khoa/${id}`,
  outputUnlockForm: (id: string) => `/san-luong/ky/${id}/de-nghi-mo-khoa`,
  outputHistory: (period: string, line?: string, version?: string) => {
    const query = new URLSearchParams();
    if (line) query.set('line', line);
    if (version) query.set('version', version);
    return `/san-luong/ky/${period}/lich-su${query.size ? `?${query}` : ''}`;
  },
  outputReviewQueue: '/san-luong/ky/cho-xem-xet',
  volumeQueue: '/san-luong/cho-xac-nhan',
  volumeReview: (code: string) => `/san-luong/cho-xac-nhan/${encodeURIComponent(code)}`,
  outputPeriod: (id: string) => `/san-luong/ky/${id}`,
  outputDetail: (id: string) => `/san-luong/${id}`,
  outputEdit: (id: string) => `/san-luong/${id}/dieu-chinh`,
  payments: '/bang-thanh-toan',
  paymentLookup: '/bang-thanh-toan/tra-cuu',
  paymentAssignments: '/bang-thanh-toan/phan-cong',
  paymentWorkflow: (id: string, target?: 'record' | 'reconcile') =>
    `/bang-thanh-toan/theo-doi/${encodeURIComponent(id)}${target ? `?mo=${target}` : ''}`,
  paymentCreate: '/bang-thanh-toan/lap-moi',
  paymentApprovals: '/bang-thanh-toan/cho-duyet',
  paymentDetail: (code: string, assign = false) =>
    `/bang-thanh-toan/${encodeURIComponent(code)}${assign ? `?${PAYMENT_ASSIGNMENT_QUERY}=1` : ''}`,
  paymentReconcile: (code: string) => `/bang-thanh-toan/${encodeURIComponent(code)}/doi-soat`,
  paymentEdit: (code: string) => `/bang-thanh-toan/${encodeURIComponent(code)}/chinh-sua`,
  paymentRevision: (code: string) => `/bang-thanh-toan/${encodeURIComponent(code)}/yeu-cau-chinh-sua`,
  paymentRevisionRequests: '/bang-thanh-toan/yeu-cau-chinh-sua-cho-duyet',
  paymentRevisionReview: (code: string) => `/bang-thanh-toan/yeu-cau-chinh-sua-cho-duyet/${encodeURIComponent(code)}`,
  billingDossiers: '/ke-toan/khach-hang',
  billingDossier: (code: string) => `/ke-toan/khach-hang/${encodeURIComponent(code)}/ho-so-tinh-phi`,
  notifications: '/thong-bao',
  notificationOpen: (id: string) => `/thong-bao/${encodeURIComponent(id)}`,
  auditLogs: '/quan-tri/nhat-ky',
  activityDashboard: '/quan-tri/dashboard-hoat-dong',
} as const;

/** Tham số giữ đường dẫn người dùng định mở trước khi bị chuyển sang trang đăng nhập (A3). */
export const REDIRECT_PARAM = 'redirect';

const CONTRACT_EXIT_CODE = /^(?:HS-[a-f0-9]{32}|(?:HN|CD)-\d{4}-\d{6})$/i;
export const isContractExitCode = (code: string) => CONTRACT_EXIT_CODE.test(code);

/** Loại hồ sơ mở được bằng đường dẫn trực tiếp (ví dụ link trong email thông báo). */
const RECORD_ROUTES = [
  { prefix: '/hop-dong/huy-ngang-cham-dut/', name: 'Hồ sơ hủy ngang / chấm dứt', pattern: CONTRACT_EXIT_CODE },
  { prefix: '/hop-dong/', name: 'Hợp đồng', pattern: /^HD-(?:\d{4}-)?\d{3,}$/ },
  { prefix: '/bang-thanh-toan/', name: 'Bảng thanh toán', pattern: /^BTT-\d{4}-\d{3,}$/ },
] as const;

export type RecordTarget = { name: string; code: string };

/** Nhận diện hồ sơ trong đường dẫn, ví dụ "/hop-dong/HD-2026-013?src=email". */
export function describeRecord(path: string): RecordTarget | null {
  const pathname = path.split(/[?#]/)[0];
  for (const route of RECORD_ROUTES) {
    if (!pathname.startsWith(route.prefix)) continue;
    const code = decodeURIComponent(pathname.slice(route.prefix.length));
    if (route.pattern.test(code)) return { name: route.name, code };
  }
  return null;
}

/** Chỉ chấp nhận đường dẫn nội bộ để tránh chuyển hướng ra ngoài hệ thống. */
export function safeRedirect(target: string | null): string | null {
  if (!target || !target.startsWith('/') || target.startsWith('//')) return null;
  return target;
}
