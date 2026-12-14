import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ContractCrumbs } from '@/features/contracts/components/ContractOrigin';
import { formatDateTime } from '@/utils/format';
import type { PaymentDetail, PaymentStatus } from '../types/payment';
import { formatMoney, formatQuantity, formatTaxRate, PAYMENT_STATUS, PAYMENT_STEPS, VOLUME_STATUS } from '../utils/paymentFormat';
import './Payments.css';

export function PaymentBreadcrumb({ current, code, contract }: { current: string; code?: string; contract?: string }) {
  if (contract && code) return (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <ContractCrumbs code={contract} />
      <span className="breadcrumb__current" aria-current="page">{code}</span>
    </nav>
  );
  return (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <span>Thanh toán</span>
      <span className="breadcrumb__separator">/</span>
      {code ? <Link to={ROUTES.payments}>{current}</Link> : <span className="breadcrumb__current" aria-current="page">{current}</span>}
      {code && <><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">{code}</span></>}
    </nav>
  );
}

export function PaymentStatusBadge({ status }: { status: PaymentStatus }) {
  const { label, tone } = PAYMENT_STATUS[status];
  return <StatusBadge label={label} tone={tone} />;
}

export function PaymentSteps({ status }: { status: PaymentStatus }) {
  const stepStatus: PaymentStatus = status === 'Rejected' || status === 'Revision' ? 'Submitted' : status;
  const current = PAYMENT_STEPS.indexOf(stepStatus);
  return (
    <ol className="pay-steps" aria-label="Tiến trình bảng thanh toán">
      {PAYMENT_STEPS.map((step, index) => {
        const state = current >= 0 && index < current ? 'done' : index === current ? 'current' : 'todo';
        return (
          <li key={step} className={`pay-steps__item pay-steps__item--${state}`} aria-current={state === 'current' ? 'step' : undefined}>
            <span className="pay-steps__dot">{state === 'done' ? <Icon name="check" /> : index + 1}</span>
            <span className="pay-steps__label">{PAYMENT_STATUS[step].label}</span>
          </li>
        );
      })}
    </ol>
  );
}

export function PaymentCard({ title, subtitle, className, children }: {
  title: string;
  subtitle?: string;
  className?: string;
  children: ReactNode;
}) {
  return (
    <section className={className ? `pay-card ${className}` : 'pay-card'}>
      <header className="pay-card__header">
        <h2>{title}</h2>
        {subtitle && <p>{subtitle}</p>}
      </header>
      {children}
    </section>
  );
}

export function PaymentFacts({ values, rows, stack }: { values: [string, ReactNode][]; rows?: boolean; stack?: boolean }) {
  return (
    <dl className={rows ? 'pay-facts pay-facts--rows' : stack ? 'pay-facts pay-facts--stack' : 'pay-facts'}>
      {values.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value ?? '—'}</dd></div>)}
    </dl>
  );
}

export type PaymentTableLine = {
  key: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number | null;
  amount?: number;
  taxRate?: number;
  taxAmount?: number;
  changed?: boolean;
  flagged?: boolean;
};

export function PaymentLinesTable({ lines, withAmount }: { lines: PaymentTableLine[]; withAmount: boolean }) {
  const columns: Column<PaymentTableLine>[] = [
    { key: 'service', header: 'Dịch vụ', render: (l) => l.serviceName },
    { key: 'area', header: 'Khu vực', width: 130, render: (l) => l.areaCode ?? '—' },
    { key: 'unit', header: 'Đơn vị', width: 90, render: (l) => l.unit },
    { key: 'quantity', header: 'Sản lượng tính phí', width: 140, align: 'end', render: (l) => formatQuantity(l.quantity) },
    {
      key: 'price', header: 'Đơn giá (₫)', width: 130, align: 'end',
      render: (l) => l.unitPrice === null ? <span className="pay-missing">Chưa có đơn giá</span> : formatMoney(l.unitPrice),
    },
    ...(withAmount ? [
      { key: 'amount', header: 'Thành tiền (₫)', width: 150, align: 'end' as const, render: (l: PaymentTableLine) => l.amount === undefined ? '—' : formatMoney(l.amount) },
      { key: 'taxRate', header: 'Thuế suất', width: 100, align: 'end' as const, render: (l: PaymentTableLine) => l.taxRate === undefined ? '—' : formatTaxRate(l.taxRate) },
      { key: 'tax', header: 'Tiền thuế (₫)', width: 140, align: 'end' as const, render: (l: PaymentTableLine) => l.taxAmount === undefined ? '—' : formatMoney(l.taxAmount) },
    ] : []),
  ];
  return (
    <DataTable columns={columns} rows={lines} rowKey={(l) => l.key} emptyText="Kỳ sản lượng chưa có dòng nào."
      rowClassName={(l) => l.unitPrice === null || l.flagged ? 'pay-row--danger' : l.changed ? 'pay-row--warning' : undefined} />
  );
}

