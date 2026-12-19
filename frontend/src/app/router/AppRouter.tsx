import { useState } from 'react';
import { createBrowserRouter, RouterProvider, Route, Routes, Navigate, useSearchParams } from 'react-router-dom';
import { ACCOUNT_NAV, WORKSPACE_NAV } from '@/constants/navigation';
import { BOARD_ROLES } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { ChangePasswordPage } from '@/features/auth/pages/ChangePasswordPage';
import { ForcedPasswordChangePage } from '@/features/auth/pages/ForcedPasswordChangePage';
import { AreaCreatePage } from '@/features/areas/pages/AreaCreatePage';
import { AreaDetailPage } from '@/features/areas/pages/AreaDetailPage';
import { AreaEditPage } from '@/features/areas/pages/AreaEditPage';
import { AreaLookupPage } from '@/features/areas/pages/AreaLookupPage';
import { ForgotPasswordPage } from '@/features/auth/pages/ForgotPasswordPage';
import { LoginPage } from '@/features/auth/pages/LoginPage';
import { CustomerProfileRoute } from '@/features/customers/pages/CustomerProfileRoute';
import { CustomerEditPage } from '@/features/customers/pages/CustomerEditPage';
import { CustomerListPage } from '@/features/customers/pages/CustomerListPage';
import { CustomerReactivatePage } from '@/features/customers/pages/CustomerReactivatePage';
import { CustomerSuspendPage } from '@/features/customers/pages/CustomerSuspendPage';
import { ContractCustomerDetailPage } from '@/features/customers/pages/ContractCustomerDetailPage';
import { ContractCustomerListPage } from '@/features/customers/pages/ContractCustomerListPage';
import { LegalReviewHistoryRedirect, LegalReviewWorkspace } from '@/features/contracts/pages/LegalReviewWorkspace';
import { ContractCreatePage } from '@/features/contracts/pages/ContractCreatePage';
import { ContractDetailPage } from '@/features/contracts/pages/ContractDetailPage';
import { ContractExitCreatePage, ContractExitDetailPage, ContractExitListPage } from '@/features/contracts/pages/ContractExitPages';
import { RenewalProposalFormPage } from '@/features/contracts/pages/RenewalProposalFormPage';
import { RenewalProposalPage } from '@/features/contracts/pages/RenewalProposalPage';
import { ContractReviewPage } from '@/features/contracts/pages/ContractReviewPage';
import { ApprovalCenterPage } from '@/features/approval-center/ApprovalCenterPage';
import { WorkInboxPage } from '@/features/coordination/WorkInboxPage';
import { ContractEditPage } from '@/features/contracts/pages/ContractEditPage';
import { ContractListPage } from '@/features/contracts/pages/ContractListPage';
import { AppendixCreatePage } from '@/features/contracts/pages/AppendixCreatePage';
import { AppendixEditPage } from '@/features/contracts/pages/AppendixEditPage';
import { AppendixDetailPage } from '@/features/contracts/pages/AppendixDetailPage';
import { SigningCreatePage } from '@/features/contracts/pages/SigningCreatePage';
import { SigningProgressPage } from '@/features/contracts/pages/SigningProgressPage';
import { ContractProgressPage } from '@/features/contracts/pages/ContractProgressPage';
import { ApprovalAssignmentPage } from '@/features/contracts/pages/ApprovalAssignmentPage';
import { AuditLogPage } from '@/features/audit-logs/pages/AuditLogPage';
import { DashboardPage } from '@/features/dashboard/pages/DashboardPage';
import { NotificationOpenPage } from '@/features/notifications/pages/NotificationOpenPage';
import { NotificationsPage } from '@/features/notifications/pages/NotificationsPage';
import { PriceListCreatePage } from '@/features/pricing/pages/PriceListCreatePage';
import { BoardResultsPage } from '@/features/dashboard/pages/BoardResultsPage';
import { DepartmentListPage } from '@/features/users/pages/DepartmentListPage';
import { FailedNotificationsPage } from '@/features/users/pages/FailedNotificationsPage';
import { UserListPage } from '@/features/users/pages/UserListPage';
import { PriceListListPage } from '@/features/pricing/pages/PriceListListPage';
import { PriceListDetailPage } from '@/features/pricing/pages/PriceListDetailPage';
import { PaymentCancellationDetailPage } from '@/features/payments/pages/PaymentCancellationDetailPage';
import { PaymentCancellationRequestsPage } from '@/features/payments/pages/PaymentCancellationRequestsPage';
import { OutputAreaSourcePage } from '@/features/outputs/pages/OutputAreaSourcePage';
import { OutputDetailPage } from '@/features/outputs/pages/OutputDetailPage';
import { OutputEditPage } from '@/features/outputs/pages/OutputEditPage';
import { OutputEntryPage } from '@/features/outputs/pages/OutputEntryPage';
import { OutputListPage } from '@/features/outputs/pages/OutputListPage';
import { BillingDossierListPage } from '@/features/customers/pages/BillingDossierListPage';
import { BillingDossierPage } from '@/features/customers/pages/BillingDossierPage';
import { OutputPeriodPage } from '@/features/outputs/pages/OutputPeriodPage';
import { OutputHistoryPage } from '@/features/outputs/pages/OutputHistoryPage';
import { OutputUnlockFormPage } from '@/features/outputs/pages/OutputUnlockFormPage';
import { OutputUnlockDetailPage, OutputUnlockRequestsPage } from '@/features/outputs/pages/OutputUnlockRequestsPage';
import { OutputPeriodsPage } from '@/features/outputs/pages/OutputPeriodsPage';
import { PaymentCreatePage } from '@/features/payments/pages/PaymentCreatePage';
import { PaymentAssignmentQueuePage } from '@/features/payments/pages/PaymentAssignmentQueuePage';
import { PaymentLookupPage } from '@/features/payments/pages/PaymentLookupPage';
import { PaymentWorkflowPage } from '@/features/payments/pages/PaymentWorkflowPage';
import { PriceLookupPage } from '@/features/pricing/pages/PriceLookupPage';
import { PriceLookupHistoryPage } from '@/features/pricing/pages/PriceLookupHistoryPage';

