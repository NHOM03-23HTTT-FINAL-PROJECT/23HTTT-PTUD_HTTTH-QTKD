import { useState } from 'react';
import { Button, ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatDateTime } from '@/utils/format';
import { paymentWorkflowApi, type PaymentRow } from '../api/paymentWorkflowApi';
import { PaymentAssignmentDialog } from '../components/PaymentWorkflowActions';
import { RequestState, WorkflowHeader, WorkflowTable } from '../components/WorkflowUi';
import { paymentColumns } from './PaymentLookupPage';

export function PaymentAssignmentQueuePage() {
  const [selected, setSelected] = useState<PaymentRow | null>(null);
  const request = useOutputRequest((signal) => paymentWorkflowApi.assignments(signal));
  const columns: Column<PaymentRow>[] = [
    ...paymentColumns.filter(({ key }) => key !== 'updated'),
    { key: 'waitingSince', header: 'Chờ từ', render: (row) => row.progress ? formatDateTime(row.progress.waitingSince) : '—' },
    { key: 'action', header: 'Thao tác', render: (row) => <Button variant="secondary" onClick={() => setSelected(row)}>Phân công</Button> },
  ];
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.paymentLookup} section="Thanh toán" title="Bảng thanh toán chờ phân công"
      subtitle="Chọn người duyệt cho bước đang chờ của bộ phận bạn."
      actions={<ButtonLink variant="secondary" to={ROUTES.paymentLookup}>Về tra cứu</ButtonLink>} />
    <RequestState {...request} />
    {request.result && <WorkflowTable label="Kết quả tra cứu" columns={columns} rows={request.result} rowKey={(row) => row.id}
      emptyText="Bộ phận của bạn không có bảng thanh toán chờ phân công." />}
    {selected && <PaymentAssignmentDialog paymentId={selected.id} onClose={() => setSelected(null)}
      onAssigned={() => { setSelected(null); request.retry(); }} />}
  </div>;
}