export function PaymentTotals({ subtotal, tax, total }: { subtotal: number; tax: number; total: number }) {
  return (
    <dl className="pay-totals">
      <div><dt>Cộng tiền dịch vụ</dt><dd>{formatMoney(subtotal)} ₫</dd></div>
      <div><dt>Thuế GTGT</dt><dd>{formatMoney(tax)} ₫</dd></div>
      <div className="pay-totals__grand"><dt>Tổng tiền thanh toán</dt><dd>{formatMoney(total)} ₫</dd></div>
    </dl>
  );
}

export function PaymentChecklist({ items }: { items: { code: string; message: string; passed: boolean }[] }) {
  return (
    <ul className="pay-checks">
      {items.map((item) => (
        <li key={item.code} className={item.passed ? 'pay-check pay-check--pass' : 'pay-check pay-check--fail'}>
          <span className="pay-check__mark"><Icon name={item.passed ? 'check' : 'alert'} size={12} /></span>
          <span>{item.message}</span>
        </li>
      ))}
    </ul>
  );
}

/** Thẻ "Đối soát": sản lượng do Phòng Khai thác xác nhận; đơn giá và xác nhận của khách hàng thuộc bước sau. */
export function PaymentReconciliationCard({ reconciliation }: { reconciliation: PaymentDetail['reconciliation'] }) {
  const { volume, priceConfirmedAt, priceMismatch, sentToCustomerAt, customerResult } = reconciliation;
  const volumeNote = !volume ? 'Chưa gửi'
    : volume.status === 'Pending' || volume.status === 'Stale'
      ? `Gửi bởi ${volume.requestedBy ?? '—'}${volume.requestedAt ? ` · ${formatDateTime(volume.requestedAt)}` : ''}`
      : `${volume.actorName ?? '—'}${volume.actedAt ? ` · ${formatDateTime(volume.actedAt)}` : ''} · phiên bản ${volume.revision}`;
  const rows: [string, string, ReactNode][] = [
    ['Sản lượng (Phòng Khai thác)', volumeNote, <StatusBadge {...(volume ? VOLUME_STATUS[volume.status] : { label: 'Chưa gửi' })} />],
    ['Đơn giá', priceConfirmedAt ? formatDateTime(priceConfirmedAt) : '—',
      <StatusBadge {...(priceConfirmedAt ? { label: 'Khớp', tone: 'success' as const }
        : priceMismatch ? { label: 'Không khớp', tone: 'danger' as const } : { label: 'Chưa đối chiếu' })} />],
    ['Khách hàng xác nhận số liệu', sentToCustomerAt ? `Gửi ${formatDateTime(sentToCustomerAt)}` : '—',
      <StatusBadge {...(customerResult === 'Agreed' ? { label: 'Đồng ý', tone: 'success' as const }
        : customerResult === 'Disagreed' ? { label: 'Chưa đồng ý', tone: 'danger' as const }
        : sentToCustomerAt ? { label: 'Chờ phản hồi', tone: 'warning' as const } : { label: 'Chưa gửi' })} />],
  ];
  return (
    <PaymentCard title="Đối soát">
      <ul className="pay-recon">
        {rows.map(([title, note, badge]) => (
          <li key={title}><div><strong>{title}</strong><span className="pay-sub">{note}</span></div>{badge}</li>
        ))}
      </ul>
    </PaymentCard>
  );
}
