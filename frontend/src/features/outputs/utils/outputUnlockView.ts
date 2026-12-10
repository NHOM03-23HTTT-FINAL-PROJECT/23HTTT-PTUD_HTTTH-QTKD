import type { UnlockSummary } from '../types/unlock';

export const unlockQueueTabs = [
  ['pending', 'Chờ phê duyệt'], ['approved', 'Đã chấp thuận'], ['rejected', 'Bị từ chối'], ['all', 'Tất cả'],
] as const;
export type UnlockQueueTab = typeof unlockQueueTabs[number][0];

export function inUnlockTab(request: Pick<UnlockSummary, 'status'>, tab: UnlockQueueTab) {
  if (tab === 'all') return true;
  if (tab === 'pending') return request.status === 'Pending';
  if (tab === 'rejected') return request.status === 'Rejected';
  return ['Approved', 'Adjusting', 'Completed'].includes(request.status);
}
