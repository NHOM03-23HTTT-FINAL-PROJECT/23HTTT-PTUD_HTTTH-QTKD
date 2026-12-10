import { StatusBadge } from '@/components/status-badge/StatusBadge';

export function PeriodBadge({ status }: { status: string }) {
  if (status === 'Locked') return <StatusBadge label="Đã khóa" tone="success" />;
  if (status === 'Adjusting') return <StatusBadge label="Đang mở khóa đặc biệt" tone="warning" />;
  if (status === 'Confirmed') return <StatusBadge label="Chờ xem xét" tone="warning" />;
  return <StatusBadge label="Chưa khóa" tone="info" />;
}

export function LineBadge({ status }: { status: string | null }) {
  if (status === 'Confirmed') return <StatusBadge label="Đã xác nhận" tone="success" />;
  return <StatusBadge label="Chưa xác nhận" tone="neutral" />;
}
