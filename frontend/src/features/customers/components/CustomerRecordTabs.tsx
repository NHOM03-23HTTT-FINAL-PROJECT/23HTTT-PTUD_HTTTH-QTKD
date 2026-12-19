import { PRICE_LIST_STATUS_BADGE } from '@/features/pricing/utils/priceListPresentation';
import { useState, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Pagination } from '@/components/data-table/Pagination';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, todayIso } from '@/utils/format';
import type { GroupErrorReason, GroupState } from '../hooks/useCustomerRecords';
import type { ContractRecord, PriceListVersion } from '../types/customerRecords';
import { CUSTOMER_PAGE_SIZE } from '../types/customerList';
import {
  CONTRACT_STATUS_LABELS,
  contractBadge,
  contractStatusAt,
  priceApplies,
  type ContractStatusKey,
} from '../utils/customerRecords';

/* ---------- Phần dùng chung ---------- */

function matches(term: string, ...values: (string | null | undefined)[]) {
  const needle = term.trim().toLocaleLowerCase('vi');
  return !needle || values.some(value => value?.toLocaleLowerCase('vi').includes(needle));
}

function SearchField({ value, placeholder, onChange }: { value: string; placeholder: string; onChange: (value: string) => void }) {
  return <InputField label="Tìm kiếm" type="search" value={value} maxLength={100} placeholder={placeholder}
    onChange={event => onChange(event.target.value)} />;
}

function FilterBar({ children, onApply, label }: { children: ReactNode; onApply: () => void; label?: string }) {
  return (
    <form
      className={label ? 'record-filters customer-tab-toolbar' : 'record-filters'}
      aria-label={label}
      onSubmit={(e) => {
        e.preventDefault();
        onApply();
      }}
    >
      {children}
      <Button type="submit" variant="secondary">
        Áp dụng
      </Button>
    </form>
  );
}

/** Một nhóm hồ sơ không tải được: báo đúng nhóm, không coi là rỗng, cho thử lại riêng (06.9). */
export function GroupError({ label, reason, onRetry }: { label: string; reason: GroupErrorReason; onRetry: () => void }) {
  if (reason === 'unavailable') return (
    <Alert tone="info" title={`Chưa kết nối ${label}`}>
      Thông tin này chưa được kết nối với hồ sơ khách hàng. Các phần khác vẫn xem được.
    </Alert>
  );
  if (reason === 'forbidden') return (
    <Alert tone="warning" title={`Chưa thể xem ${label}`}>
      Quyền hiện tại chưa cho phép truy cập nhóm hồ sơ này.
    </Alert>
  );
  return (
    <Alert
      tone="danger"
      title={`Không tải được ${label}`}
      action={
        <button type="button" className="alert__link" onClick={onRetry}>
          Thử lại
        </button>
      }
    >
      Hệ thống chưa truy xuất được nhóm hồ sơ này; đây không phải danh sách rỗng. Các phần khác của hồ sơ vẫn xem được.
    </Alert>
  );
}

function CardHeader({ title, subtitle, action }: { title: string; subtitle?: string; action?: ReactNode }) {
  return (
    <div className="record-card__header">
      <div>
        <h2>{title}</h2>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {action}
    </div>
  );
}

function Loading({ label }: { label: string }) {
  return <p className="record-loading">Đang tải {label}…</p>;
}

/* ---------- Tab Hợp đồng (06.2 / 06.8) ---------- */

type ContractFilters = { date: string; status: 'all' | ContractStatusKey; service: string };

function contractServices(contract: ContractRecord): string[] {
  return contract.services ?? (contract.service ? [contract.service] : []);
}

