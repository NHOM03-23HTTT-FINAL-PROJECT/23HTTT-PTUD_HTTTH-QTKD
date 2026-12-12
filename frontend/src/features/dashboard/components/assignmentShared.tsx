import type { CurrentUser } from '@/app/providers/AuthProvider';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalApi, type AssignmentWorkload } from '@/features/contracts/api/approvalApi';
import { TableCard } from './DashboardCards';
import { useWorkspaceData } from './WorkQueue';

export type AssignableStep = 'legal' | 'board';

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
    { key: 'name', header: 'Nhân sự', render: (row) => <span>{row.name} {row.id === user.id && <small className="approval-assignee-me">Me</small>}</span> },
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
        <DataTable columns={columns} rows={rows} rowKey={(row) => row.id}
          rowClassName={row => row.id === user.id ? 'approval-assignees__self' : undefined}
          emptyText="Chưa có nhân sự đang hoạt động." />
      )}
    </TableCard>
  );
}
