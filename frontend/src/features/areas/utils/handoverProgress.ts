import type { AreaHandoverProgress } from '@/features/outputs/types/output';

export type HandoverOutlook = {
  expected: number | null;
  /** Đã bàn giao, không tính phiên bản đang được xác nhận lại. */
  handedOver: number;
  remaining: number | null;
  after: number;
  exceeds: boolean;
};

export function handoverOutlook(progress: AreaHandoverProgress | undefined, previousQuantity: number | null, quantity: number | null): HandoverOutlook {
  const expected = progress?.expected ?? null;
  const handedOver = (progress?.handedOver ?? 0) - (previousQuantity ?? 0);
  const after = handedOver + (quantity ?? 0);
  return {
    expected,
    handedOver,
    remaining: expected == null ? null : expected - handedOver,
    after,
    exceeds: expected != null && after > expected,
  };
}