export function ContractsTab({ state, onRetry }: { state: GroupState<ContractRecord[]>; onRetry: () => void }) {
  const today = todayIso();
  const [draft, setDraft] = useState<ContractFilters>({ date: today, status: 'all', service: 'all' });
  const [applied, setApplied] = useState(draft);
  const navigate = useNavigate();
  const [page, setPage] = useState(1);
  const [term, setTerm] = useState('');

  if (state.status === 'loading') return <Loading label="hợp đồng" />;
  if (state.status === 'error') return <GroupError label="danh sách hợp đồng" reason={state.reason} onRetry={onRetry} />;

  const services = [...new Set(state.data.flatMap(contractServices))];
  const date = applied.date || today;
  const rows = state.data.filter(contract =>
    (applied.status === 'all' || contractStatusAt(contract, date) === applied.status) &&
    (applied.service === 'all' || contractServices(contract).includes(applied.service)) &&
    matches(term, contract.code, contract.contractType, contract.note, ...contractServices(contract)));

  return (
    <>
      <FilterBar label="Lọc hợp đồng" onApply={() => { setApplied(draft); setPage(1); }}>
        <SearchField value={term} placeholder="Mã, loại hợp đồng hoặc dịch vụ" onChange={value => { setTerm(value); setPage(1); }} />
        <InputField label="Thời điểm đối chiếu" type="date" value={draft.date} onChange={event => setDraft({ ...draft, date: event.target.value })} />
        <SelectField label="Trạng thái" placeholder="Tất cả trạng thái"
          options={Object.entries(CONTRACT_STATUS_LABELS).map(([value, label]) => ({ value, label }))}
          value={draft.status === 'all' ? '' : draft.status}
          onChange={value => setDraft({ ...draft, status: (value || 'all') as ContractFilters['status'] })} />
        <SelectField label="Dịch vụ" placeholder="Tất cả dịch vụ"
          options={services.map(service => ({ value: service, label: service }))}
          value={draft.service === 'all' ? '' : draft.service}
          onChange={value => setDraft({ ...draft, service: value || 'all' })} />
      </FilterBar>
      <section className="customer-card">
      <CardHeader title="Hợp đồng" />
      {rows.length === 0 ? <p className="customer-contact-empty">Không có hợp đồng phù hợp.</p> : <div className="customer-table-scroll">
        <table className="record-table">
          <thead><tr>
            <th scope="col">Mã hợp đồng</th><th scope="col">Loại hợp đồng</th><th scope="col">Dịch vụ</th>
            <th scope="col">Bắt đầu</th><th scope="col">Kết thúc</th><th scope="col">Trạng thái</th>
          </tr></thead>
          <tbody>{rows.slice((page - 1) * CUSTOMER_PAGE_SIZE, page * CUSTOMER_PAGE_SIZE).map(contract => {
            const items = contractServices(contract);
            return <tr key={contract.code} className="record-table__row--link" onClick={() => navigate(ROUTES.contractDetail(contract.code))}>
              <td><Link className="record-table__code" to={ROUTES.contractDetail(contract.code)} onClick={event => event.stopPropagation()}>{contract.code}</Link></td>
              <td>{contract.contractType || '—'}</td><td>{items.length} dịch vụ</td>
              <td>{formatDate(contract.start)}</td><td>{formatDate(contract.end)}</td><td><StatusBadge {...contractBadge(contract, date)} /></td>
            </tr>;
          })}</tbody>
        </table>
      </div>}
      {rows.length > 0 && <Pagination page={page} total={rows.length} size={CUSTOMER_PAGE_SIZE} arrows unit="hợp đồng"
        onPageChange={setPage} />}
      </section>
    </>
  );
}

