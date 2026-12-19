import type { CurrentUser } from '@/app/providers/AuthProvider';
import { BOARD_ROLES, LEGAL_ROLES } from '@/constants/roles';
import { isContractExitCode, ROUTES } from '@/constants/routes';
import { approvalApi, approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { documentRequest } from '@/features/contracts/api/documentApi';
import { customersApi } from '@/features/customers/api/customersApi';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import { paymentsApi } from '@/features/payments/api/paymentsApi';
import { ApiError as ContractApiError } from '@/features/contracts/api/contractHttp';
import { ApiError } from '@/lib/http/client';
import type { ApprovalStepKey } from '@/features/contracts/types/contract';
import type { NotificationItem, NotificationKind, NotificationRecordType } from '../types/notification';

export const KIND_LABELS: Record<NotificationKind, string> = {
  General: 'Thông báo chung',
  SigningAssigned: 'Được giao ký',
  SigningReady: 'Hồ sơ sẵn sàng ký',
  SigningDeclined: 'Khách hàng từ chối ký',
  SigningInvited: 'Đã gửi khách hàng ký',
  SigningCompleted: 'Khách hàng đã ký',
  PriceListOfficial: 'Bảng giá chính thức',
  ReviewAssigned: 'Được phân công',
  ReviewAssignmentRequired: 'Hồ sơ chờ phân công',
  AssignmentRevoked: 'Thay đổi phân công',
  ReviewRequired: 'Hồ sơ cần xử lý',
  ApprovalResult: 'Kết quả duyệt',
  RevisionRequested: 'Yêu cầu chỉnh sửa',
  CoordinationRequested: 'Yêu cầu phối hợp phòng ban',
  CoordinationReplied: 'Phản hồi phối hợp phòng ban',
  CancellationRequest: 'Đề nghị hủy hồ sơ',
  ContractExit: 'Xử lý hủy ngang hoặc chấm dứt',
  AreaStatusChanged: 'Khu vực thay đổi trạng thái',
  ContractAreaRequired: 'Cần gán khu vực',
  ContractAreaAssigned: 'Đã gán khu vực',
  VolumeReconciliation: 'Xác nhận sản lượng',
  PaymentRevision: 'Yêu cầu chỉnh sửa bảng thanh toán',
};

export const RECORD_LABELS: Record<NotificationRecordType, string> = {
  Contract: 'Hợp đồng',
  PaymentStatement: 'Bảng thanh toán',
  Customer: 'Khách hàng',
  Area: 'Khu vực',
  PriceList: 'Bảng giá',
  VolumePeriod: 'Kỳ sản lượng',
  UserAccount: 'Tài khoản',
};

/** Bước duyệt hợp đồng của vai trò người dùng; BE vẫn kiểm tra assignee và phạm vi khi đọc hồ sơ. */
function approvalStep(user: CurrentUser): ApprovalStepKey | null {
  const role = user.primaryRole.code;
  if (role === 'TP_KD') return 'sales';
  if (LEGAL_ROLES.includes(role)) return 'legal';
  if (BOARD_ROLES.includes(role)) return 'board';
  return null;
}

/**
 * Màn hình mở khi chọn thông báo (UC-CHUNG-05 bước 6–7).
 * - `verify` kiểm tra quyền và hồ sơ còn tồn tại trước khi chuyển màn (E1/E2); ném ApiError 403/404.
 * - null: không có màn xử lý phù hợp (A5 hoặc hồ sơ chưa có màn API) → ở lại danh sách và hiện toàn văn.
 * Màn đích tự quyết định thao tác theo trạng thái mới nhất, nên bước đã kết thúc chỉ còn chế độ xem (E3).
 */
export function notificationTarget(
  item: NotificationItem,
  user: CurrentUser,
): { path: string; verify?: () => Promise<unknown> } | null {
  if (item.recordType === 'PriceList') {
    const code = item.recordCode ?? item.recordTitle;
    if (user.permissions.has('prices.manage') && user.permissions.has('contracts.view') && code) return { path: ROUTES.priceListDetail(code) };
    if (user.primaryRole.code === 'TP_KTOAN' && user.permissions.has('prices.view') && code) return { path: ROUTES.priceListDetail(code) };
    if (item.kind === 'ReviewAssignmentRequired') return user.permissions.has('approvals.assign') ? { path: ROUTES.approvalAssignments } : null;
    const step = approvalStep(user);
    return step ? { path: approvalReviewPath(item.recordId, step), verify: () => approvalApi.read(item.recordId, step) } : null;
  }
  if (item.recordType === 'Customer') {
    const code = item.recordTitle;
    // Phòng ban khác không xem hồ sơ khách hàng: mở hộp yêu cầu phối hợp để phản hồi.
    if (!user.permissions.has('customers.view')) return { path: ROUTES.coordinationInbox };
    if (!code || !/^KH-[0-9]{6,19}$/.test(code)) return null;
    return { path: ROUTES.customerDetail(code), verify: async () => {
      const customer = await customersApi.getCustomer(code);
      if (!customer) throw new ApiError(404, 'NOT_FOUND');
      return customer;
    } };
  }
  if (item.recordType === 'VolumePeriod' && user.permissions.has('outputs.view')) {
    if (user.permissions.has('outputs.unlock.decide')) {
      return { path: `${ROUTES.outputUnlocks}?period=${item.recordId}`, verify: async () => {
        try { return await outputsApi.unlockRequests(item.recordId); }
        catch (error) {
          if (error instanceof ContractApiError) throw new ApiError(error.status, error.code);
          throw error;
        }
      } };
    }
    return { path: ROUTES.outputPeriod(item.recordId), verify: async () => {
      try { return await outputsApi.period(item.recordId); }
      catch (error) {
        if (error instanceof ContractApiError) throw new ApiError(error.status, error.code);
        throw error;
      }
    } };
  }
  if (item.recordType === 'Area') {
    return user.permissions.has('areas.view') && item.recordCode ? { path: ROUTES.areaDetail(item.recordCode) } : null;
  }
  if (item.recordType === 'PaymentStatement') {
    if (item.kind === 'CancellationRequest')
      return user.permissions.has('payments.cancel') || user.permissions.has('payments.cancel-approve')
        ? { path: ROUTES.paymentCancellationDetail(item.recordId) } : null;
    if (item.kind === 'PaymentRevision' && item.recordTitle) {
      if (user.permissions.has('payments.approve-revision')) return { path: ROUTES.paymentRevisionReview(item.recordTitle) };
      return user.permissions.has('payments.request-revision') ? { path: ROUTES.paymentRevision(item.recordTitle) } : null;
    }
    if (item.kind === 'VolumeReconciliation' && item.recordTitle) {
      if (user.permissions.has('payments.confirm-volume')) return { path: ROUTES.volumeReview(item.recordTitle) };
      return user.permissions.has('payments.view') ? { path: ROUTES.paymentDetail(item.recordTitle) } : null;
    }
    if (item.kind === 'AssignmentRevoked') return null;
    const code = item.recordCode ?? item.recordTitle;
    if (!code || !/^BTT-\d{4}-\d{3,}$/.test(code) || !user.permissions.has('payments.view')) return null;
    return {
      path: ROUTES.paymentDetail(code, item.kind === 'ReviewAssignmentRequired'),
      verify: async () => {
        try {
          return await paymentsApi.get(code);
        } catch (error) {
          if (error instanceof ContractApiError) throw new ApiError(error.status, error.code);
          throw error;
        }
      },
    };
  }
  if (item.recordType === 'Contract' && item.kind === 'ContractAreaRequired')
    return user.permissions.has('areas.manage') ? { path: item.recordCode ? `${ROUTES.contractAreas}?ma=${encodeURIComponent(item.recordCode)}` : ROUTES.contractAreas } : null;
  if (item.recordType === 'Contract' && item.kind === 'ContractAreaAssigned') {
    if (!item.recordCode || !user.permissions.has('contracts.view')) return null;
    return { path: item.recordCode.startsWith('PL-') ? ROUTES.appendixDetail(item.recordCode) : ROUTES.contractDetail(item.recordCode) };
  }
  if (item.recordType === 'Contract' && item.kind === 'AreaStatusChanged') {
    return user.permissions.has('contracts.view') && item.recordCode ? { path: ROUTES.contractDetail(item.recordCode) } : null;
  }
  if (item.recordType !== 'Contract' || item.kind === 'AssignmentRevoked') return null;
  if (item.kind === 'ContractExit') return { path: ROUTES.contractExits };
  if (item.kind === 'SigningAssigned' || item.kind === 'SigningReady') return user.permissions.has('contracts.view') ? { path: ROUTES.signingInbox } : null;
  // Appendix codes are generated as PL-xxxxxx; everything else is a contract.
  if (item.kind === 'SigningDeclined' || item.kind === 'SigningInvited' || item.kind === 'SigningCompleted') return user.permissions.has('contracts.view') && item.recordCode
    ? { path: ROUTES.signingProgress(item.recordCode, item.recordCode.startsWith('PL-') ? 'appendix' : isContractExitCode(item.recordCode) ? 'exit' : 'contract') } : null;
  if (item.kind === 'CoordinationRequested') return { path: ROUTES.coordinationInbox };
  if (item.kind === 'CoordinationReplied') return { path: `${ROUTES.coordinationInbox}?hop=da-gui` };
  if (item.kind === 'CancellationRequest') {
    const code = item.recordCode;
    if (!code || !user.permissions.has('contracts.view')) return null;
    const detail = code.startsWith('PL-') ? ROUTES.appendixDetail(code) : ROUTES.contractDetail(code);
    return { path: `${detail}#de-nghi-huy`, verify: async () => {
      try { return await documentRequest(`/documents/${encodeURIComponent(code)}/lifecycle`); }
      catch (error) {
        if (error instanceof ContractApiError) throw new ApiError(error.status, error.code);
        throw error;
      }
    } };
  }
  if (item.kind === 'ReviewAssignmentRequired') return user.permissions.has('approvals.assign') ? { path: ROUTES.approvalAssignments } : null;
  const step = approvalStep(user);
  if (!step) return null;
  return { path: approvalReviewPath(item.recordId, step), verify: () => approvalApi.read(item.recordId, step) };
}
