import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { adminDashboardApi, notificationCode, type FailedNotification } from '@/features/dashboard/api/adminDashboardApi';
import { formatDateTime } from '@/utils/format';
import { AdminListLayout } from '../components/AdminListLayout';

const COLUMNS: Column<FailedNotification>[] = [
  { key: 'code', header: 'Mã', width: 130, render: (row) => <span className="cell-code">{notificationCode(row.id)}</span> },
  { key: 'content', header: 'Nội dung', render: (row) => row.content },
  { key: 'recipient', header: 'Người nhận', width: 200, render: (row) => row.recipient },
  { key: 'created', header: 'Tạo lúc', width: 170, render: (row) => formatDateTime(row.createdAt) },
  { key: 'status', header: 'Trạng thái', width: 130, render: () => <StatusBadge label="Gửi lỗi" tone="danger" /> },
];

export function FailedNotificationsPage() {
  return (
    <AdminListLayout title="Thông báo gửi lỗi" subtitle="Thông báo chưa đến được người nhận." load={adminDashboardApi.failedNotifications}>
      {(rows) => (
        <section className="contract-results">
          <div className="contract-results__header"><h2>{rows.length} thông báo</h2></div>
          <DataTable columns={COLUMNS} rows={rows} rowKey={(row) => row.id} emptyText="Không có thông báo gửi lỗi." />
        </section>
      )}
    </AdminListLayout>
  );
}
