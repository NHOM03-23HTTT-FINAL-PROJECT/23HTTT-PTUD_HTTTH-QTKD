import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useResource } from '@/hooks/useResource';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { PaymentFacts, PaymentStatusBadge } from '@/features/payments/components/PaymentParts';
import { ActivityTimeline, DetailLayout, DetailTabs, RequestState, WorkflowCard, WorkflowHeader, WorkflowTable } from '@/components/workflow/WorkflowUi';
import { formatMoney } from '@/features/payments/utils/paymentFormat';
import { priceLookupApi, type PriceLookupHistory, type PriceLookupLine } from '../api/priceLookupApi';
import { PRICE_LIST_STATUS_BADGE, priceLookupError, statusLabel } from '../utils/priceListPresentation';
import { priceColumns, priceRange, priceVersionColumn } from './PriceLookupPage';

const baseLines: Column<PriceLookupLine>[] = [
  { key: 'service', header: 'Dịch vụ / Khu vực', render: (row) => <span className="sprint-cell"><strong>{row.service}</strong><span className="sprint-subline">{row.area ?? '—'}</span></span> },
  { key: 'price', header: 'Đơn giá', align: 'end', width: 150, render: (row) => <span className="sprint-cell price-detail__amount"><strong>{formatMoney(row.unitPrice)}</strong><span className="sprint-subline">₫ / {row.unit}</span></span> },
  { key: 'vat', header: 'VAT', align: 'end', width: 80, render: (row) => `${row.taxRate}%` },
];
const appliedColumn: Column<PriceLookupLine> = { key: 'period', header: 'Áp dụng thực tế', width: 200, render: (row) => priceRange(row.appliedFrom, row.appliedTo) };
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
const eventIcons: Record<string, IconName> = {
  PRICE_UPDATED: 'edit', PRICE_CANCELLED: 'x-circle', PRICE_CUSTOMER_RESPONSE: 'user', PRICE_SUBMITTED: 'arrow-right',
  PRICE_APPROVED: 'check', PRICE_EFFECTIVE: 'check', PriceListCancelled: 'bell', PriceListOfficial: 'bell',
  PriceListCustomer: 'mail', PriceListAccounting: 'mail',
};

export function PriceLookupHistoryPage() {
  const code = useParams().code ?? '';
  const { can } = useAuth();
  const [tab, setTab] = useState('lines');
  const request = useResource((signal) => priceLookupApi.history(code, signal), code, priceLookupError);
  const data = request.result;
  const selected = data?.selected;
  const ranges = new Set(selected?.lines.map((line) => priceRange(line.appliedFrom, line.appliedTo)));
  const sharedRange = ranges.size === 1 ? [...ranges][0] : null;
  const tabs = data ? [
    { key: 'lines', label: 'Chi tiết đơn giá', count: data.selected.lines.length },
    { key: 'versions', label: 'Phiên bản', count: data.versions.length },
    ...(can('payments.view') ? [{ key: 'payments', label: 'Bảng thanh toán', count: data.payments.length }] : []),
  ] : [];
  return <div className="sprint-page">
    <WorkflowHeader parent={ROUTES.priceLookup} section="Bảng giá" current="Chi tiết bảng giá" title={code}
      badges={selected && <>
        <StatusBadge label={statusLabel(selected.status)} tone={PRICE_LIST_STATUS_BADGE[selected.status]?.tone} />
        <StatusBadge label={`Phiên bản ${String(selected.version).padStart(2, '0')}`} tone="neutral" />
      </>}
      actions={<ButtonLink to={ROUTES.priceLookup} variant="secondary">Về tra cứu</ButtonLink>} />
    <RequestState {...request} />
    {data && selected && <DetailLayout
      main={<>
        <WorkflowCard title="Thông tin chung">
          <PaymentFacts columns={2} values={[
            [ 'Khách hàng', can('customers.view') ? <Link className="sprint-link" to={ROUTES.customerDetail(selected.customer)}>{selected.customer}</Link> : selected.customer ],
            [ 'Hợp đồng', can('contracts.view') ? <Link className="sprint-link" to={ROUTES.contractDetail(selected.contract)}>{selected.contract}</Link> : selected.contract ],
            [ 'Hiệu lực dự kiến', priceRange(selected.effectiveFrom, selected.effectiveTo) ],
            [ 'Áp dụng thực tế', priceRange(selected.appliedFrom, selected.appliedTo) ]]} />
        </WorkflowCard>
        <WorkflowCard title="Chi tiết bảng giá">
          <DetailTabs label="Nội dung bảng giá" tabs={tabs} active={tab} onChange={setTab} />
          {tab === 'lines' && <>
            <div className="detail-panel__head"><h3>Đơn giá dịch vụ</h3><span>{selected.lines.length} dịch vụ · VND</span></div>
            <WorkflowTable label="Đơn giá dịch vụ" columns={sharedRange ? baseLines : [...baseLines, appliedColumn]} rows={selected.lines}
              rowKey={(row) => `${row.serviceId}:${row.areaId ?? ''}`} emptyText="Chưa có dòng giá." />
            {sharedRange && sharedRange !== '—' && <p className="detail-note"><Icon name="clock" size={16} />
              Áp dụng thực tế: {sharedRange} cho cả {selected.lines.length} dịch vụ.</p>}
          </>}
          {tab === 'versions' && <WorkflowTable label="Chuỗi phiên bản"
            columns={[priceColumns[0], priceVersionColumn, ...priceColumns.filter(({ key }) => ['from', 'to', 'status'].includes(key))]} rows={data.versions}
            rowKey={(row) => row.id} rowClassName={(row) => row.id === selected.id ? 'sprint-selected-row' : undefined} emptyText="Chưa có phiên bản." />}
          {tab === 'payments' && <WorkflowTable label="Bảng thanh toán đã dùng bảng giá" columns={payments} rows={data.payments}
            rowKey={(row) => row.id} emptyText="Không có bảng thanh toán trong phạm vi của bạn." />}
        </WorkflowCard>
      </>}
      side={<WorkflowCard title="Lịch sử xử lý">
        <ActivityTimeline items={data.activity.map((event) => ({
          at: event.at, title: events[event.action] ?? event.action, actor: event.actor, icon: eventIcons[event.action] ?? 'edit', note: event.note,
          change: (event.before || event.after) ? `${event.before ? statusLabel(event.before) : '—'} → ${event.after ? statusLabel(event.after) : '—'}` : undefined,
        }))} />
      </WorkflowCard>} />}
  </div>;
}
