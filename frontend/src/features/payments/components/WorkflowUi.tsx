import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { DataTable, type DataTableProps } from '@/components/data-table/DataTable';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { ApiError } from '@/features/contracts/api/contractHttp';
import './WorkflowUi.css';

const messages: Record<string, string> = {
  CANCELLATION_PENDING: 'Bảng thanh toán đang chờ duyệt đề nghị hủy. Chưa thể phân công người duyệt.',
  PAYMENT_ROUND_CLOSED: 'Lượt phê duyệt đã kết thúc. Hãy tải lại bảng thanh toán.',
  PAYMENT_STEP_ALREADY_ASSIGNED: 'Bước này đã được phân công. Hãy tải lại để xem người đang xử lý.',
  PAYMENT_STEP_NOT_READY: 'Bước này chưa đến lượt hoặc đã được xử lý.',
  PAYMENT_ASSIGNEE_INELIGIBLE: 'Người được chọn không còn đủ điều kiện nhận bước duyệt.',
  PAYMENT_SIGNING_PAUSED: 'Có đề nghị đang chờ xử lý. Phiên ký đang tạm dừng.',
  PAYMENT_SIGNING_IN_PROGRESS: 'Bảng thanh toán đã có phiên ký đang chạy. Hãy tải lại để xem phiên hiện tại.',
  PAYMENT_SIGNING_UNAVAILABLE: 'Phiên ký đã hết hạn hoặc không còn hoạt động.',
  PAYMENT_SIGNING_NEEDS_REVISION: 'Khách hàng đã từ chối ký. Hãy xử lý yêu cầu điều chỉnh trước khi gửi lại.',
  PAYMENT_SOURCE_CHANGED: 'Dữ liệu hiện tại không khớp với bản đã được phê duyệt.',
  PAYMENT_SIGNING_VERSION_CHANGED: 'Phiên ký không còn khớp phiên bản bảng thanh toán.',
  PAYMENT_DIRECTOR_REQUIRED: 'Chưa có Giám đốc đang hoạt động để ký.',
  PAYMENT_COMPANY_REPRESENTATIVE_REQUIRED: 'Chưa xác định được người ký đại diện công ty theo lượt duyệt của bảng thanh toán.',
  PAYMENT_CUSTOMER_SIGNER_REQUIRED: 'Hãy kiểm tra họ tên và địa chỉ email của đại diện khách hàng.',
  SIGNING_PUBLIC_URL_NOT_CONFIGURED: 'Hệ thống chưa cấu hình địa chỉ mở liên kết ký.',
  PAYMENT_NOT_APPROVED: 'Bảng thanh toán không ở trạng thái Đã duyệt.',
  PAYMENT_APPROVAL_REQUIRED: 'Bảng chưa có lượt phê duyệt hoàn tất để đối chiếu nội dung gửi ký. Hãy dùng bảng đã đi qua đầy đủ hai bước duyệt.',
  PRICE_LOOKUP_SCOPE_REQUIRED: 'Hãy nhập mã khách hàng hoặc mã hợp đồng và ngày cần tra.',
  PRICE_LOOKUP_PERIOD_TOO_LONG: 'Khoảng thời gian tra cứu tối đa là 367 ngày.',
  INVALID_PRICE_LOOKUP_FILTER: 'Hãy kiểm tra lại điều kiện tra cứu và thứ tự các ngày.',
};

export function workflowError(error: unknown) {
  if (error instanceof ApiError) {
    if (messages[error.code]) return messages[error.code];
    if (error.status === 403) return 'Bạn không có quyền thực hiện thao tác này.';
    if (error.status === 404) return 'Không tìm thấy hồ sơ trong phạm vi của bạn.';
    if (error.status === 409) return 'Trạng thái hồ sơ đã thay đổi. Hãy tải lại rồi thử lại.';
  }
  return 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
}

export function WorkflowHeader({ parent, section, title, subtitle, actions }: {
  parent?: string; section: string; title: string; subtitle?: ReactNode; actions?: ReactNode;
}) {
  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn">
      {parent ? <Link to={parent}>{section}</Link> : <span>{section}</span>}
      <span className="breadcrumb__separator" aria-hidden>/</span>
      <span className="breadcrumb__current" aria-current="page">{title}</span>
    </nav>
    <header className="page-header sprint-header">
      <div className="page-header__title"><h1>{title}</h1>{subtitle && <p>{subtitle}</p>}</div>
      {actions && <div className="page-header__actions">{actions}</div>}
    </header>
  </>;
}

export function WorkflowCard({ title, children, aside }: { title: string; children: ReactNode; aside?: ReactNode }) {
  return <section className="qtkd:s3-card qtkd:s3-card-border sprint-card">
    <div className="qtkd:s3-card-body sprint-card__body">
      <header className="sprint-card__header"><h2 className="qtkd:s3-card-title">{title}</h2>{aside}</header>
      {children}
    </div>
  </section>;
}

export function RequestState({ pending, error, retry }: { pending: boolean; error: string; retry: () => void }) {
  if (pending) return <p className="sprint-pending" role="status">Đang tải dữ liệu…</p>;
  if (error) return <Alert tone="danger" title="Không tải được dữ liệu"
    action={<Button variant="secondary" onClick={retry}>Thử lại</Button>}>{error}</Alert>;
  return null;
}

export function WorkflowTable<Row>({ label, ...props }: DataTableProps<Row> & { label: string }) {
  const minWidth = props.columns.reduce((sum, column) => sum + (column.width ?? 100), 32);
  return <div className="sprint-table" role="region" aria-label={label} tabIndex={0}>
    <div style={{ minWidth }}><DataTable {...props} /></div>
  </div>;
}
