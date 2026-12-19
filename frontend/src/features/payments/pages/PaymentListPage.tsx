import { PAYMENT_STATUS } from '../utils/paymentFormat';
import { CheckboxFilter, ListFilters, FilterResults } from '@/components/data-table/ListFilters';
import { StatisticTabs } from '@/components/data-table/RecordViews';
import { useEffect, useState, type FormEvent } from 'react';
import { Link, useSearchParams, useNavigate } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentListRow, PaymentTab } from '../types/payment';
import { formatMoney } from '../utils/paymentFormat';
import '@/features/customers/pages/CustomerRecords.css';

const TABS: [PaymentTab, string][] = [['all', 'Tất cả'], ['processing', 'Đang xử lý'], ['approval', 'Chờ phê duyệt'], ['issued', 'Đã phát hành']];

export function PaymentListPage({ embedded = false }: { embedded?: boolean }) {
  const { can } = useAuth();
  const [params, setParams] = useSearchParams();
  const tab = (TABS.find(([key]) => key === params.get('tab'))?.[0] ?? 'all') as PaymentTab;
  const rawPage = Number(params.get('page'));
  const page = Number.isSafeInteger(rawPage) && rawPage > 0 && rawPage <= 100000 ? rawPage : 1;
  const pageSize = 10;
  const searchTerm = params.get('search') ?? '';
  const [draft, setDraft] = useState(searchTerm);
  useEffect(() => { setDraft(searchTerm); }, [searchTerm]);
  const navigate = useNavigate();
  const query = new URLSearchParams({ tab, page: String(page), pageSize: String(pageSize) });
  if (params.get('search')) query.set('search', params.get('search')!);
  const period = params.get('period') ?? '';
  if (period) query.set('period', period);
  const statuses = params.getAll('statuses');
  statuses.forEach(status => query.append('statuses', status));
  const sort = params.get('sort');
  const descending = params.get('descending') === 'true';
  if (sort) { query.set('sort', sort); query.set('descending', String(descending)); }
  const request = useOutputRequest((signal) => paymentsApi.list(query, signal), query.toString());
  const data = request.result;

  function update(changes: Record<string, string>) {
    const next = new URLSearchParams(params);
    Object.entries(changes).forEach(([key, value]) => (value ? next.set(key, value) : next.delete(key)));
    if (!('page' in changes)) next.delete('page');
    setParams(next);
  }

  function search(event: FormEvent) {
    event.preventDefault();
    update({ search: draft.trim() });
  }

  const columns: Column<PaymentListRow>[] = [
    { key: 'code', header: 'Mã bảng', width: 130, render: (row) => <Link to={ROUTES.paymentDetail(row.code)}><strong>{row.code}</strong></Link> },
    { key: 'customer', header: 'Khách hàng', render: row => row.customerName },
    { key: 'contract', header: 'Hợp đồng', render: row => row.contractCode },
    { key: 'period', header: 'Kỳ', width: 90, render: (row) => formatPeriod(row.billingPeriod) },
    { key: 'total', header: 'Tổng tiền (₫)', width: 150, align: 'end', render: (row) => formatMoney(row.totalAmount) },
    { key: 'status', header: 'Trạng thái', width: 140, render: (row) => <PaymentStatusBadge status={row.status} /> },
    { key: 'updated', header: 'Cập nhật', width: 140, render: (row) => formatDateTime(row.updatedAt) },
  ];

  return (
    <div className="pay-page">
      {!embedded && <div className="page-header">
        <div className="page-header__title">
          <h1>Bảng thanh toán</h1>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.paymentLookup} variant="secondary">Tra cứu và theo dõi</ButtonLink>
          <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={request.pending} onClick={request.retry}><Icon name="refresh" size={16} /></Button>
          {can('payments.create') && <ButtonLink to={ROUTES.paymentCreate}><Icon name="file-plus" size={16} /> Lập bảng</ButtonLink>}
        </div>
      </div>}

      <StatisticTabs label="Nhóm bảng thanh toán" selected={tab}
        items={TABS.map(([value, label]) => ({ value, label, count: data?.counts[value] }))}
        onSelect={value => update({ tab: value === 'all' ? '' : value })} />
      {data && data.counts.all > 0 && <div className="payment-microcharts" aria-label="Tỷ lệ trên tổng số bảng thanh toán">
        {TABS.filter(([key]) => key !== 'all').map(([key, label]) => <label key={key}>
          <span>{label} <small>{data.counts[key]}/{data.counts.all}</small></span>
          <progress max={data.counts.all} value={data.counts[key]} aria-label={label} />
        </label>)}
      </div>}

      <ListFilters onSearch={search} search={
        <label className="pay-filters__search">
          <Icon name="search" />
          <span className="visually-hidden">Từ khóa</span>
          <input type="search" value={draft} maxLength={100} placeholder="Tìm theo mã bảng, khách hàng hoặc hợp đồng"
            onChange={(event) => setDraft(event.target.value)} />
        </label>
      }>
        <label className="list-date">Kỳ tính phí <input type="month" aria-label="Kỳ tính phí" value={period}
          onChange={event => update({ period: event.target.value })} /></label>
        <CheckboxFilter label="Trạng thái" value={statuses} options={Object.entries(PAYMENT_STATUS).map(([value, status]) => ({ value, label: status.label }))}
          onChange={values => {
            const next = new URLSearchParams(params);
            next.delete("statuses");
            next.delete("page");
            values.forEach(value => next.append("statuses", value));
            setParams(next);
          }} />
      </ListFilters>

      <FilterResults busy={request.pending} total={data?.total} onClearAll={() => { setDraft(''); setParams(new URLSearchParams(tab === 'all' ? {} : { tab })); }} chips={[
        ...(params.get('search') ? [{ key: 'search', label: `Từ khóa: "${params.get('search')}"`, clear: () => { setDraft(''); update({ search: '' }); } }] : []),
        ...(period ? [{ key: 'period', label: `Kỳ tính phí: ${formatPeriod(period)}`, clear: () => update({ period: '' }) }] : []),
        ...statuses.map(value => ({ key: `status:${value}`, label: `Trạng thái: ${PAYMENT_STATUS[value as keyof typeof PAYMENT_STATUS]?.label ?? value}`, clear: () => {
          const next = new URLSearchParams(params); next.delete('statuses'); next.delete('page');
          statuses.filter(item => item !== value).forEach(item => next.append('statuses', item)); setParams(next);
        } })),
      ]}>
        {request.error && <InlineLoadError message={request.error} onRetry={request.retry} />}
        {request.pending && <p role="status" className="pay-empty">Đang tải dữ liệu…</p>}
        {data && <DataTable paginate={false} columns={columns} rows={data.items} rowKey={row => row.id}
            onRowClick={row => navigate(ROUTES.paymentDetail(row.code))}
            sortableKeys={columns.map(column => column.key)} sort={sort ? { key: sort, descending } : undefined}
            onSort={next => update({ sort: next.key, descending: String(next.descending) })}
            emptyText="Chưa có bảng thanh toán phù hợp." />}
      </FilterResults>
      {data && data.total > 0 && <Pagination page={data.page} total={data.total} size={data.pageSize} arrows unit="bảng thanh toán"
        onPageChange={next => update({ page: String(next) })} />}
    </div>
  );
}
