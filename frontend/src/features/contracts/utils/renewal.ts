import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import type { NonRenewalReason, ProposalStatus } from '../api/renewalsApi';

export const PROPOSAL_STATUS_BADGE: Record<ProposalStatus, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Nháp', tone: 'neutral' },
  PendingDecision: { label: 'Chờ quyết định', tone: 'info' },
  AwaitingPayment: { label: 'Chờ khách hàng thanh toán', tone: 'warning' },
  Approved: { label: 'Được chấp thuận', tone: 'success' },
  Rejected: { label: 'Không chấp thuận', tone: 'danger' },
  Cancelled: { label: 'Đã hủy', tone: 'neutral' },
  Closed: { label: 'Đã đóng', tone: 'neutral' },
  Renewed: { label: 'Đã gia hạn', tone: 'success' },
};

export const RENEWAL_HISTORY_LABELS: Record<string, string> = {
  RENEWAL_DRAFTED: 'Tạo nháp',
  RENEWAL_UPDATED: 'Cập nhật đề xuất',
  RENEWAL_SUBMITTED: 'Gửi Trưởng phòng',
  RENEWAL_APPROVED: 'Chấp thuận gia hạn',
  RENEWAL_PAYMENT_REQUIRED: 'Yêu cầu thanh toán trước',
  RENEWAL_RETURNED: 'Yêu cầu bổ sung',
  RENEWAL_REJECTED: 'Không chấp thuận',
  RENEWAL_CANCELLED: 'Hủy đề xuất',
  RENEWAL_CLOSED: 'Đóng đề xuất',
  RENEWAL_APPENDIX_LINKED: 'Lập phụ lục gia hạn',
  RENEWAL_RENEWED: 'Phụ lục gia hạn có hiệu lực',
};

export const NON_RENEWAL_REASON: Record<NonRenewalReason, string> = {
  CustomerDeclined: 'Khách hàng không có nhu cầu gia hạn',
  Other: 'Khác',
  ManagerRejected: 'Trưởng phòng không chấp thuận gia hạn',
};

export function adjustmentSummary(p: { adjustPrice: boolean; adjustTerms: boolean; adjustmentNote: string | null }) {
  const kinds = [p.adjustPrice && 'Điều chỉnh đơn giá', p.adjustTerms && 'Điều chỉnh điều khoản khác'].filter(Boolean).join(', ');
  if (!kinds) return 'Không điều chỉnh';
  return p.adjustmentNote ? `${kinds}: ${p.adjustmentNote}` : kinds;
}

export const addDays = (iso: string, days: number) => {
  const date = new Date(`${iso}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
};