import { PaymentDetailPage } from '@/features/payments/pages/PaymentDetailPage';
import { AccountingPaymentLegacyPage, AccountingPaymentsPage } from '@/features/payments/pages/AccountingPaymentsPage';
import { PaymentEditPage } from '@/features/payments/pages/PaymentEditPage';
import { PaymentRevisionPage } from '@/features/payments/pages/PaymentRevisionPage';
import { PaymentRevisionRequestsPage } from '@/features/payments/pages/PaymentRevisionRequestsPage';
import { PaymentRevisionReviewPage } from '@/features/payments/pages/PaymentRevisionReviewPage';
import { PaymentReconcilePage } from '@/features/payments/pages/PaymentReconcilePage';
import { VolumeReviewPage } from '@/features/payments/pages/VolumeReviewPage';
import { MainLayout } from '@/layouts/MainLayout';
import { PublicOnly, RequireAuth } from './guards';
import { BusinessRoute } from './BusinessRoute';
import { useAuth } from '@/app/providers/AuthProvider';
import { NavPlaceholderPage, NotFoundPage } from './PlaceholderPages';

/** Đường dẫn trong menu đã có màn hình thật, không dùng trang giữ chỗ. */
const IMPLEMENTED_PATHS = new Set<string>([
  ROUTES.contractExits,
  ROUTES.coordinationInbox,
  ROUTES.approvalCenter,
  ROUTES.auditLogs,
  ROUTES.changePassword,
  ROUTES.customers,
  ROUTES.areas,
  ROUTES.areaCreate,
  ROUTES.areaLookup,
  ROUTES.areaHierarchy,
  ROUTES.areaChangeParent,
  ROUTES.areaAssignStaff,
  ROUTES.priceLists,
  ROUTES.priceLookup,
  ROUTES.paymentLookup,
  ROUTES.paymentAssignments,
  ROUTES.paymentCancellations,
  ROUTES.paymentCancellationRequests,
  ROUTES.priceListCreate,
  ROUTES.contractCustomers,
  ROUTES.contractCreate,
  ROUTES.contracts,
  ROUTES.contractRevision,
  ROUTES.approvalSales,
  ROUTES.approvalLegal,
  ROUTES.approvalLegalDone,
  ROUTES.approvalBoard,
  ROUTES.users,
  ROUTES.signingInbox,
  ROUTES.approvalTracking,
  ROUTES.approvalAssignments,
  ROUTES.payments,
  ROUTES.paymentCreate,
  ROUTES.paymentApprovals,
  ROUTES.billingDossiers,
  ROUTES.volumeQueue,
]);

