import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { documentErrorMessage } from '@/features/contracts/utils/documentPresentation';
import type { PriceListDraft } from '../types/priceList';

export const PRICE_LIST_STATUS_BADGE: Record<string, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Dự thảo', tone: 'neutral' },
  Submitted: { label: 'Chờ duyệt', tone: 'warning' },
  UnderReview: { label: 'Chờ duyệt', tone: 'warning' },
  RevisionRequested: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Approved: { label: 'Đã duyệt', tone: 'info' },
  Effective: { label: 'Đang áp dụng', tone: 'success' },
  Superseded: { label: 'Bị thay thế', tone: 'neutral' },
  Expired: { label: 'Hết hiệu lực', tone: 'neutral' },
  Cancelled: { label: 'Đã hủy', tone: 'neutral' },
};

export const EMPTY_PRICE_LIST_DRAFT: PriceListDraft = { effectiveFrom: '', effectiveTo: '', lines: [] };

const ERRORS: Record<string, string> = {
  CUSTOMER_SUSPENDED: 'Khách hàng đang bị tạm ngưng nên chưa lập được bảng giá.',
  CONTRACT_STATUS: 'Hợp đồng phải ở trạng thái Đã ký mới lập được bảng giá.',
};

export function priceListErrorMessage(error: unknown): string {
  return error instanceof ApiError && ERRORS[error.code] ? ERRORS[error.code] : documentErrorMessage(error);
}

/** Lỗi theo trường: ngày, "lines" (phạm vi) hoặc "lines[i]" (dòng giá). */
export function priceListFieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || typeof error.details.fieldErrors !== 'object' || !error.details.fieldErrors) return {};
  return Object.fromEntries(
    Object.entries(error.details.fieldErrors as Record<string, unknown>).filter((e): e is [string, string] => typeof e[1] === 'string'),
  );
}

export type PriceConflict = { priceListCode: string; status: string; service: string; area: string | null; from: string; to: string };

export function priceConflicts(error: unknown): PriceConflict[] {
  return error instanceof ApiError && error.code === 'PRICE_OVERLAP' && Array.isArray(error.details.conflicts)
    ? (error.details.conflicts as PriceConflict[])
    : [];
}

/** Khoảng ngày giao nhau giữa bảng giá đang lập và bảng giá đã có. */
export function overlapRange(conflict: PriceConflict, from: string, to: string): [string, string] {
  return [from > conflict.from ? from : conflict.from, to < conflict.to ? to : conflict.to];
}

export const statusLabel = (status: string): string => PRICE_LIST_STATUS_BADGE[status]?.label ?? status;
