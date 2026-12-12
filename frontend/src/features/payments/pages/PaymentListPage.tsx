import { useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentBreadcrumb, PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentListRow, PaymentTab } from '../types/payment';
import { formatMoney } from '../utils/paymentFormat';
import '@/features/customers/pages/CustomerRecords.css';

const TABS: [PaymentTab, string][] = [['all', 'Tất cả'], ['processing', 'Đang xử lý'], ['approval', 'Chờ phê duyệt'], ['issued', 'Đã phát hành']];

export function PaymentListPage() {
  const { can } = useAuth();
  const [params, setParams] = useSearchParams();
  const tab = (TABS.find(([key]) => key === params.get('tab'))?.[0] ?? 'all') as PaymentTab;
  const page = Number(params.get('page')) || 1;
  const pageSize = Number(params.get('pageSize')) || 20;
  const [draft, setDraft] = useState(params.get('search') ?? '');
  const query = new URLSearchParams({ tab, page: String(page), pageSize: String(pageSize) });
  if (params.get('search')) query.set('search', params.get('search')!);
  const request = useOutputRequest((signal) => paymentsApi.list(query, signal), query.toString());
  const data = request.result ?? request.previousResult;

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
    {
      key: 'customer', header: 'Khách hàng / Hợp đồng',
      render: (row) => <><span>{row.customerName}</span><span className="pay-sub">{row.contractCode}</span></>,
    },
    { key: 'period', header: 'Kỳ', width: 90, render: (row) => formatPeriod(row.billingPeriod) },
    { key: 'total', header: 'Tổng tiền (₫)', width: 150, align: 'end', render: (row) => formatMoney(row.totalAmount) },
    {
      key: 'volume', header: 'Sản lượng', width: 150,
      render: (row) => <>
        <span>Phiên bản {row.volumeRevision}</span>
        {row.latestVolumeRevision !== null && row.latestVolumeRevision !== row.volumeRevision &&
          <span className="pay-note">Đã có phiên bản {row.latestVolumeRevision}</span>}
      </>,
    },
    { key: 'status', header: 'Trạng thái', width: 140, render: (row) => <PaymentStatusBadge status={row.status} /> },
    { key: 'updated', header: 'Cập nhật', width: 140, render: (row) => formatDateTime(row.updatedAt) },
  ];

  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Bảng thanh toán" />
      <div className="page-header">
        <div className="page-header__title">
          <h1>Bảng thanh toán</h1>
          <p>Bảng thanh toán theo hợp đồng và kỳ, lập từ sản lượng đã khóa và bảng giá có hiệu lực.</p>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.paymentLookup} variant="secondary">Tra cứu và theo dõi</ButtonLink>
          {can('payments.create') && <ButtonLink to={ROUTES.paymentCreate}>+ Lập bảng thanh toán</ButtonLink>}
        </div>
      </div>

      <div className="profile-tabs" role="tablist" aria-label="Nhóm bảng thanh toán">
        {TABS.map(([key, label]) => (
          <button key={key} type="button" role="tab" aria-selected={tab === key}
            className={tab === key ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
            onClick={() => update({ tab: key === 'all' ? '' : key })}>
            {label}
            {data && <span className="profile-tabs__count">{data.counts[key]}</span>}
          </button>
        ))}
      </div>

      <form className="pay-filters" role="search" onSubmit={search}>
        <label className="pay-filters__search">
          <Icon name="search" />
          <span className="visually-hidden">Từ khóa</span>
          <input type="search" value={draft} maxLength={100} placeholder="Tìm theo mã bảng, khách hàng hoặc hợp đồng"
            onChange={(event) => setDraft(event.target.value)} />
        </label>
        <Button type="submit" variant="secondary">Tìm kiếm</Button>
      </form>

      {request.error && (
        <Alert tone="danger" title="Không tải được danh sách" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}

      <div className={request.pending ? 'is-busy' : undefined} aria-busy={request.pending}>
        <DataTable columns={columns} rows={data?.items ?? []} rowKey={(row) => row.id}
          emptyText={request.pending ? 'Đang tải dữ liệu…' : 'Chưa có bảng thanh toán phù hợp.'} />
      </div>
      {data && data.total > 0 && (
        <Pagination page={page} total={data.total} size={pageSize} unit="bảng thanh toán" disabled={request.pending}
          onPageChange={(next) => update({ page: String(next) })}
          onSizeChange={(size) => update({ pageSize: String(size), page: '' })} />
      )}
    </div>
  );
}