/**
 * Mọi đường dẫn có trong menu chưa có màn hình thật, đăng ký tĩnh để ưu tiên hơn route hồ sơ `/hop-dong/:code`.
 */
const NAV_PATHS = [
  ...new Set([
    ...Object.values(WORKSPACE_NAV).flatMap((groups) => groups.flatMap((g) => g.items.map((i) => i.path))),
    ...Object.values(ACCOUNT_NAV).map((i) => i.path),
  ]),
].filter((path) => !IMPLEMENTED_PATHS.has(path));

function PaymentRevisionRedirect() {
  const [params] = useSearchParams();
  const code = params.get('code')?.trim();
  return <Navigate to={code ? ROUTES.paymentRevision(code) : ROUTES.payments} replace />;
}

function BoardApprovalQueueRoute() {
  const { user } = useAuth();
  const [params] = useSearchParams();
  if (user && BOARD_ROLES.includes(user.primaryRole.code) && params.get('state') === 'reviewing') {
    return <Navigate replace to={`${ROUTES.approvalCenter}?nhom=ho-so&state=reviewing&loai=hop-dong-phu-luc`} />;
  }
  return <WorkInboxPage key="board" scope="phe-duyet" title="Hồ sơ chờ phê duyệt" />;
}

export function AppRouter() {
  // A data router lets customer forms block PUSH, REPLACE and browser back/forward
  // through the supported useBlocker API; the existing route tree is unchanged.
  const [router] = useState(() => createBrowserRouter([{ path: '*', element: <AppRoutes /> }]));
  return <RouterProvider router={router} />;
}

