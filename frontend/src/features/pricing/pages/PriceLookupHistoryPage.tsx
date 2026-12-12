import { Link, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { PaymentFacts, PaymentStatusBadge } from '@/features/payments/components/PaymentParts';
import { RequestState, WorkflowCard, WorkflowHeader, WorkflowTable } from '@/features/payments/components/WorkflowUi';
import { formatMoney } from '@/features/payments/utils/paymentFormat';
import { formatDateTime } from '@/utils/format';
import { priceLookupApi, type PriceLookupHistory, type PriceLookupLine } from '../api/priceLookupApi';
import { PRICE_LIST_STATUS_BADGE, statusLabel } from '../utils/priceListPresentation';
import { priceColumns, priceRange } from './PriceLookupPage';

const lines: Column<PriceLookupLine>[] = [
  { key: 'service', header: 'Dịch vụ', render: (row) => row.service },
  { key: 'area', header: 'Khu vực', render: (row) => row.area ?? '—' },
  { key: 'price', header: 'Đơn giá (₫)', align: 'end', render: (row) => `${formatMoney(row.unitPrice)} / ${row.unit}` },
  { key: 'vat', header: 'Thuế suất', align: 'end', render: (row) => `${row.taxRate}%` },
  { key: 'period', header: 'Áp dụng thực tế', render: (row) => priceRange(row.appliedFrom, row.appliedTo) },
];
const payments: Column<PriceLookupHistory['payments'][number]>[] = [
  { key: 'code', header: 'Mã bảng thanh toán', render: (row) => <Link className="sprint-link" to={ROUTES.paymentWorkflow(row.id)}>{row.code}</Link> },
  { key: 'period', header: 'Kỳ tính phí', render: (row) => formatPeriod(row.billingPeriod) },
  { key: 'status', header: 'Trạng thái', render: (row) => <PaymentStatusBadge status={row.status} /> },
];
const events: Record<string, string> = {
  PRICE_UPDATED: 'Cập nhật bảng giá', PRICE_CANCELLED: 'Hủy bảng giá', PRICE_CUSTOMER_RESPONSE: 'Ghi nhận phản hồi khách hàng',
  PRICE_SUBMITTED: 'Trình duyệt', PRICE_APPROVED: 'Phê duyệt', PRICE_EFFECTIVE: 'Áp dụng bảng giá',
  PriceListCancelled: 'Thông báo hủy bảng giá', PriceListOfficial: 'Gửi bảng giá chính thức',
  PriceListCustomer: 'Gửi khách hàng', PriceListAccounting: 'Gửi kế toán',
};

export function PriceLookupHistoryPage() {
  const code = useParams().code ?? '';
  const { can } = useAuth();
  const request = useOutputRequest((signal) => priceLookupApi.history(code, signal), code);
  const data = request.result;
  const selected = data?.selected;
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.priceLookup} section="Tra cứu bảng giá" title={`Lịch sử bảng giá ${code}`}
      subtitle={selected && `${selected.customer} · ${selected.contract} · Phiên bản ${selected.version}`}
      actions={<ButtonLink to={ROUTES.priceLookup} variant="secondary">Về tra cứu</ButtonLink>} />
    <RequestState {...request} />
    {data && selected && <>
      <WorkflowCard title="Bảng giá đang xem"
        aside={<StatusBadge label={statusLabel(selected.status)} tone={PRICE_LIST_STATUS_BADGE[selected.status]?.tone} />}>
        <PaymentFacts values={[[ 'Mã khách hàng', selected.customer ], [ 'Hợp đồng', selected.contract ],
          [ 'Phiên bản', selected.version ], [ 'Hiệu lực dự kiến', priceRange(selected.effectiveFrom, selected.effectiveTo) ],
          [ 'Áp dụng thực tế', priceRange(selected.appliedFrom, selected.appliedTo) ]]} />
        <WorkflowTable label="Kết quả tra cứu" columns={lines} rows={selected.lines} rowKey={(row) => `${row.serviceId}:${row.areaId ?? ''}`} emptyText="Chưa có dòng giá." />
      </WorkflowCard>
      <div className="sprint-grid">
        <WorkflowCard title="Chuỗi phiên bản">
          <WorkflowTable label="Kết quả tra cứu" columns={priceColumns.filter(({ key }) => key !== 'contract' && key !== 'scope')} rows={data.versions}
            rowKey={(row) => row.id} rowClassName={(row) => row.id === selected.id ? 'sprint-selected-row' : undefined} emptyText="Chưa có phiên bản." />
        </WorkflowCard>
        <WorkflowCard title="Lịch sử xử lý">
          {data.activity.length === 0 ? <p className="sprint-muted">Chưa có sự kiện xử lý.</p>
            : <ol className="sprint-timeline">{data.activity.map((event, index) => <li key={`${event.at}-${index}`}>
              <strong>{events[event.action] ?? event.action}</strong>
              <span className="sprint-subline">{event.actor ?? 'Hệ thống'} · {formatDateTime(event.at)}</span>
              {(event.before || event.after) && <p>{event.before ? statusLabel(event.before) : '—'} → {event.after ? statusLabel(event.after) : '—'}</p>}
              {event.note && <p>{event.note}</p>}
            </li>)}</ol>}
        </WorkflowCard>
      </div>
      {can('payments.view') && <WorkflowCard title="Bảng thanh toán đã dùng bảng giá">
        <WorkflowTable label="Kết quả tra cứu" columns={payments} rows={data.payments} rowKey={(row) => row.id} emptyText="Không có bảng thanh toán trong phạm vi của bạn." />
      </WorkflowCard>}
    </>}
  </div>;
}
