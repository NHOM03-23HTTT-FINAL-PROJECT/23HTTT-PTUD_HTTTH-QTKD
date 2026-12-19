import { Fragment, useEffect, useRef, useState } from 'react';
import { Chip } from '@/components/chip/Chip';
import { Link, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { AdjustmentType } from '@/features/contracts/types/appendix';
import { ADJUSTMENT_LABELS, documentBadge } from '@/features/contracts/utils/documentPresentation';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { useResource } from '@/hooks/useResource';
import { ApiError } from '@/lib/http/client';
import { formatDate, formatDateTime } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import '@/features/areas/styles/areas-detail.css';
import '../components/CustomerHistory.css';
import '@/features/contracts/pages/Contracts.css';
import './CustomerPages.css';
import {
  contractCustomersApi, type ContractCustomerView, type ContractQuery, type CustomerContractItem,
} from '../api/contractCustomersApi';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';

const MAX_CONTENT = 2000;
const EMPTY_QUERY: ContractQuery = { status: '', from: '', to: '' };
/** Tên trạng thái phía máy chủ, ví dụ "under-review" → "UnderReview". */
const serverStatus = (key: string) => key.split('-').map((p) => p[0].toUpperCase() + p.slice(1)).join('');

type Load<T> = { kind: 'loading' } | { kind: 'ok'; data: T } | { kind: 'error'; message: string };

const adjustment = (type: string) => ADJUSTMENT_LABELS[type as AdjustmentType] ?? type;
const appendixLoadError = () => 'Không tải được danh sách phụ lục.';

/** Hồ sơ khách hàng ở chế độ chỉ xem cùng hợp đồng, phụ lục trong phạm vi; gửi đề nghị bổ sung cho người phụ trách. */
export function ContractCustomerDetailPage() {
  const { code = '' } = useParams();
  return <ContractCustomerDetail code={code} key={code} />;
}

function ContractCustomerDetail({ code }: { code: string }) {
  const [customer, setCustomer] = useState<Load<ContractCustomerView>>({ kind: 'loading' });
  const [customerAttempt, setCustomerAttempt] = useState(0);
  const [query, setQuery] = useState(EMPTY_QUERY);
  const [draft, setDraft] = useState(EMPTY_QUERY);
  const [contracts, setContracts] = useState<Load<CustomerContractItem[]>>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [expanded, setExpanded] = useState<string[]>([]);
  const [requestOpen, setRequestOpen] = useState(false);
  const [sent, setSent] = useState<{ documentCode: string; requestedAt: string } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setCustomer({ kind: 'loading' });
    contractCustomersApi.get(code, controller.signal)
      .then((data) => { if (!controller.signal.aborted) setCustomer({ kind: 'ok', data }); })
      .catch((error) => {
        if (controller.signal.aborted) return;
        const inaccessible = error instanceof ApiError && [403, 404].includes(error.status);
        setCustomer({ kind: 'error', message: inaccessible
          ? 'Hồ sơ không tồn tại hoặc bạn không có quyền truy cập.' : 'Không tải được hồ sơ khách hàng.' });
      });
    return () => controller.abort();
  }, [code, customerAttempt]);

  useEffect(() => {
    if (customer.kind !== 'ok') return;
    const controller = new AbortController();
    setContracts({ kind: 'loading' });
    contractCustomersApi.contracts(code, query, controller.signal)
      .then((data) => { if (!controller.signal.aborted) setContracts({ kind: 'ok', data }); })
      .catch((error) => {
        if (controller.signal.aborted) return;
        const invalid = (error as { code?: string })?.code === 'INVALID_DATE_RANGE';
        setContracts({ kind: 'error', message: invalid ? 'Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.' : 'Không tải được danh sách hợp đồng.' });
      });
    return () => controller.abort();
  }, [code, query, customer.kind, attempt]);

  function toggle(contractCode: string) {
    setExpanded(current => current.includes(contractCode)
      ? current.filter(item => item !== contractCode)
      : [...current, contractCode]);
  }

  function applyQuery(next: ContractQuery) {
    if (query.status === next.status && query.from === next.from && query.to === next.to) return;
    setExpanded([]);
    setContracts({ kind: 'loading' });
    setQuery(next);
  }

  if (customer.kind === 'loading') return <p role="status">Đang tải hồ sơ khách hàng…</p>;
  if (customer.kind === 'error') return <InlineLoadError message={customer.message} onRetry={() => setCustomerAttempt(value => value + 1)} />;
  const c = customer.data;
  const badge = CUSTOMER_STATUS_BADGE[c.status];
  const rangeInvalid = Boolean(draft.from && draft.to && draft.from > draft.to);
  const filtered = query.status || query.from || query.to;
  const clear = (field: keyof ContractQuery) => {
    setDraft((d) => ({ ...d, [field]: '' }));
    applyQuery({ ...query, [field]: '' });
  };
  const statusLabel = Object.entries(CONTRACT_STATUS_BADGE).find(([key]) => serverStatus(key) === query.status)?.[1].label ?? query.status;
  const chips = [
    query.status && { field: 'status' as const, label: `Trạng thái: ${statusLabel}` },
    query.from && { field: 'from' as const, label: `Hiệu lực từ: ${formatDate(query.from)}` },
    query.to && { field: 'to' as const, label: `Đến: ${formatDate(query.to)}` },
  ].filter((chip): chip is { field: keyof ContractQuery; label: string } => Boolean(chip));

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={ROUTES.contractCustomers}>Tra cứu khách hàng</Link>
        <span className="breadcrumb__current" aria-current="page">{c.code}</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <div className="customer-title"><h1>{c.name}</h1><StatusBadge label={badge.label} tone={badge.tone} /></div>
          <p>{c.code} · MST {c.taxCode} · Chế độ chỉ xem</p>
        </div>

      </div>
      {sent && (
        <Alert tone="success" title="Đã gửi đề nghị bổ sung">
          Đề nghị cho hồ sơ {sent.documentCode} đã được ghi nhận lúc {formatDateTime(sent.requestedAt)} và gửi thông báo cho người phụ trách.
        </Alert>
      )}
      {c.status === 'suspended' && (
        <Alert tone="warning" title="Khách hàng đang tạm ngưng">
          {c.suspensionReason ? `Lý do: ${c.suspensionReason}` : 'Chưa ghi nhận lý do.'}{c.suspendedAt && ` · Từ ${formatDateTime(c.suspendedAt)}`}
        </Alert>
      )}
      <section className="customer-card">
        <div className="customer-card__heading"><h2>Thông tin khách hàng</h2></div>
        <dl className="area-detail__grid">
          {[['Tên khách hàng', c.name], ['Mã số thuế', c.taxCode], ['Địa chỉ', c.address], ['Người đại diện', c.representative]].map(([label, value]) => (
            <div key={label} className="area-detail__item"><dt>{label}</dt><dd>{value || 'Chưa có'}</dd></div>
          ))}
        </dl>
      </section>
      <section className="customer-card">
        <header className="customer-contracts__header">
          <div className="customer-card__heading">
            <h2>Hợp đồng và phụ lục</h2>
            <p>Hợp đồng trong phạm vi bạn được xem. Phụ lục đang soạn thảo không hiển thị.</p>
          </div>
          {contracts.kind === 'ok' && contracts.data.length > 0 &&
            <Button variant="secondary" onClick={() => setRequestOpen(true)}>Đề nghị bổ sung</Button>}
        </header>
        <div className="price-filter history-filter" role="group" aria-label="Lọc hợp đồng">
          <label>Trạng thái
            <select className="price-input" value={draft.status} onChange={(e) => setDraft((d) => ({ ...d, status: e.target.value }))}>
              <option value="">Tất cả</option>
              {Object.entries(CONTRACT_STATUS_BADGE).map(([key, b]) => <option key={key} value={serverStatus(key)}>{b.label}</option>)}
            </select>
          </label>
          <label>Hiệu lực từ<input className="price-input" type="date" value={draft.from} onChange={(e) => setDraft((d) => ({ ...d, from: e.target.value }))} /></label>
          <label>Đến<input className="price-input" type="date" value={draft.to} onChange={(e) => setDraft((d) => ({ ...d, to: e.target.value }))} /></label>
          <div className="history-filter__actions">
            <Button variant="secondary" disabled={rangeInvalid} onClick={() => applyQuery(draft)}>Áp dụng</Button>
            {filtered && <Button variant="ghost" onClick={() => { setDraft(EMPTY_QUERY); applyQuery(EMPTY_QUERY); }}>Xóa lọc</Button>}
          </div>
        </div>
        {rangeInvalid && <p className="price-field-error" role="alert">Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.</p>}
        {chips.length > 0 && (
          <div className="contract-chips" aria-label="Điều kiện đang áp dụng">
            <span>Đang áp dụng:</span>
            {chips.map((chip) => (
              <Chip key={chip.field} label={chip.label} onRemove={() => clear(chip.field)} />
            ))}
          </div>
        )}
        {contracts.kind === 'loading' && <p role="status">Đang tải hợp đồng…</p>}
        {contracts.kind === 'error' && (
          <InlineLoadError message={contracts.message} onRetry={() => setAttempt(value => value + 1)} />
        )}
        {contracts.kind === 'ok' && contracts.data.length === 0 && (
          <p className="price-empty">{filtered ? 'Không có hợp đồng phù hợp điều kiện lọc.' : 'Khách hàng chưa có hợp đồng trong phạm vi của bạn.'}</p>
        )}
        {contracts.kind === 'ok' && contracts.data.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table">
              <thead><tr><th>Mã hợp đồng</th><th>Tiêu đề</th><th>Thời hạn</th><th>Trạng thái</th><th>Phụ lục</th></tr></thead>
              <tbody>
                {contracts.data.map((k) => {
                  const b = documentBadge(k.status);
                  const isExpanded = expanded.includes(k.code);
                  return (
                    <Fragment key={k.code}>
                      <tr>
                        <td><Link to={ROUTES.contractDetail(k.code)}><strong>{k.code}</strong></Link></td>
                        <td>{k.title}</td>
                        <td>{formatDate(k.start)} – {formatDate(k.end)}</td>
                        <td><StatusBadge label={b.label} tone={b.tone} /></td>
                        <td>
                          {k.appendices > 0
                            ? <Button variant="ghost" aria-expanded={isExpanded} onClick={() => toggle(k.code)}>{isExpanded ? 'Ẩn' : 'Xem'} {k.appendices} phụ lục</Button>
                            : 'Hợp đồng chưa có phụ lục'}
                        </td>
                      </tr>
                      {isExpanded && (
                        <tr><td colSpan={5}><AppendixRows customerCode={c.code} contractCode={k.code} /></td></tr>
                      )}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
      {requestOpen && contracts.kind === 'ok' &&
        <SupplementDialog customerCode={c.code} contracts={contracts.data} onClose={() => setRequestOpen(false)}
          onSent={result => { setRequestOpen(false); setSent(result); }} />}
    </>
  );
}

function AppendixRows({ customerCode, contractCode }: { customerCode: string; contractCode: string }) {
  const { result, pending, error, retry } = useResource(
    signal => contractCustomersApi.appendices(customerCode, contractCode, signal), contractCode, appendixLoadError,
  );
  if (pending) return <p role="status">Đang tải phụ lục…</p>;
  if (error) return <InlineLoadError message={error} onRetry={retry} />;
  if (!result?.length) return <p className="price-empty">Hợp đồng chưa có phụ lục.</p>;
  return (
    <table className="price-table">
      <thead><tr><th>Mã phụ lục</th><th>Tiêu đề</th><th>Loại điều chỉnh</th><th>Hiệu lực</th><th>Trạng thái</th></tr></thead>
      <tbody>
        {result.map((a) => {
          const b = documentBadge(a.status);
          return (
            <tr key={a.code}>
              <td><Link to={ROUTES.appendixDetail(a.code)}>{a.code}</Link></td>
              <td>{a.title}</td>
              <td>{a.adjustmentTypes.map(adjustment).join(', ') || '—'}</td>
              <td>{formatDate(a.effectiveFrom)}{a.applicableUntil ? ` – ${formatDate(a.applicableUntil)}` : ''}</td>
              <td><StatusBadge label={b.label} tone={b.tone} /></td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}

function SupplementDialog({ customerCode, contracts, onClose, onSent }: {
  customerCode: string; contracts: CustomerContractItem[]; onClose: () => void; onSent: (result: { documentCode: string; requestedAt: string }) => void;
}) {
  const [contractCode, setContractCode] = useState(contracts.length === 1 ? contracts[0].code : '');
  const [appendixCode, setAppendixCode] = useState('');
  const [content, setContent] = useState('');
  const [contentError, setContentError] = useState('');
  const [submitError, setSubmitError] = useState('');
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);
  const contract = contracts.find(item => item.code === contractCode);
  const hasAppendices = (contract?.appendices ?? 0) > 0;
  const appendices = useResource(
    signal => hasAppendices ? contractCustomersApi.appendices(customerCode, contractCode, signal) : Promise.resolve([]),
    contractCode,
    appendixLoadError,
  );

  const submit = async () => {
    if (inFlight.current || !contract || (appendixCode && !appendices.result?.some(item => item.code === appendixCode))) return;
    const text = content.trim();
    if (!text) { setContentError('Vui lòng nhập nội dung cần làm rõ.'); return; }
    inFlight.current = true;
    setBusy(true);
    setSubmitError('');
    try {
      onSent(await contractCustomersApi.requestSupplement(customerCode, { contractCode, appendixCode: appendixCode || null, content: text }));
    } catch (error) {
      const message = error instanceof ApiError ? error.detail.message : undefined;
      setSubmitError(typeof message === 'string' ? message : 'Không gửi được đề nghị. Vui lòng thử lại.');
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  };
  return (
    <Dialog title="Đề nghị bổ sung hồ sơ" role="dialog" tone="info" icon="mail" width={520} initialFocus="first" hideCloseButton={busy}
      onClose={() => { if (!inFlight.current) onClose(); }}
      description="Chọn hồ sơ để gửi đề nghị đến người phụ trách."
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
        <Button onClick={submit} disabled={busy || !contract}>{busy ? 'Đang gửi…' : 'Gửi đề nghị'}</Button>
      </>}>
      <div className="customer-form__section">
        <SelectField label="Hợp đồng" required disabled={busy} value={contractCode} placeholder="Chọn hợp đồng"
          options={contracts.map(item => ({ value: item.code, label: `${item.code} · ${item.title}` }))}
          onChange={value => { setContractCode(value); setAppendixCode(''); setSubmitError(''); }} />
        {hasAppendices && <>
          <SelectField label="Phụ lục" disabled={busy || appendices.pending || !!appendices.error || !appendices.result?.length}
            value={appendixCode} placeholder={appendices.pending ? 'Đang tải phụ lục…' : 'Gửi cho hợp đồng'}
            options={(appendices.result ?? []).map(item => ({ value: item.code, label: `${item.code} · ${item.title}` }))}
            onChange={value => { setAppendixCode(value); setSubmitError(''); }} />
          {appendices.error && <InlineLoadError message={appendices.error} onRetry={busy ? undefined : appendices.retry} />}
        </>}
        <TextAreaField label="Nội dung cần làm rõ hoặc bổ sung" required disabled={busy} rows={5} maxLength={MAX_CONTENT} value={content}
          error={contentError || undefined} hint={`${content.length}/${MAX_CONTENT} ký tự`}
          onChange={event => { setContent(event.target.value); setContentError(''); }} />
        {submitError && <InlineLoadError message={submitError} />}
      </div>
    </Dialog>
  );
}
