import { StatusBadge } from '@/components/status-badge/StatusBadge';

export function PeriodBadge({ status }: { status: string }) {
  if (status === 'Locked') return <StatusBadge label="Đã khóa" tone="success" />;
  if (status === 'Confirmed') return <StatusBadge label="Chờ xem xét" tone="warning" />;
  return <StatusBadge label="Chưa khóa" tone="info" />;
}

export function LineBadge({ status }: { status: string | null }) {
  if (status === 'Confirmed') return <StatusBadge label="Đã xác nhận" tone="success" />;
  if (status === 'Exception') return <StatusBadge label="Ngoại lệ chờ xử lý" tone="warning" />;
  return <StatusBadge label={status ? 'Chờ xác nhận' : 'Dữ liệu cũ'} tone="neutral" />;
}
