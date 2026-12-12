import { PRICE_LIST_STATUS_BADGE } from '@/features/pricing/utils/priceListPresentation';
import { Fragment, useMemo, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Pagination } from '@/components/data-table/Pagination';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatTime, formatMoney, todayIso } from '@/utils/format';
import { customerRecordsApi } from '../api/customerRecordsApi';
import type { GroupErrorReason, GroupState } from '../hooks/useCustomerRecords';
import type { Customer, CustomerField } from '../types/customer';
import type { ContractRecord, PaymentRecord, PriceListVersion } from '../types/customerRecords';
import { CUSTOMER_PAGE_SIZE } from '../types/customerList';
import { CUSTOMER_FIELD_LABELS } from '../utils/customerChanges';
import {
  CONTRACT_STATUS_LABELS,
  contractBadge,
  contractStatusAt,
  priceApplies,
  type ContractStatusKey,
} from '../utils/customerRecords';
import { DecisionItem } from './CustomerStatusPanels';

/* ---------- Phần dùng chung ---------- */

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

function EmptyRecords({ icon, title, children, action }: { icon: IconName; title: string; children: ReactNode; action?: ReactNode }) {
  return (
    <div className="customer-empty">
      <span className="customer-empty__icon">
        <Icon name={icon} />
      </span>
      <h3>{title}</h3>
      <p>{children}</p>
      {action && <div className="customer-empty__actions">{action}</div>}
    </div>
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
  const [selected, setSelected] = useState<string | null>(null);
  const [page, setPage] = useState(1);

  if (state.status === 'loading') return <Loading label="hợp đồng" />;
  if (state.status === 'error') return <GroupError label="danh sách hợp đồng" reason={state.reason} onRetry={onRetry} />;

  const services = [...new Set(state.data.flatMap(contractServices))];
  const date = applied.date || today;
  const rows = state.data.filter(contract =>
    (applied.status === 'all' || contractStatusAt(contract, date) === applied.status) &&
    (applied.service === 'all' || contractServices(contract).includes(applied.service)));

  return (
    <>
      <FilterBar label="Lọc hợp đồng" onApply={() => { setApplied(draft); setPage(1); setSelected(null); }}>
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
            const expanded = selected === contract.code;
            const items = contractServices(contract);
            const detailId = 'customer-contract-' + contract.code;
            return <Fragment key={contract.code}>
              <tr>
                <td><button className="record-table__code customer-record-toggle" type="button" aria-expanded={expanded}
                  aria-controls={expanded ? detailId : undefined} onClick={() => setSelected(expanded ? null : contract.code)}>
                  <Icon name="chevron" size={14} />{contract.code}
                </button></td>
                <td>{contract.contractType || '—'}</td><td>{items.length} dịch vụ</td>
                <td>{formatDate(contract.start)}</td><td>{formatDate(contract.end)}</td><td><StatusBadge {...contractBadge(contract, date)} /></td>
              </tr>
              {expanded && <tr id={detailId}><td colSpan={6} className="customer-record-expanded">
                <strong>{contract.note || contract.code}</strong>
                <dl className="customer-detail__grid">
                  <DecisionItem label="Dịch vụ">{items.length ? <ul>{items.map(item => <li key={item}>{item}</li>)}</ul> : '—'}</DecisionItem>
                  {contract.pendingStep && <DecisionItem label="Bước phê duyệt">{contract.pendingStep}</DecisionItem>}
                  <DecisionItem label="Ngày ký">{contract.signedAt ? formatDate(contract.signedAt) : '—'}</DecisionItem>
                  {contract.appendix && <DecisionItem label="Phụ lục">{contract.appendix}</DecisionItem>}
                  {contract.priceList && <DecisionItem label="Bảng giá">{contract.priceList}</DecisionItem>}
                </dl>
                <Link to={ROUTES.contractDetail(contract.code)} className="btn btn--secondary">Chi tiết hợp đồng</Link>
              </td></tr>}
            </Fragment>;
          })}</tbody>
        </table>
      </div>}
      {rows.length > 0 && <Pagination page={page} total={rows.length} size={CUSTOMER_PAGE_SIZE} arrows unit="hợp đồng"
        onPageChange={next => { setPage(next); setSelected(null); }} />}
      </section>
    </>
  );
}

