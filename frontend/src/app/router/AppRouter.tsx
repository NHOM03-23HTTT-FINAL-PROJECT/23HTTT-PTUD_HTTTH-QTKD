import { Suspense, useState } from 'react';
import { createBrowserRouter, RouterProvider, Route, Routes, Navigate } from 'react-router-dom';
import { ACCOUNT_NAV } from '@/constants/navigation';
import { ROUTES } from '@/constants/routes';
import { ForgotPasswordPage } from '@/features/auth/pages/ForgotPasswordPage';
import { LoginPage } from '@/features/auth/pages/LoginPage';
import { DashboardPage } from '@/features/dashboard/pages/DashboardPage';

import { MainLayout } from '@/layouts/MainLayout';
import { PublicOnly, RequireAuth } from './guards';
import { BusinessRoute } from './BusinessRoute';
import { lazyPage } from './lazyPage';
import { useAuth } from '@/app/providers/AuthProvider';
import { NotFoundPage } from './PlaceholderPages';

const ChangePasswordPage = lazyPage(() => import('@/features/auth/pages/ChangePasswordPage'), 'ChangePasswordPage');
const ProfilePage = lazyPage(() => import('@/features/auth/pages/ProfilePage'), 'ProfilePage');
const ForcedPasswordChangePage = lazyPage(() => import('@/features/auth/pages/ForcedPasswordChangePage'), 'ForcedPasswordChangePage');
const AreaCreatePage = lazyPage(() => import('@/features/areas/pages/AreaCreatePage'), 'AreaCreatePage');
const AreaDetailPage = lazyPage(() => import('@/features/areas/pages/AreaDetailPage'), 'AreaDetailPage');
const AreaEditPage = lazyPage(() => import('@/features/areas/pages/AreaEditPage'), 'AreaEditPage');
const ContractAreasPage = lazyPage(() => import('@/features/contracts/pages/ContractAreasPage'), 'ContractAreasPage');
const AreaLookupPage = lazyPage(() => import('@/features/areas/pages/AreaLookupPage'), 'AreaLookupPage');
const CustomerProfileRoute = lazyPage(() => import('@/features/customers/pages/CustomerProfileRoute'), 'CustomerProfileRoute');
const CustomerEditPage = lazyPage(() => import('@/features/customers/pages/CustomerEditPage'), 'CustomerEditPage');
const CustomerListPage = lazyPage(() => import('@/features/customers/pages/CustomerListPage'), 'CustomerListPage');
const CustomerReactivatePage = lazyPage(() => import('@/features/customers/pages/CustomerReactivatePage'), 'CustomerReactivatePage');
const CustomerSuspendPage = lazyPage(() => import('@/features/customers/pages/CustomerSuspendPage'), 'CustomerSuspendPage');
const ContractCustomerDetailPage = lazyPage(() => import('@/features/customers/pages/ContractCustomerDetailPage'), 'ContractCustomerDetailPage');
const ContractCustomerListPage = lazyPage(() => import('@/features/customers/pages/ContractCustomerListPage'), 'ContractCustomerListPage');
const ApprovalInboxPage = lazyPage(() => import('@/features/contracts/pages/ApprovalInboxPage'), 'ApprovalInboxPage');
const LegalReviewHistoryRedirect = lazyPage(() => import('@/features/contracts/pages/LegalReviewWorkspace'), 'LegalReviewHistoryRedirect');
const LegalReviewWorkspace = lazyPage(() => import('@/features/contracts/pages/LegalReviewWorkspace'), 'LegalReviewWorkspace');
const ContractCreatePage = lazyPage(() => import('@/features/contracts/pages/ContractCreatePage'), 'ContractCreatePage');
const ContractDetailPage = lazyPage(() => import('@/features/contracts/pages/ContractDetailPage'), 'ContractDetailPage');
const ContractExitCreatePage = lazyPage(() => import('@/features/contracts/pages/ContractExitPages'), 'ContractExitCreatePage');
const ContractExitDetailPage = lazyPage(() => import('@/features/contracts/pages/ContractExitPages'), 'ContractExitDetailPage');
const ContractExitListPage = lazyPage(() => import('@/features/contracts/pages/ContractExitPages'), 'ContractExitListPage');
const RenewalProposalFormPage = lazyPage(() => import('@/features/contracts/pages/RenewalProposalFormPage'), 'RenewalProposalFormPage');
const RenewalProposalPage = lazyPage(() => import('@/features/contracts/pages/RenewalProposalPage'), 'RenewalProposalPage');
const ContractReviewPage = lazyPage(() => import('@/features/contracts/pages/ContractReviewPage'), 'ContractReviewPage');
const CoordinationInboxPage = lazyPage(() => import('@/features/contracts/pages/LegalCoordinationPanel'), 'CoordinationInboxPage');
const ContractEditPage = lazyPage(() => import('@/features/contracts/pages/ContractEditPage'), 'ContractEditPage');
const ContractListPage = lazyPage(() => import('@/features/contracts/pages/ContractListPage'), 'ContractListPage');
const AppendixCreatePage = lazyPage(() => import('@/features/contracts/pages/AppendixCreatePage'), 'AppendixCreatePage');
const AppendixEditPage = lazyPage(() => import('@/features/contracts/pages/AppendixEditPage'), 'AppendixEditPage');
const AppendixDetailPage = lazyPage(() => import('@/features/contracts/pages/AppendixDetailPage'), 'AppendixDetailPage');
const SigningCreatePage = lazyPage(() => import('@/features/contracts/pages/SigningCreatePage'), 'SigningCreatePage');
const SigningProgressPage = lazyPage(() => import('@/features/contracts/pages/SigningProgressPage'), 'SigningProgressPage');
const SigningInboxPage = lazyPage(() => import('@/features/contracts/pages/SigningInboxPage'), 'SigningInboxPage');
const ContractProgressPage = lazyPage(() => import('@/features/contracts/pages/ContractProgressPage'), 'ContractProgressPage');
const ApprovalAssignmentPage = lazyPage(() => import('@/features/contracts/pages/ApprovalAssignmentPage'), 'ApprovalAssignmentPage');
const AuditLogPage = lazyPage(() => import('@/features/audit-logs/pages/AuditLogPage'), 'AuditLogPage');
const NotificationOpenPage = lazyPage(() => import('@/features/notifications/pages/NotificationOpenPage'), 'NotificationOpenPage');
const NotificationsPage = lazyPage(() => import('@/features/notifications/pages/NotificationsPage'), 'NotificationsPage');
const PriceListCreatePage = lazyPage(() => import('@/features/pricing/pages/PriceListCreatePage'), 'PriceListCreatePage');
const BoardResultsPage = lazyPage(() => import('@/features/dashboard/pages/BoardResultsPage'), 'BoardResultsPage');
const DepartmentListPage = lazyPage(() => import('@/features/users/pages/DepartmentListPage'), 'DepartmentListPage');
const FailedNotificationsPage = lazyPage(() => import('@/features/users/pages/FailedNotificationsPage'), 'FailedNotificationsPage');
const UserListPage = lazyPage(() => import('@/features/users/pages/UserListPage'), 'UserListPage');
const PriceListListPage = lazyPage(() => import('@/features/pricing/pages/PriceListListPage'), 'PriceListListPage');
const PriceListDetailPage = lazyPage(() => import('@/features/pricing/pages/PriceListDetailPage'), 'PriceListDetailPage');
const PaymentCancellationDetailPage = lazyPage(() => import('@/features/payments/pages/PaymentCancellationDetailPage'), 'PaymentCancellationDetailPage');
const PaymentCancellationRequestsPage = lazyPage(() => import('@/features/payments/pages/PaymentCancellationRequestsPage'), 'PaymentCancellationRequestsPage');
const OutputAreaSourcePage = lazyPage(() => import('@/features/outputs/pages/OutputAreaSourcePage'), 'OutputAreaSourcePage');
const OutputDetailPage = lazyPage(() => import('@/features/outputs/pages/OutputDetailPage'), 'OutputDetailPage');
const OutputEditPage = lazyPage(() => import('@/features/outputs/pages/OutputEditPage'), 'OutputEditPage');
const OutputEntryPage = lazyPage(() => import('@/features/outputs/pages/OutputEntryPage'), 'OutputEntryPage');
const OutputListPage = lazyPage(() => import('@/features/outputs/pages/OutputListPage'), 'OutputListPage');
const BillingDossierListPage = lazyPage(() => import('@/features/customers/pages/BillingDossierListPage'), 'BillingDossierListPage');
const BillingDossierPage = lazyPage(() => import('@/features/customers/pages/BillingDossierPage'), 'BillingDossierPage');
const OutputPeriodPage = lazyPage(() => import('@/features/outputs/pages/OutputPeriodPage'), 'OutputPeriodPage');
const OutputHistoryPage = lazyPage(() => import('@/features/outputs/pages/OutputHistoryPage'), 'OutputHistoryPage');
const OutputUnlockFormPage = lazyPage(() => import('@/features/outputs/pages/OutputUnlockFormPage'), 'OutputUnlockFormPage');
const OutputUnlockDetailPage = lazyPage(() => import('@/features/outputs/pages/OutputUnlockRequestsPage'), 'OutputUnlockDetailPage');
const OutputUnlockRequestsPage = lazyPage(() => import('@/features/outputs/pages/OutputUnlockRequestsPage'), 'OutputUnlockRequestsPage');
const OutputPeriodsPage = lazyPage(() => import('@/features/outputs/pages/OutputPeriodsPage'), 'OutputPeriodsPage');
const PaymentCreatePage = lazyPage(() => import('@/features/payments/pages/PaymentCreatePage'), 'PaymentCreatePage');
const PaymentAssignmentQueuePage = lazyPage(() => import('@/features/payments/pages/PaymentAssignmentQueuePage'), 'PaymentAssignmentQueuePage');
const PaymentLookupPage = lazyPage(() => import('@/features/payments/pages/PaymentLookupPage'), 'PaymentLookupPage');
const PaymentWorkflowPage = lazyPage(() => import('@/features/payments/pages/PaymentWorkflowPage'), 'PaymentWorkflowPage');
const PriceLookupPage = lazyPage(() => import('@/features/pricing/pages/PriceLookupPage'), 'PriceLookupPage');
const PriceLookupHistoryPage = lazyPage(() => import('@/features/pricing/pages/PriceLookupHistoryPage'), 'PriceLookupHistoryPage');
const PaymentDetailPage = lazyPage(() => import('@/features/payments/pages/PaymentDetailPage'), 'PaymentDetailPage');
const AccountingPaymentLegacyPage = lazyPage(() => import('@/features/payments/pages/AccountingPaymentsPage'), 'AccountingPaymentLegacyPage');
const AccountingPaymentsPage = lazyPage(() => import('@/features/payments/pages/AccountingPaymentsPage'), 'AccountingPaymentsPage');
const PaymentEditPage = lazyPage(() => import('@/features/payments/pages/PaymentEditPage'), 'PaymentEditPage');
const PaymentRevisionPage = lazyPage(() => import('@/features/payments/pages/PaymentRevisionPage'), 'PaymentRevisionPage');
const PaymentRevisionRequestsPage = lazyPage(() => import('@/features/payments/pages/PaymentRevisionRequestsPage'), 'PaymentRevisionRequestsPage');
const PaymentRevisionReviewPage = lazyPage(() => import('@/features/payments/pages/PaymentRevisionReviewPage'), 'PaymentRevisionReviewPage');
const PaymentReconcilePage = lazyPage(() => import('@/features/payments/pages/PaymentReconcilePage'), 'PaymentReconcilePage');
const VolumeQueuePage = lazyPage(() => import('@/features/payments/pages/VolumeQueuePage'), 'VolumeQueuePage');
const VolumeReviewPage = lazyPage(() => import('@/features/payments/pages/VolumeReviewPage'), 'VolumeReviewPage');