export function AppRoutes() {
  const { can } = useAuth();
  return (
      <Routes>
        <Route element={<PublicOnly />}>
          <Route path={ROUTES.login} element={<LoginPage />} />
          <Route path={ROUTES.forgotPassword} element={<ForgotPasswordPage />} />
        </Route>

        <Route element={<RequireAuth />}>
          <Route path={ROUTES.forcedPasswordChange} element={<ForcedPasswordChangePage />} />
          <Route element={<MainLayout />}>
            <Route path={ROUTES.contractExits} element={<ContractExitListPage />} />
            <Route path="/hop-dong/huy-ngang-cham-dut/:code" element={<ContractExitDetailPage />} />
            <Route path="/hop-dong/huy-ngang-cham-dut/:code/gui-ky" element={<BusinessRoute permission="contracts.create" apiReady label="Gửi ký văn bản hủy ngang/chấm dứt"><SigningCreatePage kind="exit" /></BusinessRoute>} />
            <Route path="/hop-dong/huy-ngang-cham-dut/:code/ky-ket" element={<BusinessRoute permission="contracts.view" apiReady label="Theo dõi ký văn bản hủy ngang/chấm dứt"><SigningProgressPage kind="exit" /></BusinessRoute>} />
            <Route path="/hop-dong/:code/lap-ho-so-huy-ngang" element={<BusinessRoute permission="contracts.create" apiReady label="Lập hồ sơ hủy ngang"><ContractExitCreatePage kind="cancellation" /></BusinessRoute>} />
            <Route path="/hop-dong/:code/lap-ho-so-cham-dut" element={<BusinessRoute permission="contracts.create" apiReady label="Lập hồ sơ chấm dứt"><ContractExitCreatePage kind="termination" /></BusinessRoute>} />
            <Route path={ROUTES.signingInbox} element={<BusinessRoute permission="contracts.view" apiReady label="Hồ sơ chờ ký"><WorkInboxPage key="signing" scope="cho-ky" title="Hồ sơ chờ ký" /></BusinessRoute>} />
            <Route path="/hop-dong/:parentCode/phu-luc/tao-moi" element={<BusinessRoute permission="contracts.create" apiReady label="Tạo phụ lục"><AppendixCreatePage /></BusinessRoute>} />
            <Route path="/phu-luc/:code" element={<BusinessRoute permission="contracts.view" apiReady label="Chi tiết phụ lục"><AppendixDetailPage /></BusinessRoute>} />
            <Route path="/phu-luc/:code/chinh-sua" element={<BusinessRoute permission="contracts.create" apiReady label="Chỉnh sửa phụ lục"><AppendixEditPage /></BusinessRoute>} />
            <Route path="/phu-luc/:code/gui-ky" element={<BusinessRoute permission="contracts.create" apiReady label="Gửi ký phụ lục"><SigningCreatePage kind="appendix" /></BusinessRoute>} />
            <Route path="/hop-dong/:code/gui-ky" element={<BusinessRoute permission="contracts.create" apiReady label="Gửi ký hợp đồng"><SigningCreatePage /></BusinessRoute>} />
            <Route path="/phu-luc/:code/ky-ket" element={<BusinessRoute permission="contracts.view" apiReady label="Theo dõi ký phụ lục"><SigningProgressPage kind="appendix" /></BusinessRoute>} />
            <Route path="/hop-dong/:code/de-xuat-gia-han" element={<BusinessRoute permission="contracts.create" apiReady label="Đề xuất gia hạn"><RenewalProposalFormPage /></BusinessRoute>} />
            <Route path="/de-xuat-gia-han/:code" element={<BusinessRoute permission="contracts.view" apiReady label="Đề xuất gia hạn"><RenewalProposalPage /></BusinessRoute>} />
            <Route path="/de-xuat-gia-han/:proposalCode/sua" element={<BusinessRoute permission="contracts.create" apiReady label="Sửa đề xuất gia hạn"><RenewalProposalFormPage /></BusinessRoute>} />
            <Route path="/hop-dong/:code/ky-ket" element={<BusinessRoute permission="contracts.view" apiReady label="Theo dõi ký hợp đồng"><SigningProgressPage /></BusinessRoute>} />
            <Route path={ROUTES.priceLookup} element={<BusinessRoute permission="prices.view" apiReady label="Bảng giá"><PriceLookupPage /></BusinessRoute>} />
            <Route path="/bang-gia/:code/lich-su" element={<BusinessRoute permission="prices.view" apiReady label="Lịch sử bảng giá"><PriceLookupHistoryPage /></BusinessRoute>} />

            <Route path={ROUTES.priceLists} element={<BusinessRoute permission={can('contracts.view') ? 'contracts.view' : 'prices.view'} apiReady label="Danh sách bảng giá"><PriceListListPage /></BusinessRoute>} />
            <Route path={ROUTES.contractCustomers} element={<BusinessRoute permission="contracts.view" apiReady label="Tra cứu khách hàng"><ContractCustomerListPage /></BusinessRoute>} />
            <Route path="/phap-che/khach-hang/:code" element={<BusinessRoute permission="contracts.view" apiReady label="Hợp đồng của khách hàng"><ContractCustomerDetailPage /></BusinessRoute>} />
            <Route path={ROUTES.priceListCreate} element={<BusinessRoute permission="contracts.create" apiReady label="Lập bảng giá"><PriceListCreatePage /></BusinessRoute>} />
            <Route path={ROUTES.paymentCancellations} element={<BusinessRoute permission="payments.cancel" apiReady label="Đề nghị hủy bảng thanh toán"><AccountingPaymentLegacyPage view="cancel" /></BusinessRoute>} />
            <Route path={ROUTES.paymentCancellationRequests} element={<BusinessRoute permission="payments.cancel-approve" apiReady label="Đề nghị hủy chờ duyệt"><PaymentCancellationRequestsPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/huy/:id" element={<BusinessRoute permission={can('payments.cancel') ? 'payments.cancel' : 'payments.cancel-approve'} apiReady label="Bảng thanh toán"><PaymentCancellationDetailPage /></BusinessRoute>} />
            <Route path="/bang-gia/:code" element={<BusinessRoute permission={can('contracts.view') ? 'contracts.view' : 'prices.view'} apiReady label="Chi tiết bảng giá"><PriceListDetailPage /></BusinessRoute>} />
            <Route path={ROUTES.outputs} element={<BusinessRoute permission="outputs.view" apiReady label="Tra cứu sản lượng"><OutputListPage /></BusinessRoute>} />
            <Route path={ROUTES.outputCreate} element={<BusinessRoute permission="outputs.create" apiReady label="Ghi nhận sản lượng"><OutputEntryPage /></BusinessRoute>} />
            <Route path={ROUTES.outputSources} element={<BusinessRoute permission="outputs.create" apiReady label="Tiếp nhận dữ liệu khu vực"><OutputAreaSourcePage /></BusinessRoute>} />
            <Route path={ROUTES.billingDossiers} element={<BusinessRoute permission="customers.billing-dossier" apiReady label="Khách hàng tạm ngưng"><BillingDossierListPage /></BusinessRoute>} />
            <Route path="/ke-toan/khach-hang/:code/ho-so-tinh-phi" element={<BusinessRoute permission="customers.billing-dossier" apiReady label="Hồ sơ tính phí"><BillingDossierPage /></BusinessRoute>} />
            <Route path={ROUTES.outputPeriods} element={<BusinessRoute permission="outputs.view" apiReady label="Kỳ sản lượng"><OutputPeriodsPage /></BusinessRoute>} />
            <Route path={ROUTES.outputReviewQueue} element={<BusinessRoute permission="outputs.lock" apiReady label="Rà soát kỳ sản lượng"><WorkInboxPage key="period-review" scope="ra-soat-ky" title="Rà soát kỳ sản lượng" /></BusinessRoute>} />
            <Route path={ROUTES.volumeQueue} element={<BusinessRoute permission="payments.confirm-volume" apiReady label="Xác nhận sản lượng"><WorkInboxPage key="volume" scope="xac-nhan-san-luong" title="Xác nhận sản lượng" /></BusinessRoute>} />
            <Route path="/san-luong/cho-xac-nhan/:code" element={<BusinessRoute permission="payments.confirm-volume" apiReady label="Xác nhận sản lượng"><VolumeReviewPage /></BusinessRoute>} />
            <Route path={ROUTES.outputUnlocks} element={<BusinessRoute permission="outputs.view" apiReady label="Đề nghị mở khóa"><OutputUnlockRequestsPage /></BusinessRoute>} />
            <Route path="/san-luong/de-nghi-mo-khoa/:id" element={<BusinessRoute permission="outputs.view" apiReady label="Chi tiết đề nghị"><OutputUnlockDetailPage /></BusinessRoute>} />
            <Route path="/san-luong/ky/:id/de-nghi-mo-khoa" element={<BusinessRoute permission="outputs.lock" apiReady label="Lập đề nghị mở khóa"><OutputUnlockFormPage /></BusinessRoute>} />
            <Route path="/san-luong/ky/:id/lich-su" element={<BusinessRoute permission="outputs.view" apiReady label="Lịch sử sản lượng"><OutputHistoryPage /></BusinessRoute>} />
            <Route path="/san-luong/ky/:id" element={<BusinessRoute permission="outputs.view" apiReady label="Chi tiết kỳ sản lượng"><OutputPeriodPage /></BusinessRoute>} />
            <Route path="/san-luong/:id" element={<BusinessRoute permission="outputs.view" apiReady label="Chi tiết sản lượng"><OutputDetailPage /></BusinessRoute>} />
            <Route path="/san-luong/:id/dieu-chinh" element={<BusinessRoute permission="outputs.adjust" apiReady label="Điều chỉnh sản lượng"><OutputEditPage /></BusinessRoute>} />
            <Route path={ROUTES.dashboard} element={<DashboardPage />} />
            <Route path={ROUTES.changePassword} element={<ChangePasswordPage />} />
            {/* UC-CHUNG-05: mọi người dùng nội bộ đã đăng nhập; BE chỉ trả thông báo của chính họ. */}
            <Route path={ROUTES.notifications} element={<NotificationsPage />} />
            {/* A4: link trong email mở đúng một thông báo. */}
            <Route path="/thong-bao/:id" element={<NotificationOpenPage />} />
            <Route
              path={ROUTES.customers}
              element={
                <BusinessRoute permission="customers.view" label="Danh sách khách hàng" apiReady>
                  <CustomerListPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/khach-hang/tao-moi"
              element={<Navigate to={ROUTES.customerCreate} replace />}
            />
            <Route
              path="/khach-hang/:code"
              element={
                <CustomerProfileRoute />
              }
            />
            <Route
              path="/khach-hang/:code/chinh-sua"
              element={
                <BusinessRoute permission="customers.view" label="Chỉnh sửa khách hàng" apiReady>
                  <CustomerEditPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/khach-hang/:code/tam-ngung"
              element={
                <BusinessRoute permission="customers.view" label="Tạm ngưng khách hàng" apiReady>
                  <CustomerSuspendPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/khach-hang/:code/kich-hoat-lai"
              element={
                <BusinessRoute permission="customers.view" label="Kích hoạt lại khách hàng" apiReady>
                  <CustomerReactivatePage />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.areas}
              element={<Navigate to={ROUTES.areaLookup} replace />}
            />
            <Route
              path={ROUTES.areaLookup}
              element={
                <BusinessRoute permission="areas.view" label="Tra cứu khu vực">
                  <AreaLookupPage key="lookup" variant="lookup" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.areaHierarchy}
              element={
                <BusinessRoute permission="areas.view" label="Sơ đồ phân cấp">
                  <AreaLookupPage key="hierarchy" variant="hierarchy" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.areaChangeParent}
              element={
                <BusinessRoute permission="areas.manage" label="Đổi khu vực cha">
                  <AreaLookupPage key="change-parent" variant="change-parent" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.areaAssignStaff}
              element={
                <BusinessRoute permission="areas.manage" label="Phân công nhân sự khu vực">
                  <AreaLookupPage key="assign-staff" variant="assign-staff" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.areaCreate}
              element={
                <BusinessRoute permission="areas.create" label="Tạo khu vực">
                  <AreaCreatePage />
                </BusinessRoute>
              }
            />
            <Route
              path="/khu-vuc/:code"
              element={
                <BusinessRoute permission="areas.view" label="Chi tiết khu vực">
                  <AreaDetailPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/khu-vuc/:code/chinh-sua"
              element={
                <BusinessRoute permission="areas.update" label="Chỉnh sửa khu vực">
                  <AreaEditPage />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.contractCreate}
              element={
                <BusinessRoute permission="contracts.create" label="Tạo hợp đồng" apiReady>
                  <ContractCreatePage />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.contracts}
              element={
                <BusinessRoute permission="contracts.view" label="Danh sách hợp đồng" apiReady>
                  <ContractListPage key="all" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.contractRevision}
              element={
                <BusinessRoute permission="contracts.create" label="Hợp đồng cần chỉnh sửa" apiReady>
                  <ContractListPage key="revision" variant="revision" />
                </BusinessRoute>
              }
            />
            <Route
              path="/hop-dong/:code"
              element={
                <BusinessRoute permission="contracts.view" label="Hồ sơ hợp đồng" apiReady>
                  <ContractDetailPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/hop-dong/:code/chinh-sua"
              element={
                <BusinessRoute permission="contracts.create" label="Chỉnh sửa hợp đồng" apiReady>
                  <ContractEditPage />
                </BusinessRoute>
              }
            />
            <Route
              path="/hop-dong/:code/tien-do"
              element={
                <BusinessRoute permission="contracts.view" label="Tiến độ và lịch sử phê duyệt" apiReady>
                  <ContractProgressPage />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalSales}
              element={
                <BusinessRoute apiReady permission="approvals.approve" label="Hồ sơ chờ tôi duyệt">
                  <WorkInboxPage key="sales" scope="duyet-kinh-doanh" title="Hồ sơ chờ duyệt" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalLegal}
              element={
                <BusinessRoute apiReady permission="approvals.review-legal" label="Chờ rà soát pháp lý">
                  <LegalReviewWorkspace />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalLegalDone}
              element={
                <BusinessRoute apiReady permission="approvals.review-legal" label="Đã rà soát">
                  <LegalReviewHistoryRedirect />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalBoardDone}
              element={
                <BusinessRoute apiReady permission="approvals.approve" label="Đã phê duyệt">
                  <BoardResultsPage />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalBoard}
              element={
                <BusinessRoute apiReady permission="approvals.approve" label="Hồ sơ chờ phê duyệt">
                  <BoardApprovalQueueRoute />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalTracking}
              element={
                <BusinessRoute permission="approvals.track" label="Theo dõi tiến độ" apiReady>
                  <ContractListPage key="tracking" variant="tracking" />
                </BusinessRoute>
              }
            />
            <Route
              path={ROUTES.approvalAssignments}
              element={
                <BusinessRoute apiReady permission="approvals.assign" label="Phân công người duyệt">
                  <ApprovalAssignmentPage />
                </BusinessRoute>
              }
            />
            <Route path="/phe-duyet/ho-so/:id" element={<ContractReviewPage />} />
            <Route path={ROUTES.coordinationInbox} element={<BusinessRoute apiReady label="Yêu cầu phối hợp"><WorkInboxPage /></BusinessRoute>} />
            <Route path={ROUTES.approvalCenter} element={<BusinessRoute permission="approvals.approve" roles={BOARD_ROLES} apiReady label="Trung tâm phê duyệt"><ApprovalCenterPage /></BusinessRoute>} />
            <Route path={ROUTES.users} element={<BusinessRoute apiReady permission="users.manage" label="Tài khoản người dùng"><UserListPage /></BusinessRoute>} />
            <Route path={ROUTES.departments} element={<BusinessRoute apiReady permission="users.manage" label="Phòng ban"><DepartmentListPage /></BusinessRoute>} />
            <Route path={ROUTES.failedNotifications} element={<BusinessRoute apiReady permission="users.manage" label="Thông báo gửi lỗi"><FailedNotificationsPage /></BusinessRoute>} />
            <Route path={ROUTES.activityDashboard} element={<Navigate to={ROUTES.dashboard} replace />} />
            <Route
              path={ROUTES.auditLogs}
              element={
                <BusinessRoute apiReady permission="audit.view" label="Nhật ký hệ thống">
                  <AuditLogPage />
                </BusinessRoute>
              }
            />
            <Route path={ROUTES.paymentLookup} element={<BusinessRoute permission="payments.view" apiReady label="Bảng thanh toán"><PaymentLookupPage /></BusinessRoute>} />
            <Route path={ROUTES.paymentAssignments} element={<BusinessRoute permission={['payments.view', 'approvals.assign']} roles={['TP_KTOAN', 'TGD']} apiReady label="Bảng thanh toán chờ phân công"><PaymentAssignmentQueuePage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/theo-doi/:id" element={<BusinessRoute permission="payments.view" apiReady label="Tiến độ bảng thanh toán"><PaymentWorkflowPage /></BusinessRoute>} />

            <Route path={ROUTES.payments} element={<BusinessRoute permission="payments.view" apiReady label="Bảng thanh toán"><AccountingPaymentsPage /></BusinessRoute>} />
            <Route path={ROUTES.paymentCreate} element={<BusinessRoute permission="payments.create" apiReady label="Lập bảng thanh toán"><PaymentCreatePage /></BusinessRoute>} />
            <Route path={ROUTES.paymentApprovals} element={<BusinessRoute permission="approvals.approve" apiReady label="Bảng thanh toán chờ duyệt"><AccountingPaymentLegacyPage view="approval" /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code" element={<BusinessRoute permission="payments.view" apiReady label="Chi tiết bảng thanh toán"><PaymentDetailPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/doi-soat" element={<BusinessRoute permission="payments.reconcile" apiReady label="Đối soát đơn giá và số liệu"><PaymentReconcilePage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/chinh-sua" element={<BusinessRoute permission="payments.create" apiReady label="Chỉnh sửa bảng thanh toán"><PaymentEditPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/yeu-cau-chinh-sua" element={<BusinessRoute permission="payments.request-revision" apiReady label="Lập yêu cầu chỉnh sửa"><PaymentRevisionPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/yeu-cau-chinh-sua" element={<PaymentRevisionRedirect />} />
            <Route path={ROUTES.paymentRevisionRequests} element={<BusinessRoute permission="payments.approve-revision" apiReady label="Yêu cầu chỉnh sửa chờ duyệt"><PaymentRevisionRequestsPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/yeu-cau-chinh-sua-cho-duyet/:code" element={<BusinessRoute permission="payments.approve-revision" apiReady label="Duyệt yêu cầu chỉnh sửa"><PaymentRevisionReviewPage /></BusinessRoute>} />
            {NAV_PATHS.map((path) => (
              <Route key={path} path={path} element={<NavPlaceholderPage />} />
            ))}
            <Route path="*" element={<NotFoundPage />} />
          </Route>
        </Route>
      </Routes>
  );
}