export function PriceListsTab({ state, onRetry }: { state: GroupState<PriceListVersion[]>; onRetry: () => void }) {
  const [mode, setMode] = useState<'all' | 'applied'>('all');
  const [date, setDate] = useState(todayIso);
  const [service, setService] = useState('');
  const [contract, setContract] = useState('');
  const [selected, setSelected] = useState<string | null>(null);
  const [page, setPage] = useState(1);

  if (state.status === 'loading') return <Loading label="bảng giá" />;
  if (state.status === 'error') return <GroupError label="bảng giá" reason={state.reason} onRetry={onRetry} />;

  const services = [...new Set(state.data.flatMap(version => version.items.map(item => item.name)))];
  const contracts = [...new Set(state.data.flatMap(version => version.contractCode ? [version.contractCode] : []))];
  const rows = state.data.filter(version =>
    (mode === 'all' || (date && priceApplies(version, date))) &&
    (!service || version.items.some(item => item.name === service)) &&
    (!contract || version.contractCode === contract));
  const resetPage = () => { setPage(1); setSelected(null); };

  return <>
    <div className="customer-tab-toolbar" role="group" aria-label="Lọc bảng giá">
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
          const expanded = selected === version.id;
          const detailId = 'customer-price-' + version.id;
          const from = mode === 'applied' ? version.appliedFrom : version.from;
          const to = mode === 'applied' ? version.appliedTo : version.to;
          const badge = PRICE_LIST_STATUS_BADGE[version.status ?? ''] ?? {
            label: version.status || (version.state === 'pending' ? 'Chờ duyệt' : 'Đã duyệt'), tone: 'neutral' as const,
          };
          return <Fragment key={version.id}>
            <tr>
              <td><button className="record-table__code customer-record-toggle" type="button" aria-expanded={expanded}
                aria-controls={expanded ? detailId : undefined} onClick={() => setSelected(expanded ? null : version.id)}>
                <Icon name="chevron" size={14} />{version.code}
              </button></td>
              <td>{version.contractCode || '—'}</td><td>{version.version}</td>
              <td>{from ? formatDate(from) : '—'}</td>
              <td>{to ? formatDate(to) : '—'}</td>
              <td><StatusBadge {...badge} /></td>
            </tr>
            {expanded && <tr id={detailId}><td colSpan={6} className="customer-record-expanded">
              <table className="record-table">
                <thead><tr><th scope="col">Dịch vụ</th><th scope="col">Khu vực</th><th scope="col">Đơn vị tính</th><th scope="col">Đơn giá</th></tr></thead>
                <tbody>{version.items.filter(item => !service || item.name === service).map((item, index) =>
                  <tr key={index}><td>{item.name}</td><td>{item.area || '—'}</td><td>{item.unit || '—'}</td><td>{formatMoney(item.price)}</td></tr>)}
                </tbody>
              </table>
              <Link to={ROUTES.priceListDetail(version.code)} className="btn btn--secondary">Chi tiết bảng giá</Link>
            </td></tr>}
          </Fragment>;
        })}</tbody>
      </table>
    </div>}
    {rows.length > 0 && <Pagination page={page} total={rows.length} size={CUSTOMER_PAGE_SIZE} arrows unit="bảng giá"
      onPageChange={next => { setPage(next); setSelected(null); }} />}
    </section>
  </>;
}

const PAYMENT_STATE: Record<PaymentRecord['state'], { label: string; tone: BadgeTone }> = {
  reconciling: { label: 'Đang đối soát', tone: 'info' },
  issued: { label: 'Đã phát hành', tone: 'success' },
};

const SNAPSHOT_FIELDS: (keyof PaymentRecord['snapshot'] & CustomerField)[] = ['name', 'taxCode', 'address', 'representative'];

type PaymentFilters = { year: string; contract: string; status: 'all' | PaymentRecord['state'] };

