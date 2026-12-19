import { ListFilters } from '@/components/data-table/ListFilters';
import { useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import type { PaymentVolumeRow, PaymentVolumeTab } from '../types/payment';
import { VOLUME_STATUS } from '../utils/paymentFormat';
import '../components/Payments.css';
import '@/features/customers/pages/CustomerRecords.css';
import '@/features/outputs/components/outputWorkspace.css';

const TABS: [PaymentVolumeTab, string][] = [['pending', 'Chờ xác nhận'], ['done', 'Đã xử lý']];

export function VolumeQueuePage() {
  const [params, setParams] = useSearchParams();
  const tab: PaymentVolumeTab = params.get('tab') === 'done' ? 'done' : 'pending';
  const page = Number(params.get('page')) || 1;
  const pageSize = 10;
  const [draft, setDraft] = useState(params.get('search') ?? '');
  const query = new URLSearchParams({ tab, page: String(page), pageSize: String(pageSize) });
  if (params.get('search')) query.set('search', params.get('search')!);
  const request = useOutputRequest((signal) => paymentsApi.volumeQueue(query, signal), query.toString());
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

  const columns: Column<PaymentVolumeRow>[] = [
    { key: 'code', header: 'Mã bảng', width: 130, render: (row) => <Link to={ROUTES.volumeReview(row.code)}><strong>{row.code}</strong></Link> },
    {
      key: 'customer', header: 'Khách hàng / Hợp đồng',
      render: (row) => <><span>{row.customerName}</span><span className="pay-sub">{row.contractCode}</span></>,
    },
    { key: 'period', header: 'Kỳ', width: 90, render: (row) => formatPeriod(row.billingPeriod) },
    { key: 'revision', header: 'Sản lượng', width: 110, render: (row) => `Phiên bản ${row.revision}` },
    {
      key: 'requested', header: 'Kế toán gửi', width: 160,
      render: (row) => <><span>{row.requestedBy ?? '—'}</span><span className="pay-sub">{row.requestedAt ? formatDateTime(row.requestedAt) : ''}</span></>,
    },
    { key: 'status', header: 'Kết quả', width: 150, render: (row) => <StatusBadge {...VOLUME_STATUS[row.status]} /> },
    {
      key: 'acted', header: 'Người xử lý', width: 160,
      render: (row) => row.actorName
        ? <><span>{row.actorName}</span><span className="pay-sub">{row.actedAt ? formatDateTime(row.actedAt) : ''}</span></>
        : '—',
    },
  ];

  return (
    <div className="pay-page">
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Sản lượng</span>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">Chờ xác nhận sản lượng</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Chờ xác nhận sản lượng</h1>
        </div>
      </div>

      <div className="profile-tabs" role="tablist" aria-label="Nhóm yêu cầu xác nhận sản lượng">
        {TABS.map(([key, label]) => (
          <button key={key} type="button" role="tab" aria-selected={tab === key}
            className={tab === key ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
            onClick={() => update({ tab: key === 'pending' ? '' : key })}>
            {label}
            {data && <span className="profile-tabs__count">{data[key]}</span>}
          </button>
        ))}
      </div>

      <ListFilters onSearch={search} search={
        <label className="pay-filters__search">
          <Icon name="search" />
          <span className="visually-hidden">Từ khóa</span>
          <input type="search" value={draft} maxLength={100} placeholder="Tìm theo mã bảng, khách hàng hoặc hợp đồng"
            onChange={(event) => setDraft(event.target.value)} />
        </label>
      }>

      </ListFilters>

      {request.error && (
        <Alert tone="danger" title="Không tải được danh sách" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}

      <section className={request.pending ? 'pay-card is-busy' : 'pay-card'} aria-busy={request.pending}>
        {data && <div className="pay-card__header"><h2>{data.total} yêu cầu</h2></div>}
        <DataTable openRowLink paginate={false} columns={columns} rows={data?.items ?? []} rowKey={(row) => row.code}
          emptyText={request.pending ? 'Đang tải dữ liệu…' : tab === 'pending' ? 'Không có yêu cầu chờ xác nhận.' : 'Chưa có yêu cầu đã xử lý.'} />
      {data && data.total > 0 && (
        <Pagination page={page} total={data.total} size={pageSize} unit="yêu cầu" disabled={request.pending}
          onPageChange={(next) => update({ page: String(next) })}
          onSizeChange={(size) => update({ pageSize: String(size), page: '' })} />
      )}
      </section>
    </div>
  );
}
