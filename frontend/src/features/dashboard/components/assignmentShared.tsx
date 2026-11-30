import { useState } from 'react';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalApi, type AssignmentWorkload } from '@/features/contracts/api/approvalApi';
import { TableCard } from './DashboardCards';
import { useWorkspaceData } from './WorkQueue';

export type AssignableStep = 'legal' | 'board';

/** Trưởng bộ phận tự nhận bước đang chờ phân công; task.ref là id hồ sơ. */
export function useSelfAssign(user: CurrentUser, stepKey: AssignableStep, onAssigned: () => void) {
  const [busyRef, setBusyRef] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ tone: 'success' | 'danger'; message: string } | null>(null);

  async function assign(task: { ref: string | null; code: string }) {
    setBusyRef(task.ref);
    setNotice(null);
    try {
      const item = (await approvalApi.assignments()).find((entry) => entry.document.id === task.ref);
      const step = item?.document.steps.find((entry) => entry.key === stepKey);
      if (!item || !step) throw new Error('NOT_ASSIGNABLE');
      await approvalApi.assign(item.document.id, { roundId: item.document.roundId, stepId: step.id, viewedVersion: item.document.version, assigneeId: user.id });
      setNotice({ tone: 'success', message: `Bạn đã nhận hồ sơ ${task.code}.` });
      onAssigned();
    } catch {
      setNotice({ tone: 'danger', message: 'Không thể tự nhận hồ sơ. Hồ sơ có thể vừa được phân công; hãy tải lại dữ liệu.' });
    } finally {
      setBusyRef(null);
    }
  }

  return { selfAssign: { busyRef, run: (task: { ref: string | null; code: string }) => void assign(task) }, notice };
}

const total = (row: AssignmentWorkload) => row.pendingAccept + row.reviewing;

const LOADERS: Record<AssignableStep, () => Promise<AssignmentWorkload[]>> = {
  legal: () => approvalApi.assignmentWorkload('legal'),
  board: () => approvalApi.assignmentWorkload('board'),
};

export function WorkloadCard({ user, stepKey, title, subtitle, doingLabel }: {
  user: CurrentUser;
  stepKey: AssignableStep;
  title: string;
  subtitle: string;
  doingLabel: string;
}) {
  const { state, reload } = useWorkspaceData(user, LOADERS[stepKey]);
  const rows = state.kind === 'ready' ? state.data : [];
  const least = rows.length > 0 ? rows.reduce((best, row) => (total(row) < total(best) ? row : best)) : null;
  const columns: Column<AssignmentWorkload>[] = [
    { key: 'name', header: 'Nhân sự', render: (row) => row.name },
    { key: 'pending', header: 'Chờ tiếp nhận', width: 130, render: (row) => <strong>{row.pendingAccept}</strong> },
    { key: 'reviewing', header: doingLabel, width: 140, render: (row) => <strong>{row.reviewing}</strong> },
    { key: 'total', header: 'Tổng', width: 80, render: (row) => <strong>{total(row)}</strong> },
    { key: 'hint', header: 'Gợi ý', width: 130, render: (row) => (row.id === least?.id ? <StatusBadge label="Ít việc nhất" tone="success" /> : null) },
  ];
  return (
    <TableCard title={title} subtitle={subtitle} viewAllTo={ROUTES.approvalAssignments}>
      {state.kind === 'error' ? (
        <div className="pending-records__message">
          <strong>Không tải được khối lượng</strong>
          <button type="button" className="btn btn--ghost" onClick={reload}>Tải lại</button>
        </div>
      ) : state.kind === 'loading' ? (
        <p className="pending-records__message">Đang tải khối lượng…</p>
      ) : (
        <DataTable columns={columns} rows={rows} rowKey={(row) => row.id} emptyText="Chưa có nhân sự đang hoạt động." />
      )}
    </TableCard>
  );
}
