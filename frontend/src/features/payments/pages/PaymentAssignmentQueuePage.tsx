import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentWorkflowApi, type PaymentRow } from '../api/paymentWorkflowApi';
import { PaymentBreadcrumb, PaymentCard } from '../components/PaymentParts';
import { PaymentAssignmentDialog } from '../components/PaymentWorkflowActions';
import { RequestState } from '../components/WorkflowUi';
import { formatMoney } from '../utils/paymentFormat';

export function PaymentAssignmentQueuePage() {
  const [selected, setSelected] = useState<PaymentRow | null>(null);
  const request = useOutputRequest((signal) => paymentWorkflowApi.assignments(signal));
  const columns: Column<PaymentRow>[] = [
    { key: 'code', header: 'Mã bảng', render: (row) => (
      <Link className="pay-code-link" to={ROUTES.paymentDetail(row.code)}>{row.code}</Link>
    ) },
    { key: 'customer', header: 'Khách hàng · hợp đồng', render: (row) => (
      <div className="pay-cell-stack"><span>{row.customerName}</span><span className="pay-sub">{row.contractCode}</span></div>
    ) },
    { key: 'period', header: 'Kỳ', render: (row) => formatPeriod(row.billingPeriod) },
    { key: 'total', header: 'Tổng tiền (₫)', align: 'end', render: (row) => formatMoney(row.total) },
    { key: 'step', header: 'Bước', render: (row) => row.progress?.step ?? '—' },
    { key: 'waitingSince', header: 'Chờ từ', render: (row) => row.progress ? formatDateTime(row.progress.waitingSince) : '—' },
    { key: 'action', header: 'Thao tác', render: (row) => <Button variant="secondary" onClick={() => setSelected(row)}>Phân công</Button> },
  ];
  return <div className="pay-page pay-workflow pay-inbox">
    <PaymentBreadcrumb current="Bảng thanh toán chờ phân công" />
    <div className="page-header">
      <div className="page-header__title">
        <h1>Bảng thanh toán chờ phân công</h1>
        <p>Chọn người duyệt cho bước đang chờ của bộ phận bạn.</p>
      </div>
      <div className="page-header__actions">
        <ButtonLink variant="secondary" to={ROUTES.paymentLookup}>Về tra cứu</ButtonLink>
      </div>
    </div>
    <RequestState {...request} />
    {request.result && (
      <PaymentCard title={`${request.result.length} bảng chờ phân công`}>
        <DataTable columns={columns} rows={request.result} rowKey={(row) => row.id}
          emptyText="Bộ phận của bạn không có bảng thanh toán chờ phân công." />
      </PaymentCard>
    )}
    {selected && <PaymentAssignmentDialog paymentId={selected.id} onClose={() => setSelected(null)}
      onAssigned={() => { setSelected(null); request.retry(); }} />}
  </div>;
}