export function PriceListsTab({ state, onRetry }: { state: GroupState<PriceListVersion[]>; onRetry: () => void }) {
  const [mode, setMode] = useState<'all' | 'applied'>('all');
  const [date, setDate] = useState(todayIso);
  const [service, setService] = useState('');
  const [contract, setContract] = useState('');
  const navigate = useNavigate();
  const [page, setPage] = useState(1);
  const [term, setTerm] = useState('');

  if (state.status === 'loading') return <Loading label="bảng giá" />;
  if (state.status === 'error') return <GroupError label="bảng giá" reason={state.reason} onRetry={onRetry} />;

  const services = [...new Set(state.data.flatMap(version => version.items.map(item => item.name)))];
  const contracts = [...new Set(state.data.flatMap(version => version.contractCode ? [version.contractCode] : []))];
  const rows = state.data.filter(version =>
    (mode === 'all' || (date && priceApplies(version, date))) &&
    (!service || version.items.some(item => item.name === service)) &&
    (!contract || version.contractCode === contract) &&
    matches(term, version.code, version.contractCode, ...version.items.map(item => item.name)));
  const resetPage = () => setPage(1);

  return <>
    <div className="customer-tab-toolbar" role="group" aria-label="Lọc bảng giá">
      <SearchField value={term} placeholder="Mã bảng giá, hợp đồng hoặc dịch vụ" onChange={value => { setTerm(value); resetPage(); }} />
      <SelectField label="Chế độ tra cứu" value={mode} placeholder="Chọn chế độ"
        options={[{ value: 'all', label: 'Tất cả bảng giá' }, { value: 'applied', label: 'Giá đã áp dụng theo ngày' }]}
        onChange={value => { setMode(value === 'applied' ? 'applied' : 'all'); resetPage(); }} />
      {mode === 'applied' && <InputField label="Ngày áp dụng" type="date" required value={date}
        onChange={event => { setDate(event.target.value); resetPage(); }} />}
      <SelectField label="Dịch vụ" value={service} placeholder="Tất cả dịch vụ"
        options={services.map(value => ({ value, label: value }))} onChange={value => { setService(value); resetPage(); }} />
      <SelectField label="Hợp đồng" value={contract} placeholder="Tất cả hợp đồng"
        options={contracts.map(value => ({ value, label: value }))} onChange={value => { setContract(value); resetPage(); }} />
    </div>
    <section className="customer-card">
    <CardHeader title="Bảng giá" />
    {rows.length === 0 ? <p className="customer-contact-empty">
      {mode === 'all' ? 'Không có bảng giá phù hợp.' : date ? 'Không có bảng giá đã áp dụng vào ngày đã chọn.' : 'Chọn ngày để tra cứu giá áp dụng.'}
    </p> : <div className="customer-table-scroll">
      <table className="record-table">
        <thead><tr>
          <th scope="col">Mã bảng giá</th><th scope="col">Hợp đồng</th><th scope="col">Phiên bản</th>
          <th scope="col">{mode === 'applied' ? 'Áp dụng từ' : 'Bắt đầu'}</th><th scope="col">{mode === 'applied' ? 'Áp dụng đến' : 'Kết thúc'}</th>
          <th scope="col">Trạng thái hiện tại</th>
        </tr></thead>
        <tbody>{rows.slice((page - 1) * CUSTOMER_PAGE_SIZE, page * CUSTOMER_PAGE_SIZE).map(version => {
          const from = mode === 'applied' ? version.appliedFrom : version.from;
          const to = mode === 'applied' ? version.appliedTo : version.to;
          const badge = PRICE_LIST_STATUS_BADGE[version.status ?? ''] ?? {
            label: version.status || (version.state === 'pending' ? 'Chờ duyệt' : 'Đã duyệt'), tone: 'neutral' as const,
          };
          return <tr key={version.id} className="record-table__row--link" onClick={() => navigate(ROUTES.priceListDetail(version.code))}>
            <td><Link className="record-table__code" to={ROUTES.priceListDetail(version.code)} onClick={event => event.stopPropagation()}>{version.code}</Link></td>
            <td>{version.contractCode || '—'}</td><td>{version.version}</td>
            <td>{from ? formatDate(from) : '—'}</td>
            <td>{to ? formatDate(to) : '—'}</td>
            <td><StatusBadge {...badge} /></td>
          </tr>;
        })}</tbody>
      </table>
    </div>}
    {rows.length > 0 && <Pagination page={page} total={rows.length} size={CUSTOMER_PAGE_SIZE} arrows unit="bảng giá"
      onPageChange={setPage} />}
    </section>
  </>;
}
