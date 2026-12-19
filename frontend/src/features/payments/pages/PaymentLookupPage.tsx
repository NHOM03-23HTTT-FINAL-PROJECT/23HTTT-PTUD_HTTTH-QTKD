import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { CheckboxFilter } from '@/components/data-table/ListFilters';
import { Icon } from '@/components/icon/Icon';
import type { Column } from '@/components/data-table/DataTable';
import { LIST_PAGE_SIZE, OPERATIONS_LOOKUP_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { ROUTES } from '@/constants/routes';
import { useResource } from '@/hooks/useResource';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentWorkflowApi, type PaymentRow } from '../api/paymentWorkflowApi';
import { PaymentStatusBadge } from '../components/PaymentParts';
import { LookupResults, LookupSearch, replaceAll, RequestState, WorkflowHeader, WorkflowTable, type LookupChip } from '@/components/workflow/WorkflowUi';
import { formatMoney, paymentError, PAYMENT_STATUS } from '../utils/paymentFormat';

export const paymentLink = (row: PaymentRow) => ROUTES.paymentWorkflow(row.id);
export const paymentColumns: Column<PaymentRow>[] = [
  { key: 'code', header: 'Mã bảng', width: 170, render: (row) => <Link className="lookup-code" to={paymentLink(row)}>{row.code}</Link> },
  { key: 'customer', header: 'Khách hàng', render: (row) => <span className="lookup-more__first" title={row.customerName}>{row.customerName}</span> },
  { key: 'contract', header: 'Hợp đồng', width: 150, render: (row) => row.contractCode },
  { key: 'period', header: 'Kỳ tính phí', width: 104, render: (row) => formatPeriod(row.billingPeriod) },
  { key: 'total', header: 'Tổng tiền (₫)', width: 140, align: 'end', render: (row) => formatMoney(row.total) },
  { key: 'updated', header: 'Cập nhật', width: 140, render: (row) => formatDateTime(row.updatedAt) },
  { key: 'status', header: 'Trạng thái', width: 150, render: (row) => <span className="lookup-status">
    <PaymentStatusBadge status={row.status} />
    {row.hasPendingRequest && <span title="Có cảnh báo cần kiểm tra" aria-label="Có cảnh báo cần kiểm tra"><Icon name="alert" size={14} /></span>}
  </span> },
];

export function PaymentLookupPage() {
  const { user, can } = useAuth();
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.payments} section="Thanh toán" title="Bảng thanh toán"
      actions={can('approvals.assign') && can('payments.view') && (user?.primaryRole.code === 'TP_KTOAN' || user?.primaryRole.code === 'TGD')
        ? <ButtonLink to={ROUTES.paymentAssignments} variant="secondary">Bảng chờ phân công</ButtonLink> : undefined} />
    <PaymentLookupPanel pageSize={user?.departmentInfo.workspace === 'ke-toan' ? 10
      : user?.departmentInfo.workspace === 'khai-thac' ? OPERATIONS_LOOKUP_PAGE_SIZE : undefined} />
  </div>;
}

const statusOptions = Object.entries(PAYMENT_STATUS).map(([value, badge]) => ({ value, label: badge.label }));

export function PaymentLookupPanel({ customerCode, pageSize = LIST_PAGE_SIZE }: { customerCode?: string; pageSize?: number }) {
  const [params, setParams] = useSearchParams();
  const { state: navigation } = useLocation();
  const navigate = useNavigate();
  const search = params.get('search') ?? '';
  const period = params.get('period') ?? '';
  const selected = params.getAll('status');
  const rawPage = Number(params.get('page'));
  const page = Number.isInteger(rawPage) && rawPage > 0 && rawPage <= 100000 ? rawPage : 1;
  const query = new URLSearchParams();
  if (customerCode) query.set('customer', customerCode);
  if (search) query.set('search', search);
  if (period) query.set('period', period);
  selected.forEach((status) => query.append('statuses', status));
  query.set('page', String(page));
  query.set('pageSize', String(pageSize));
  const request = useResource((signal) => paymentWorkflowApi.list(query.toString(), signal), query.toString(), paymentError);

  function change(edit: (state: URLSearchParams) => void) {
    const state = new URLSearchParams(params);
    edit(state);
    state.delete('page');
    setParams(state, { replace: true, state: navigation });
  }

  const chips: LookupChip[] = [
    ...(search ? [{ key: 'search', label: `Từ khóa: ${search}`, clear: () => change((state) => state.delete('search')) }] : []),
    ...(period ? [{ key: 'period', label: `Kỳ tính phí: ${formatPeriod(period)}`, clear: () => change((state) => state.delete('period')) }] : []),
    ...selected.map((status) => ({ key: `status:${status}`, label: `Trạng thái: ${statusOptions.find((option) => option.value === status)?.label ?? status}`,
      clear: () => change((state) => replaceAll(state, 'status', selected.filter((item) => item !== status))) })),
  ];
  const result = request.result;

  return <>
    <section className="lookup-panel">
      <LookupSearch value={search} placeholder={customerCode ? 'Tìm theo mã bảng thanh toán hoặc mã hợp đồng' : 'Tìm theo mã bảng, mã hợp đồng, mã hoặc tên khách hàng'}
        onSearch={(value) => change((state) => { if (value) state.set('search', value); else state.delete('search'); })}
        canClear={chips.length > 0} onClearAll={() => setParams(customerCode ? { tab: 'bang-thanh-toan' } : {}, { replace: true, state: navigation })}>
        <label className="lookup-filters__date lookup-search__filter">Kỳ tính phí<input type="month" value={period}
          onChange={(event) => change((state) => { if (event.target.value) state.set('period', event.target.value); else state.delete('period'); })} /></label>
        <div className="lookup-search__filter">
          <CheckboxFilter label="Trạng thái" options={statusOptions} value={selected} onChange={(values) => change((state) => replaceAll(state, 'status', values))} />
        </div>
      </LookupSearch>
    </section>
    <LookupResults chips={chips} total={result?.total}>
      <RequestState {...request} />
      {result && <WorkflowTable label="Kết quả tra cứu" paginate={false} onRowClick={(row) => navigate(paymentLink(row))} columns={paymentColumns} rows={result.items} rowKey={(row) => row.id} emptyText="Không có bảng thanh toán phù hợp." />}
    </LookupResults>
    {result && result.total > 0 && <Pagination size={result.pageSize} page={page} total={result.total} unit="bảng thanh toán"
      arrows onPageChange={(next) => { const updated = new URLSearchParams(params); updated.set('page', String(next)); setParams(updated, { state: navigation }); }} />}
  </>;
}
