import { useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { DateInput } from '@/components/form/DateInput';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import type { Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { RequestState, WorkflowCard, WorkflowHeader, WorkflowTable } from '@/features/payments/components/WorkflowUi';
import { formatMoney } from '@/features/payments/utils/paymentFormat';
import { formatDate } from '@/utils/format';
import { priceLookupApi, type PriceCoverage, type PriceLookupRow } from '../api/priceLookupApi';
import { PRICE_LIST_STATUS_BADGE, statusLabel } from '../utils/priceListPresentation';

const statuses = ['Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected', 'Approved', 'Effective', 'Expired', 'Superseded', 'Cancelled'];
const fields = ['customer', 'contract', 'serviceId', 'areaId', 'serviceGroup', 'status', 'from', 'to'] as const;

export const priceRange = (from: string | null, to: string | null) =>
  from && to ? (from === to ? formatDate(from) : `${formatDate(from)} – ${formatDate(to)}`) : '—';

const historyLink = (code: string) => <Link className="sprint-link" to={ROUTES.priceListHistory(code)}>{code}</Link>;
export const priceColumns: Column<PriceLookupRow>[] = [
  { key: 'code', header: 'Mã bảng giá', render: ({ code, version }) => <span className="sprint-cell">{historyLink(code)}<span className="sprint-subline">Phiên bản {version}</span></span> },
  { key: 'contract', header: 'Khách hàng / Hợp đồng', render: (row) => <span className="sprint-cell">{row.customer}<span className="sprint-subline">{row.contract}</span></span> },
  { key: 'scope', header: 'Phạm vi áp dụng', render: (row) => {
    const services = [...new Set(row.lines.map((line) => line.service))];
    const areas = [...new Set(row.lines.flatMap((line) => line.area ? [line.area] : []))];
    return <span className="sprint-cell">{services.join(', ') || '—'}{areas.length > 0 && <span className="sprint-subline">{areas.join(', ')}</span>}</span>;
  } },
  { key: 'applied', header: 'Áp dụng thực tế', render: (row) => priceRange(row.appliedFrom, row.appliedTo) },
  { key: 'status', header: 'Trạng thái', render: (row) => <StatusBadge label={statusLabel(row.status)} tone={PRICE_LIST_STATUS_BADGE[row.status]?.tone} /> },
];

const coverageColumns: Column<PriceCoverage>[] = [
  { key: 'scope', header: 'Dịch vụ / Khu vực', render: ({ scope }) => <span className="sprint-cell"><strong>{scope.service}</strong>
    <span className="sprint-subline">{[scope.contract, scope.area].filter(Boolean).join(' · ')}</span></span> },
  { key: 'period', header: 'Khoảng tra cứu', render: (item) => priceRange(item.from, item.to) },
  { key: 'status', header: 'Kết quả', render: (item) => {
    if (item.status === 'Gap') return <span className="sprint-cell"><StatusBadge label="Chưa có giá" tone="warning" /><span className="sprint-subline">Liên hệ Phòng Kinh doanh</span></span>;
    if (item.status === 'Overlap') return <span className="sprint-cell"><StatusBadge label="Trùng giá" tone="danger" /><span className="sprint-subline">Chờ xác minh bảng giá</span></span>;
    return <StatusBadge label="Có giá áp dụng" tone="success" />;
  } },
  { key: 'rates', header: 'Đơn giá và thuế suất', render: (item) => item.prices.length === 0 ? '—' : <ul className="sprint-rate-list">
    {item.prices.map((price, index) => <li key={`${price.code}-${price.from}-${index}`}>{historyLink(price.code)} · v{price.version}
      <span className="sprint-subline">{formatMoney(price.unitPrice)} ₫ / {price.unit} · Thuế {price.taxRate}%</span></li>)}
  </ul> },
];

export function PriceLookupPage() {
  const { user } = useAuth();
  const canOpenPriceLists = user != null && user.primaryRole.code !== 'TP_KTOAN';
  const [params, setParams] = useSearchParams();
  const [validation, setValidation] = useState('');
  const coverage = params.get('view') === 'coverage';
  const q = new URLSearchParams();
  for (const field of fields) {
    const value = params.get(field);
    if (value) q.set(field, value);
  }
  const formKey = q.toString();
  const rawPage = Number(params.get('page'));
  const page = Number.isInteger(rawPage) && rawPage > 0 && rawPage <= 100000 ? rawPage : 1;
  q.set('page', String(page));
  const options = useOutputRequest(priceLookupApi.options);
  const request = useOutputRequest(async (signal) => coverage
    ? { coverage: await priceLookupApi.coverage(q.toString(), signal) }
    : { list: await priceLookupApi.list(q.toString(), signal) }, `${coverage}:${q}`);

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const mode = (event.nativeEvent as SubmitEvent).submitter?.getAttribute('value') ?? 'list';
    const data = new FormData(event.currentTarget);
    const next = new URLSearchParams();
    for (const field of fields) {
      const value = String(data.get(field) ?? '').trim();
      if (value) next.set(field, value);
    }
    if (next.has('from') && next.has('to') && next.get('from')! > next.get('to')!) {
      setValidation('Ngày kết thúc phải từ ngày bắt đầu trở đi.');
      return;
    }
    if (mode === 'coverage' && (!next.has('from') || (!next.has('customer') && !next.has('contract')))) {
      setValidation('Nhập mã khách hàng hoặc mã hợp đồng và ngày cần tra. Để trống ngày kết thúc nếu chỉ tra một ngày.');
      return;
    }
    setValidation('');
    if (mode === 'coverage') next.set('view', 'coverage');
    setParams(next);
  }

  const list = request.result?.list;
  const periods = request.result?.coverage;
  return <div className="sprint-page">
    <WorkflowHeader parent={canOpenPriceLists ? ROUTES.priceLists : undefined} section="Bảng giá" title="Tra cứu bảng giá"
      subtitle="Tìm bảng giá và đối chiếu đơn giá theo ngày hoặc kỳ tính phí."
      actions={canOpenPriceLists && <ButtonLink to={ROUTES.priceLists} variant="secondary">Danh sách bảng giá</ButtonLink>} />
    <WorkflowCard title="Bộ lọc">
      <form key={formKey} className="sprint-stack" role="search" onSubmit={search}>
        <div className="sprint-fields">
          <label>Mã khách hàng<input name="customer" maxLength={100} defaultValue={params.get('customer') ?? ''} /></label>
          <label>Mã hợp đồng<input name="contract" maxLength={100} defaultValue={params.get('contract') ?? ''} /></label>
          <label>Dịch vụ<select name="serviceId" defaultValue={params.get('serviceId') ?? ''} disabled={options.pending}>
            <option value="">Tất cả</option>
            {options.result?.services.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            {params.has('serviceId') && !options.result?.services.some((item) => item.id === params.get('serviceId'))
              && <option value={params.get('serviceId')!}>Dịch vụ đã chọn</option>}
          </select></label>
          <label>Khu vực<select name="areaId" defaultValue={params.get('areaId') ?? ''} disabled={options.pending}>
            <option value="">Tất cả</option>
            {options.result?.areas.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            {params.has('areaId') && !options.result?.areas.some((item) => item.id === params.get('areaId'))
              && <option value={params.get('areaId')!}>Khu vực đã chọn</option>}
          </select></label>
          <label>Nhóm dịch vụ<select name="serviceGroup" defaultValue={params.get('serviceGroup') ?? ''}>
            <option value="">Tất cả</option><option value="all">Toàn bộ dịch vụ của hợp đồng</option>
          </select></label>
          <label>Trạng thái<select name="status" defaultValue={params.get('status') ?? ''}>
            <option value="">Tất cả</option>{statuses.map((status) => <option key={status} value={status}>{statusLabel(status)}</option>)}
          </select></label>
          <label>Từ ngày<DateInput name="from" type="date" defaultValue={params.get('from') ?? ''} /></label>
          <label>Đến ngày<DateInput name="to" type="date" defaultValue={params.get('to') ?? ''} /></label>
        </div>
        {options.error && <RequestState {...options} />}
        {validation && <Alert tone="warning" title="Kiểm tra điều kiện tra cứu">{validation}</Alert>}
        <div className="sprint-actions sprint-filter-actions">
          <Button type="submit" value="list" variant="secondary">Tìm bảng giá</Button>
          <Button type="submit" value="coverage">Xem đơn giá theo kỳ</Button>
          <Button type="reset" variant="ghost" onClick={() => { setValidation(''); setParams(new URLSearchParams()); }}>Xóa lọc</Button>
        </div>
      </form>
    </WorkflowCard>
    <RequestState {...request} />
    {list && <>
      <WorkflowTable label="Kết quả tra cứu" columns={priceColumns} rows={list.items} rowKey={(row) => row.id} emptyText="Không có bảng giá phù hợp." />
      {list.total > 0 && <Pagination page={page} size={list.pageSize} total={list.total} unit="bảng giá" arrows
        onPageChange={(next) => { const state = new URLSearchParams(params); state.set('page', String(next)); setParams(state); }} />}
    </>}
    {periods && <WorkflowCard title="Đơn giá và thuế suất theo thời gian">
      <WorkflowTable label="Kết quả tra cứu" columns={coverageColumns} rows={periods}
        rowKey={(row) => [row.scope.contractId, row.scope.serviceId, row.scope.areaId, row.from].join(':')}
        emptyText="Không có dịch vụ trong phạm vi tra cứu." />
    </WorkflowCard>}
  </div>;
}
