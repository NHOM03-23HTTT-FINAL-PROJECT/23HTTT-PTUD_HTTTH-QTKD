import { Link, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentBreadcrumb, PaymentCard, PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentApprovalInboxItem } from '../types/payment';
import { formatMoney, PAYMENT_DECISION_LABEL } from '../utils/paymentFormat';
import '@/features/customers/pages/CustomerRecords.css';

/**
 * SYS-PAY-05 · Hộp công việc phê duyệt bảng thanh toán theo người được phân công chính thức (Frame 05.1).
 */
export function PaymentApprovalInboxPage() {
  const [params, setParams] = useSearchParams();
  const done = params.get('tab') === 'done';
  const request = useOutputRequest(
    (signal) => paymentsApi.approvalInbox(done, signal),
    done ? 'done' : 'pending',
  );
  const data = request.result ?? request.previousResult;

  function selectTab(nextDone: boolean) {
    const next = new URLSearchParams(params);
    if (nextDone) next.set('tab', 'done');
    else next.delete('tab');
    setParams(next);
  }

  const columns: Column<PaymentApprovalInboxItem>[] = [
    {
      key: 'code',
      header: 'Mã bảng',
      width: 120,
      render: (row) => (
        <Link to={ROUTES.paymentDetail(row.code)} className="pay-code-link">
          {row.code}
        </Link>
      ),
    },
    {
      key: 'customer',
      header: 'Khách hàng · hợp đồng',
      render: (row) => (
        <div className="pay-cell-stack">
          <span>{row.customerName}</span>
          <span className="pay-sub">{row.contractCode}</span>
        </div>
      ),
    },
    {
      key: 'period',
      header: 'Kỳ',
      width: 80,
      render: (row) => formatPeriod(row.billingPeriod),
    },
    {
      key: 'total',
      header: 'Tổng tiền (₫)',
      width: 140,
      align: 'end',
      render: (row) => formatMoney(row.totalAmount),
    },
    {
      key: 'step',
      header: 'Bước',
      width: 170,
      render: (row) => `${row.stepOrder}/2 · ${row.stepOrder === 1 ? 'Phòng Kế toán' : 'Ban Giám đốc'}`,
    },
    ...(done
      ? [
          {
            key: 'decision',
            header: 'Quyết định',
            width: 130,
            render: (row: PaymentApprovalInboxItem) => {
              const dec = row.decision ? PAYMENT_DECISION_LABEL[row.decision] : null;
              return dec ? <StatusBadge label={dec.label} tone={dec.tone} /> : <PaymentStatusBadge status={row.statementStatus} />;
            },
          },
        ]
      : []),
    {
      key: 'time',
      header: done ? 'Xử lý lúc' : 'Giao lúc',
      width: 130,
      render: (row) => formatDateTime((done ? row.decidedAt : row.assignedAt) ?? row.submittedAt),
    },
  ];

  const cardTitle = done
    ? `${data?.processedCount ?? 0} bảng đã xử lý`
    : `${data?.pendingCount ?? 0} bảng chờ duyệt`;

  return (
    <div className="pay-page pay-workflow pay-inbox">
      <PaymentBreadcrumb current="Bảng thanh toán" />
      <div className="page-header">
        <div className="page-header__title">
          <h1>Bảng thanh toán chờ tôi duyệt</h1>
          <p>Nhiệm vụ duyệt được giao cho bạn ở bước hiện tại</p>
        </div>
      </div>

      <div className="profile-tabs pay-inbox__tabs" role="tablist" aria-label="Nhóm nhiệm vụ phê duyệt bảng thanh toán">
        <button
          type="button"
          role="tab"
          aria-selected={!done}
          className={!done ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
          onClick={() => selectTab(false)}
        >
          Chờ tôi duyệt
          {data && <span className="profile-tabs__count">{data.pendingCount}</span>}
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={done}
          className={done ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
          onClick={() => selectTab(true)}
        >
          Đã xử lý
          {data && <span className="profile-tabs__count">{data.processedCount}</span>}
        </button>
      </div>

      {request.error && (
        <Alert
          tone="danger"
          title="Không tải được hộp công việc phê duyệt"
          action={
            <Button variant="secondary" onClick={request.retry}>
              Thử lại
            </Button>
          }
        >
          {request.error}
        </Alert>
      )}

      <PaymentCard title={cardTitle} className="pay-card--table">
        <DataTable
          columns={columns}
          rows={request.result?.items ?? []}
          rowKey={(row) => `${row.roundId}-${row.stepId}`}
          emptyText={
            request.pending
              ? 'Đang tải dữ liệu…'
              : done
                ? 'Bạn chưa xử lý bước phê duyệt bảng thanh toán nào.'
                : 'Không có bảng thanh toán nào đang chờ bạn phê duyệt.'
          }
        />
      </PaymentCard>
    </div>
  );
}
