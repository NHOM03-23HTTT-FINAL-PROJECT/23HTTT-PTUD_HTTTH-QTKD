import { useEffect, useState } from 'react';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { customersApi } from '@/features/customers/api/customersApi';
import type { Customer } from '@/features/customers/types/customer';
import { formatDateTime } from '@/utils/format';
import { contractsApi } from '../api/contractsApi';
import { ContractActionError, type LockedVolumePeriod, type RenewalStatus } from '../types/contract';
import { RENEWAL_BADGE } from '../utils/contractStatus';

type VolumeRow = { period: string; lockedAt: string; service: string; unit: string; quantity: number };

const VOLUME_COLUMNS: Column<VolumeRow>[] = [
  { key: 'period', header: 'Kỳ', width: 90, render: (row) => row.period.split('-').reverse().join('/') },
  { key: 'service', header: 'Dịch vụ', render: (row) => row.service },
  { key: 'unit', header: 'Đơn vị', width: 100, render: (row) => row.unit },
  { key: 'quantity', header: 'Số lượng', width: 110, align: 'end', render: (row) => row.quantity.toLocaleString('vi-VN') },
  { key: 'lockedAt', header: 'Chốt lúc', width: 150, render: (row) => formatDateTime(row.lockedAt) },
];

type VolumeLoad =
  | { kind: 'loading' | 'forbidden' | 'error' }
  | { kind: 'ok'; periods: LockedVolumePeriod[] };

export function ContractPerformance({ code }: { code: string }) {
  const [load, setLoad] = useState<VolumeLoad>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    let active = true;
    setLoad({ kind: 'loading' });
    contractsApi
      .lockedVolumes(code)
      .then(({ periods }) => active && setLoad({ kind: 'ok', periods }))
      .catch((error) => active && setLoad({ kind: error instanceof ContractActionError && error.code === 'FORBIDDEN' ? 'forbidden' : 'error' }));
    return () => {
      active = false;
    };
  }, [code, retry]);

  return (
    <section className="contract-card contract-section">
      <h2>Tình hình thực hiện</h2>
      <h3>Sản lượng · các kỳ đã khóa (bản chốt mới nhất)</h3>
      {load.kind === 'loading' && <p className="contract-loading" role="status">Đang tải sản lượng…</p>}
      {load.kind === 'forbidden' && <p className="side-card__subtitle">Bạn không có quyền xem.</p>}
      {load.kind === 'error' && (
        <Alert tone="danger" title="Không tải được sản lượng" action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>
          Các thông tin khác của hợp đồng vẫn hiển thị.
        </Alert>
      )}
      {load.kind === 'ok' && (load.periods.length === 0
        ? <p className="side-card__subtitle">Chưa có sản lượng đã khóa.</p>
        : <DataTable
            columns={VOLUME_COLUMNS}
            rows={load.periods.flatMap((p) => p.lines.map((line) => ({ ...line, period: p.billingPeriod, lockedAt: p.lockedAt })))}
            rowKey={(row) => JSON.stringify([row.period, row.service, row.unit])}
          />)}
      <h3>Công nợ</h3>
      <p className="side-card__subtitle">Chưa có nguồn dữ liệu công nợ.</p>
    </section>
  );
}

export function CustomerContactCard({ customerCode }: { customerCode: string }) {
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [failed, setFailed] = useState(false);
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    let active = true;
    setFailed(false);
    customersApi
      .getCustomer(customerCode)
      .then((result) => active && setCustomer(result ?? null))
      .catch(() => active && setFailed(true));
    return () => {
      active = false;
    };
  }, [customerCode, retry]);

  if (!customer && !failed) return null;
  return (
    <section className="side-card">
      <h2 className="side-card__title">Liên hệ khách hàng</h2>
      {failed || !customer ? (
        <p className="side-card__subtitle">
          Chưa tải được thông tin liên hệ.{' '}
          <button type="button" className="contract-link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>
        </p>
      ) : (
        [
          ['Người liên hệ', [customer.contactName, customer.contactTitle].filter(Boolean).join(' · ')],
          ['Số điện thoại', customer.phone],
          ['Email', customer.email],
        ].map(([label, value]) => (
          <div key={label} className="side-card__item">
            <span className="side-card__label">{label}</span>
            <span className="side-card__value">{value || 'Chưa có'}</span>
          </div>
        ))
      )}
    </section>
  );
}

/** Shown only while the contract is in the expiring list; stays hidden otherwise. */
export function RenewalBadge({ code }: { code: string }) {
  const [status, setStatus] = useState<RenewalStatus | null>(null);
  useEffect(() => {
    let active = true;
    contractsApi
      .list({ query: { documentType: 'contract', keyword: code, status: 'expiring', areaCode: '', contractType: '', page: 1, size: 10 }, variant: 'all' })
      .then((result) => active && setStatus(result.items.find((item) => item.code === code)?.renewalStatus ?? null))
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [code]);
  return status && <StatusBadge {...RENEWAL_BADGE[status]} />;
}
