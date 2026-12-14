import { Link, useSearchParams } from 'react-router-dom';
import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { DataTable, type Column, type TableSort } from '@/components/data-table/DataTable';
import { CheckboxFilter, ListFilters } from '@/components/data-table/ListFilters';
import { sortRows } from '@/components/data-table/sortRows';
import { Icon } from '@/components/icon/Icon';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentCard, PaymentStatusBadge } from '../components/PaymentParts';
import type { PaymentApprovalInboxItem } from '../types/payment';
import { formatMoney, PAYMENT_DECISION_LABEL, PAYMENT_STATUS, paymentStepDepartment } from '../utils/paymentFormat';
import '@/features/customers/pages/CustomerRecords.css';

/**
 * SYS-PAY-05 · Hộp công việc phê duyệt bảng thanh toán theo người được phân công chính thức (Frame 05.1).
 */
export function PaymentApprovalInboxPage({ embedded = false }: { embedded?: boolean }) {
  const [params, setParams] = useSearchParams();
  const done = params.get('tab') === 'done';
  const [search, setSearch] = useState('');
  const [statuses, setStatuses] = useState<string[]>([]);
  const [sort, setSort] = useState<TableSort>();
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
      header: 'Khách hàng',
      render: (row) => row.customerName,
    },
    { key: 'contract', header: 'Hợp đồng', width: 136, render: row => row.contractCode },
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
      render: (row) => {
        const dept = paymentStepDepartment({ department: row.stepDepartment, name: row.stepName });
        return dept === 'KTOAN' ? `Kế toán · ${row.stepName}` : `Ban Giám đốc · ${row.stepName}`;
      },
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
      : [{ key: 'status', header: 'Trạng thái', width: 140, render: (row: PaymentApprovalInboxItem) => <PaymentStatusBadge status={row.statementStatus} /> }]),
    {
      key: 'time',
      header: done ? 'Xử lý lúc' : 'Giao lúc',
      width: 130,
      render: (row) => formatDateTime((done ? row.decidedAt : row.assignedAt) ?? row.submittedAt),
    },
  ];

  const keyword = search.trim().toLocaleLowerCase('vi');
  const rows = (request.result?.items ?? []).filter(row =>
    (!statuses.length || statuses.includes(row.statementStatus)) &&
    [row.code, row.contractCode, row.customerName].some(value => value.toLocaleLowerCase('vi').includes(keyword)));
  const ordered = sortRows(rows, sort, {
    code: row => row.code, customer: row => row.customerName, contract: row => row.contractCode,
    period: row => row.billingPeriod, total: row => row.totalAmount, step: row => row.stepOrder,
    status: row => row.statementStatus, decision: row => row.decision, time: row => (done ? row.decidedAt : row.assignedAt) ?? row.submittedAt,
  });
  const cardTitle = `${rows.length} ${done ? 'bảng đã xử lý' : 'bảng chờ duyệt'}`;

  return (
    <div className="pay-page pay-workflow pay-inbox">
      {!embedded && <div className="page-header">
        <div className="page-header__title">
          <h1>Duyệt thanh toán</h1>
        </div>
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" disabled={request.pending} onClick={request.retry}><Icon name="refresh" size={16} /></Button>
      </div>}

      <ListFilters search={<input className="price-input" type="search" aria-label="Tìm bảng thanh toán"
        placeholder="Tìm mã bảng, khách hàng hoặc hợp đồng" value={search} onChange={event => setSearch(event.target.value)} />}>
        <CheckboxFilter label="Trạng thái" value={statuses} onChange={setStatuses}
          options={Object.entries(PAYMENT_STATUS).map(([value, status]) => ({ value, label: status.label }))} />
      </ListFilters>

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
        <DataTable openRowLink
          columns={columns}
          key={JSON.stringify([done, keyword, statuses])}
          rows={ordered}
          sort={sort} onSort={setSort} sortableKeys={columns.map(column => column.key)}
          paginationUnit="bảng"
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
