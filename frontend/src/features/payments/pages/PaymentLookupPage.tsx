import type { FormEvent } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { DateInput } from '@/components/form/DateInput';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentWorkflowApi, type PaymentRow } from '../api/paymentWorkflowApi';
import { PaymentStatusBadge } from '../components/PaymentParts';
import { RequestState, WorkflowCard, WorkflowHeader, WorkflowTable } from '../components/WorkflowUi';
import { formatMoney, PAYMENT_STATUS } from '../utils/paymentFormat';

export const paymentLink = (row: PaymentRow) => ROUTES.paymentWorkflow(row.id);
export const paymentColumns: Column<PaymentRow>[] = [
  { key: 'code', header: 'Mã bảng', render: (row) => <Link className="sprint-link" to={paymentLink(row)}><strong>{row.code}</strong></Link> },
  { key: 'customer', header: 'Khách hàng / Hợp đồng', render: (row) => <span className="sprint-cell">{row.customerName}<span className="sprint-subline">{row.contractCode}</span></span> },
  { key: 'period', header: 'Kỳ tính phí', render: (row) => formatPeriod(row.billingPeriod) },
  { key: 'total', header: 'Tổng tiền (₫)', align: 'end', render: (row) => formatMoney(row.total) },
  { key: 'status', header: 'Trạng thái', render: (row) => <span className="sprint-cell"><PaymentStatusBadge status={row.status} />
    {row.hasPendingRequest && <span className="sprint-subline">Có cảnh báo cần kiểm tra</span>}</span> },
  { key: 'progress', header: 'Bước hiện tại', render: (row) => row.progress ? <span className="sprint-cell">
    {row.progress.step}<span className="sprint-subline">{row.progress.assignee || 'Chờ phân công'}</span>
  </span> : '—' },
  { key: 'updated', header: 'Cập nhật', render: (row) => formatDateTime(row.updatedAt) },
];

const filters = ['search', 'customer', 'contract', 'period', 'status'] as const;

export function PaymentLookupPage() {
  const { user, can } = useAuth();
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.payments} section="Thanh toán" title="Tra cứu bảng thanh toán"
      subtitle="Tìm theo hợp đồng và kỳ tính phí, xem tiến độ phê duyệt và ký."
      actions={can('approvals.assign') && can('payments.view') && (user?.primaryRole.code === 'TP_KTOAN' || user?.primaryRole.code === 'TGD')
        ? <ButtonLink to={ROUTES.paymentAssignments} variant="secondary">Bảng chờ phân công</ButtonLink> : undefined} />
    <PaymentLookupPanel />
  </div>;
}

export function PaymentLookupPanel({ customerCode }: { customerCode?: string }) {
  const [params, setParams] = useSearchParams();
  const { state } = useLocation();
  const query = new URLSearchParams();
  for (const field of filters) {
    const value = field === 'customer' && customerCode ? customerCode : params.get(field);
    if (value) query.set(field, value);
  }
  const currentFilters = query.toString();
  const rawPage = Number(params.get('page'));
  const page = Number.isInteger(rawPage) && rawPage > 0 && rawPage <= 100000 ? rawPage : 1;
  query.set('page', String(page));
  const request = useOutputRequest((signal) => paymentWorkflowApi.list(query.toString(), signal), query.toString());

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const next = new URLSearchParams();
    if (customerCode) next.set('tab', 'bang-thanh-toan');
    for (const field of filters) {
      const value = String(data.get(field) ?? '').trim();
      if (value) next.set(field, value);
    }
    setParams(next, { state });
  }

  return <>
    <WorkflowCard title="Bộ lọc">
      <form className="sprint-stack sprint-payment-filter" key={currentFilters} role="search" onSubmit={search}>
        <div className="sprint-fields">
          <label>Từ khóa<input name="search" type="search" maxLength={100} defaultValue={params.get('search') ?? ''} placeholder={customerCode ? "Mã bảng thanh toán hoặc hợp đồng" : "Mã bảng hoặc tên khách hàng"} /></label>
          {!customerCode && <label>Mã khách hàng<input name="customer" maxLength={100} defaultValue={params.get('customer') ?? ''} /></label>}
          <label>Mã hợp đồng<input name="contract" maxLength={100} defaultValue={params.get('contract') ?? ''} /></label>
          <label>Kỳ tính phí<DateInput name="period" type="month" defaultValue={params.get('period') ?? ''} /></label>
          <label>Trạng thái<select name="status" defaultValue={params.get('status') ?? ''}>
          <option value="">Tất cả</option>
          {Object.entries(PAYMENT_STATUS).map(([status, badge]) => <option value={status} key={status}>{badge.label}</option>)}
          </select></label>
        </div>
        <div className="sprint-actions sprint-filter-actions"><Button type="submit">Tra cứu</Button>
          <Button type="reset" variant="secondary" onClick={() => setParams(customerCode ? { tab: 'bang-thanh-toan' } : {}, { state })}>Xóa lọc</Button></div>
      </form>
    </WorkflowCard>
    <RequestState {...request} />
    {request.result && <>
      <WorkflowTable label="Kết quả tra cứu" columns={paymentColumns} rows={request.result.items} rowKey={(row) => row.id} emptyText="Không có bảng thanh toán phù hợp." />
      {request.result.total > 0 && <Pagination size={request.result.pageSize} page={page} total={request.result.total} unit="bảng thanh toán"
        arrows onPageChange={(next) => { const updated = new URLSearchParams(params); updated.set('page', String(next)); setParams(updated, { state }); }} />}
    </>}
  </>;
}