export function PaymentsTab({ state, customer, onRetry }: { state: GroupState<PaymentRecord[]>; customer: Customer; onRetry: () => void }) {
  const years = useMemo(
    () => (state.status === 'ok' ? [...new Set(state.data.map((p) => p.period.slice(3)))].sort().reverse() : []),
    [state],
  );
  const [draft, setDraft] = useState<PaymentFilters>({ year: '', contract: 'all', status: 'all' });
  const [applied, setApplied] = useState(draft);
  const [selected, setSelected] = useState<string | null>(null);
  const [reporting, setReporting] = useState<PaymentRecord | null>(null);
  const [reported, setReported] = useState<Record<string, string>>({});

  if (state.status === 'loading') return <Loading label="bảng thanh toán" />;
  if (state.status === 'error') return <GroupError label="bảng thanh toán" reason={state.reason} onRetry={onRetry} />;
  if (state.data.length === 0) {
    return (
      <section className="customer-results">
        <EmptyRecords icon="inbox" title="Khách hàng chưa có bảng thanh toán">
          Không có bảng thanh toán nào của khách hàng trong phạm vi bạn được xem.
        </EmptyRecords>
      </section>
    );
  }

  const year = applied.year || years[0];
  const contracts = [...new Set(state.data.map((p) => p.contractCode))];
  const rows = state.data.filter(
    (p) =>
      p.period.endsWith(year) &&
      (applied.contract === 'all' || p.contractCode === applied.contract) &&
      (applied.status === 'all' || p.state === applied.status),
  );
  const differs = (p: PaymentRecord) => SNAPSHOT_FIELDS.some((f) => p.snapshot[f] !== customer[f]);
  const current = rows.find((p) => p.code === selected) ?? rows.find(differs) ?? rows[0];

  // Thời điểm trường trên hồ sơ được cập nhật gần nhất, để ghi chú nguồn giá trị hiện tại.
  function lastChangedAt(field: CustomerField): string | undefined {
    return [...customer.history].reverse().find((h) => h.changes?.some((c) => c.field === field))?.at;
  }

  return (
    <>
      <FilterBar onApply={() => setApplied(draft)}>
        <SelectField
          label="Kỳ thanh toán"
          placeholder="Chọn năm"
          options={years.map((y) => ({ value: y, label: `Năm ${y}` }))}
          value={draft.year || years[0]}
          onChange={(value) => setDraft({ ...draft, year: value })}
        />
        <SelectField
          label="Hợp đồng"
          placeholder="Tất cả hợp đồng"
          options={contracts.map((c) => ({ value: c, label: c }))}
          value={draft.contract === 'all' ? '' : draft.contract}
          onChange={(value) => setDraft({ ...draft, contract: value || 'all' })}
        />
        <SelectField
          label="Trạng thái"
          placeholder="Tất cả trạng thái"
          options={Object.entries(PAYMENT_STATE).map(([value, { label }]) => ({ value, label }))}
          value={draft.status === 'all' ? '' : draft.status}
          onChange={(value) => setDraft({ ...draft, status: (value || 'all') as PaymentFilters['status'] })}
        />
      </FilterBar>

      <section className="customer-results">
        <CardHeader
          title={`${rows.length} bảng thanh toán`}
          subtitle={`Trong phạm vi quyền · ${applied.contract === 'all' ? `năm ${year}` : applied.contract}`}
        />
        {rows.length === 0 ? (
          <EmptyRecords icon="inbox" title="Không có bảng thanh toán phù hợp">
            Điều chỉnh kỳ, hợp đồng hoặc trạng thái để tra cứu lại.
          </EmptyRecords>
        ) : (
          <table className="record-table">
            <thead>
              <tr>
                <th scope="col">Mã bảng TT</th>
                <th scope="col">Kỳ</th>
                <th scope="col">Hợp đồng</th>
                <th scope="col">Tổng tiền</th>
                <th scope="col">Ngày lập</th>
                <th scope="col">Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((payment) => (
                <tr key={payment.code} className={payment === current ? 'record-table__row--selected' : undefined}>
                  <td>
                    <button type="button" className="record-table__code" aria-pressed={payment === current} onClick={() => setSelected(payment.code)}>
                      {payment.code}
                    </button>
                  </td>
                  <td>{payment.period}</td>
                  <td>{payment.contractCode}</td>
                  <td>{formatMoney(payment.total)}</td>
                  <td>{formatDate(payment.issuedAt)}</td>
                  <td>
                    <StatusBadge label={PAYMENT_STATE[payment.state].label} tone={PAYMENT_STATE[payment.state].tone} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      {current && (
        <section className="customer-results">
          <CardHeader
            title={`Đối chiếu thông tin khách hàng · ${current.code}`}
            subtitle="Bảng thanh toán giữ thông tin tại thời điểm lập; khác với hồ sơ hiện tại không làm bảng cũ tự cập nhật."
            action={
              <div className="record-card__action">
                {reported[current.code] && (
                  <span className="record-card__note">Đã chuyển Kế toán lúc {formatTime(reported[current.code])}</span>
                )}
                <Button variant="secondary" onClick={() => setReporting(current)}>
                  Báo sai lệch cho Kế toán
                </Button>
              </div>
            }
          />
          <table className="record-table">
            <thead>
              <tr>
                <th scope="col">Trường</th>
                <th scope="col">Trên bảng thanh toán (lập {formatDate(current.issuedAt)})</th>
                <th scope="col">Hồ sơ khách hàng hiện tại (phiên bản {customer.version})</th>
              </tr>
            </thead>
            <tbody>
              {SNAPSHOT_FIELDS.map((field) => {
                const different = current.snapshot[field] !== customer[field];
                const changedAt = different ? lastChangedAt(field) : undefined;
                return (
                  <tr key={field} className={different ? 'record-table__row--warning' : undefined}>
                    <th scope="row">{CUSTOMER_FIELD_LABELS[field]}</th>
                    <td>
                      <span className="record-table__main">{current.snapshot[field]}</span>
                      {different && <span className="record-table__sub">Lưu tại thời điểm lập</span>}
                    </td>
                    <td>
                      <span className="record-table__main">{customer[field]}</span>
                      {different && <span className="record-table__sub">{changedAt ? `Cập nhật ${formatDate(changedAt)}` : 'Theo hồ sơ hiện tại'}</span>}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </section>
      )}

      {reporting && (
        <ReportDiscrepancyDialog
          payment={reporting}
          customer={customer}
          onClose={() => setReporting(null)}
          onReported={(at) => {
            setReported((current) => ({ ...current, [reporting.code]: at }));
            setReporting(null);
          }}
        />
      )}
    </>
  );
}

/** 06.6 · Báo sai lệch: ghi nhận mã hồ sơ, nội dung và chuyển Kế toán; không sửa bảng thanh toán (A8.2). */
function ReportDiscrepancyDialog({
  payment,
  customer,
  onClose,
  onReported,
}: {
  payment: PaymentRecord;
  customer: Customer;
  onClose: () => void;
  onReported: (at: string) => void;
}) {
  const { user } = useAuth();
  const { showToast } = useToast();
  const [content, setContent] = useState('');
  const [attempted, setAttempted] = useState(false);
  const [sending, setSending] = useState(false);
  const [failed, setFailed] = useState(false);

  async function send() {
    setAttempted(true);
    if (!content.trim() || !user || sending) return;
    setSending(true);
    setFailed(false);
    try {
      const { reportedAt } = await customerRecordsApi.reportDiscrepancy({
        userId: user.id,
        signedInAt: user.signedInAt,
        customerCode: customer.code,
        paymentCode: payment.code,
        content,
      });
      showToast({ title: 'Đã chuyển Kế toán', description: `${payment.code}: nội dung sai lệch đã được ghi nhận; bảng thanh toán không bị sửa.` });
      onReported(reportedAt);
    } catch {
      setFailed(true);
    } finally {
      setSending(false);
    }
  }

  return (
    <Dialog
      title="Báo sai lệch bảng thanh toán"
      width={560}
      initialFocus="first"
      onClose={() => !sending && onClose()}
      actions={
        <>
          <Button variant="secondary" disabled={sending} onClick={onClose}>
            Hủy
          </Button>
          <Button disabled={sending} className={sending ? 'is-busy' : undefined} onClick={() => void send()}>
            {sending ? 'Đang chuyển…' : 'Chuyển Kế toán'}
          </Button>
        </>
      }
    >
      <p className="dialog__body">
        Nội dung được chuyển Phòng Kế toán xử lý theo nghiệp vụ liên quan. Màn hình tra cứu không sửa bảng thanh toán.
      </p>
      {failed && (
        <Alert tone="danger" title="Chưa chuyển được nội dung">
          Vui lòng thử lại; nội dung đã nhập vẫn được giữ.
        </Alert>
      )}
      <div className="customer-form__grid">
        <InputField
          label="Hồ sơ"
          value={`${payment.code} · Kỳ ${payment.period}`}
          disabled
          readOnly
          trailing={<Icon name="lock" size={16} className="field__lock" />}
        />
        <InputField label="Chuyển đến" value="Phòng Kế toán" disabled readOnly trailing={<Icon name="lock" size={16} className="field__lock" />} />
      </div>
      <TextAreaField
        label="Nội dung sai lệch"
        required
        placeholder="Mô tả thông tin sai lệch và đề nghị xử lý"
        value={content}
        error={attempted && !content.trim() ? 'Vui lòng nhập nội dung sai lệch.' : undefined}
        disabled={sending}
        onChange={(e) => setContent(e.target.value)}
      />
    </Dialog>
  );
}
