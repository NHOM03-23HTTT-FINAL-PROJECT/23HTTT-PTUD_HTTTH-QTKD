import type { ExitCase, ExitTask } from '../api/contractExitApi';

export function contractExitWork(
  record: Pick<ExitCase, 'document' | 'mayAssignStage'>,
  task: ExitTask,
  viewerId?: string,
) {
  const done = task.status === 'confirmed';
  const waitingSales = task.status === 'revision-requested' || task.status === 'negotiating';
  const otherAssignee = Boolean(task.assigneeId && task.assigneeId !== viewerId);
  const assignable = task.status === 'unassigned' && record.mayAssignStage === task.stage && !record.document;
  const assigned = task.status === 'in-progress' && !!viewerId && task.assigneeId === viewerId && !record.document;
  const actionable = assignable || assigned;
  const group: 'action' | 'tracking' | 'done' = done ? 'done' : actionable ? 'action' : 'tracking';
  const label = done ? 'Đã xác nhận' : task.status === 'revision-requested' ? 'Chờ bổ sung hồ sơ'
    : task.status === 'negotiating' ? 'Đang đàm phán' : otherAssignee ? 'Người khác đang xử lý'
    : task.status === 'unassigned' ? 'Chờ phân công' : 'Chờ xác nhận';
  return { group, label, waitingSales, assignable };
}