export function AppRouter() {
  // A data router lets customer forms block PUSH, REPLACE and browser back/forward
  // through the supported useBlocker API; the existing route tree is unchanged.
  const [router] = useState(() => createBrowserRouter([{ path: '*', element: <AppRoutes /> }]));
  return <RouterProvider router={router} />;
}

export function AppRoutes() {
  const { can } = useAuth();
  return (
      <Suspense fallback={<p role="status">Đang tải…</p>}>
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
            <Route path={ROUTES.signingInbox} element={<BusinessRoute permission="contracts.view" apiReady label="Hồ sơ chờ ký"><SigningInboxPage /></BusinessRoute>} />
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
            <Route path={ROUTES.priceLookup} element={<BusinessRoute permission="prices.view" apiReady label="Tra cứu bảng giá"><PriceLookupPage /></BusinessRoute>} />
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
            <Route path={ROUTES.outputReviewQueue} element={<BusinessRoute permission="outputs.lock" apiReady label="Kỳ chờ xem xét"><OutputPeriodsPage /></BusinessRoute>} />
            <Route path={ROUTES.contractAreas} element={<BusinessRoute permission="areas.manage" label="Gán khu vực cho hợp đồng"><ContractAreasPage /></BusinessRoute>} />
            <Route path={ROUTES.volumeQueue} element={<BusinessRoute permission="payments.confirm-volume" apiReady label="Chờ xác nhận sản lượng"><VolumeQueuePage /></BusinessRoute>} />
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
            <Route path={ACCOUNT_NAV.profile.path} element={<ProfilePage />} />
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
                  <ApprovalInboxPage key="sales" step="sales" />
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
                  <ApprovalInboxPage key="board" step="board" />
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
            <Route path={ROUTES.coordinationInbox} element={<BusinessRoute apiReady label="Phối hợp phòng ban"><CoordinationInboxPage /></BusinessRoute>} />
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
            <Route path={ROUTES.paymentLookup} element={<BusinessRoute permission="payments.view" apiReady label="Tra cứu bảng thanh toán"><PaymentLookupPage /></BusinessRoute>} />
            <Route path={ROUTES.paymentAssignments} element={<BusinessRoute permission={['payments.view', 'approvals.assign']} roles={['TP_KTOAN', 'TGD']} apiReady label="Bảng thanh toán chờ phân công"><PaymentAssignmentQueuePage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/theo-doi/:id" element={<BusinessRoute permission="payments.view" apiReady label="Tiến độ bảng thanh toán"><PaymentWorkflowPage /></BusinessRoute>} />

            <Route path={ROUTES.payments} element={<BusinessRoute permission="payments.view" apiReady label="Bảng thanh toán"><AccountingPaymentsPage /></BusinessRoute>} />
            <Route path={ROUTES.paymentCreate} element={<BusinessRoute permission="payments.create" apiReady label="Lập bảng thanh toán"><PaymentCreatePage /></BusinessRoute>} />
            <Route path={ROUTES.paymentApprovals} element={<BusinessRoute permission="approvals.approve" apiReady label="Bảng thanh toán chờ duyệt"><AccountingPaymentLegacyPage view="approval" /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code" element={<BusinessRoute permission="payments.view" apiReady label="Chi tiết bảng thanh toán"><PaymentDetailPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/doi-soat" element={<BusinessRoute permission="payments.reconcile" apiReady label="Đối soát đơn giá và số liệu"><PaymentReconcilePage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/chinh-sua" element={<BusinessRoute permission="payments.create" apiReady label="Chỉnh sửa bảng thanh toán"><PaymentEditPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/:code/yeu-cau-chinh-sua" element={<BusinessRoute permission="payments.request-revision" apiReady label="Lập yêu cầu chỉnh sửa"><PaymentRevisionPage /></BusinessRoute>} />
            <Route path={ROUTES.paymentRevisionRequests} element={<BusinessRoute permission="payments.approve-revision" apiReady label="Yêu cầu chỉnh sửa chờ duyệt"><PaymentRevisionRequestsPage /></BusinessRoute>} />
            <Route path="/bang-thanh-toan/yeu-cau-chinh-sua-cho-duyet/:code" element={<BusinessRoute permission="payments.approve-revision" apiReady label="Duyệt yêu cầu chỉnh sửa"><PaymentRevisionReviewPage /></BusinessRoute>} />
            <Route path="*" element={<NotFoundPage />} />
          </Route>
        </Route>
      </Routes>
      </Suspense>
  );
}
