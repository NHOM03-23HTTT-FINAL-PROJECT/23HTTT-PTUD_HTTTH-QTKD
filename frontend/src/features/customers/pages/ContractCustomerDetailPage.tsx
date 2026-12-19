import { Fragment, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { DateInput } from '@/components/form/DateInput';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { TextAreaField } from '@/components/form/TextAreaField';
import { focusFirstError, leftField } from '@/hooks/useTouched';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { AdjustmentType } from '@/features/contracts/types/appendix';
import { ADJUSTMENT_LABELS, documentBadge } from '@/features/contracts/utils/documentPresentation';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { formatDate, formatDateTime } from '@/utils/format';
import '@/features/pricing/pages/PriceList.css';
import '@/features/areas/styles/areas-detail.css';
import '../components/CustomerHistory.css';
import '@/features/contracts/pages/Contracts.css';
import './CustomerPages.css';
import {
  contractCustomersApi, type ContractCustomerView, type ContractQuery, type CustomerAppendixItem, type CustomerContractItem,
} from '../api/contractCustomersApi';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';

const MAX_CONTENT = 2000;
const EMPTY_QUERY: ContractQuery = { status: '', from: '', to: '' };
/** Tên trạng thái phía máy chủ, ví dụ "under-review" → "UnderReview". */
const serverStatus = (key: string) => key.split('-').map((p) => p[0].toUpperCase() + p.slice(1)).join('');

type Target = { contractCode: string; appendixCode: string | null };
type Load<T> = { kind: 'loading' } | { kind: 'ok'; data: T } | { kind: 'error'; message: string };

const adjustment = (type: string) => ADJUSTMENT_LABELS[type as AdjustmentType] ?? type;

/** Hồ sơ khách hàng ở chế độ chỉ xem cùng hợp đồng, phụ lục trong phạm vi; gửi đề nghị bổ sung cho người phụ trách. */
export function ContractCustomerDetailPage() {
  const { code = '' } = useParams();
  const [customer, setCustomer] = useState<Load<ContractCustomerView>>({ kind: 'loading' });
  const [query, setQuery] = useState(EMPTY_QUERY);
  const [draft, setDraft] = useState(EMPTY_QUERY);
  const [contracts, setContracts] = useState<Load<CustomerContractItem[]>>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [open, setOpen] = useState<Record<string, Load<CustomerAppendixItem[]>>>({});
  const [target, setTarget] = useState<Target | null>(null);
  const [sent, setSent] = useState<{ documentCode: string; requestedAt: string } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    contractCustomersApi.get(code, controller.signal)
      .then((data) => setCustomer({ kind: 'ok', data }))
      .catch(() => { if (!controller.signal.aborted) setCustomer({ kind: 'error', message: 'Hồ sơ không tồn tại hoặc bạn không có quyền truy cập.' }); });
    return () => controller.abort();
  }, [code]);

  useEffect(() => {
    if (customer.kind !== 'ok') return;
    const controller = new AbortController();
    setContracts({ kind: 'loading' });
    contractCustomersApi.contracts(code, query, controller.signal)
      .then((data) => setContracts({ kind: 'ok', data }))
      .catch((error) => {
        if (controller.signal.aborted) return;
        const invalid = (error as { code?: string })?.code === 'INVALID_DATE_RANGE';
        setContracts({ kind: 'error', message: invalid ? 'Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.' : 'Không tải được danh sách hợp đồng.' });
      });
    return () => controller.abort();
  }, [code, query, customer.kind, attempt]);

  const toggle = (contractCode: string) => {
    if (open[contractCode]) { setOpen(({ [contractCode]: _, ...rest }) => rest); return; }
    setOpen((o) => ({ ...o, [contractCode]: { kind: 'loading' } }));
    contractCustomersApi.appendices(code, contractCode)
      .then((data) => setOpen((o) => ({ ...o, [contractCode]: { kind: 'ok', data } })))
      .catch(() => setOpen((o) => ({ ...o, [contractCode]: { kind: 'error', message: 'Không tải được phụ lục.' } })));
  };

  if (customer.kind === 'loading') return <p role="status">Đang tải hồ sơ khách hàng…</p>;
  if (customer.kind === 'error') return <Alert tone="danger" title="Không thể mở hồ sơ này">{customer.message}</Alert>;
  const c = customer.data;
  const badge = CUSTOMER_STATUS_BADGE[c.status];
  const rangeInvalid = Boolean(draft.from && draft.to && draft.from > draft.to);
  const filtered = query.status || query.from || query.to;
  const clear = (field: keyof ContractQuery) => {
    setOpen({});
    setDraft((d) => ({ ...d, [field]: '' }));
    setQuery((q) => ({ ...q, [field]: '' }));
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
        <div id="supplement-sent"><Alert tone="success" title="Đã gửi đề nghị bổ sung">
          Đề nghị cho hồ sơ {sent.documentCode} đã được ghi nhận lúc {formatDateTime(sent.requestedAt)} và gửi thông báo cho người phụ trách.
        </Alert></div>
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
        <div className="customer-card__heading">
          <h2>Hợp đồng và phụ lục</h2>
          <p>Hợp đồng trong phạm vi bạn được xem. Phụ lục đang soạn thảo không hiển thị.</p>
        </div>
        <div className="price-filter history-filter" role="group" aria-label="Lọc hợp đồng">
          <label>Trạng thái
            <select className="price-input" value={draft.status} onChange={(e) => setDraft((d) => ({ ...d, status: e.target.value }))}>
              <option value="">Tất cả</option>
              {Object.entries(CONTRACT_STATUS_BADGE).map(([key, b]) => <option key={key} value={serverStatus(key)}>{b.label}</option>)}
            </select>
          </label>
          <label>Hiệu lực từ<DateInput className="price-input" type="date" value={draft.from} onChange={(e) => setDraft((d) => ({ ...d, from: e.target.value }))} /></label>
          <label>Đến<DateInput className="price-input" type="date" value={draft.to} onChange={(e) => setDraft((d) => ({ ...d, to: e.target.value }))} /></label>
          <div className="history-filter__actions">
            <Button variant="secondary" disabled={rangeInvalid} onClick={() => { setOpen({}); setQuery(draft); }}>Áp dụng</Button>
            {filtered && <Button variant="ghost" onClick={() => { setOpen({}); setDraft(EMPTY_QUERY); setQuery(EMPTY_QUERY); }}>Xóa lọc</Button>}
          </div>
        </div>
        {rangeInvalid && <p className="price-field-error" role="alert">Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.</p>}
        {chips.length > 0 && (
          <div className="contract-chips" aria-label="Điều kiện đang áp dụng">
            <span>Đang áp dụng:</span>
            {chips.map((chip) => (
              <button key={chip.field} type="button" className="contract-chip" onClick={() => clear(chip.field)}>
                {chip.label}
                <Icon name="x" size={12} />
              </button>
            ))}
          </div>
        )}
        {contracts.kind === 'loading' && <p role="status">Đang tải hợp đồng…</p>}
        {contracts.kind === 'error' && (
          <Alert tone="danger" title="Không tải được hợp đồng">
            {contracts.message} <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
          </Alert>
        )}
        {contracts.kind === 'ok' && contracts.data.length === 0 && (
          <p className="price-empty">{filtered ? 'Không có hợp đồng phù hợp điều kiện lọc.' : 'Khách hàng chưa có hợp đồng trong phạm vi của bạn.'}</p>
        )}
        {contracts.kind === 'ok' && contracts.data.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table">
              <thead><tr><th>Mã hợp đồng</th><th>Tiêu đề</th><th>Thời hạn</th><th>Trạng thái</th><th>Phụ lục</th><th aria-label="Thao tác" /></tr></thead>
              <tbody>
                {contracts.data.map((k) => {
                  const b = documentBadge(k.status);
                  const appendices = open[k.code];
                  return (
                    <Fragment key={k.code}>
                      <tr>
                        <td><Link to={ROUTES.contractDetail(k.code)}><strong>{k.code}</strong></Link></td>
                        <td>{k.title}</td>
                        <td>{formatDate(k.start)} – {formatDate(k.end)}</td>
                        <td><StatusBadge label={b.label} tone={b.tone} /></td>
                        <td>
                          {k.appendices > 0
                            ? <Button variant="ghost" aria-expanded={Boolean(appendices)} onClick={() => toggle(k.code)}>{appendices ? 'Ẩn' : 'Xem'} {k.appendices} phụ lục</Button>
                            : 'Hợp đồng chưa có phụ lục'}
                        </td>
                        <td><Button variant="secondary" onClick={() => setTarget({ contractCode: k.code, appendixCode: null })}>Đề nghị bổ sung</Button></td>
                      </tr>
                      {appendices && (
                        <tr><td colSpan={6}><AppendixRows state={appendices} onRequest={(a) => setTarget({ contractCode: k.code, appendixCode: a })} /></td></tr>
                      )}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
      {target && <SupplementDialog customerCode={c.code} target={target} onClose={() => setTarget(null)}
        onSent={(result) => { setTarget(null); setSent(result); requestAnimationFrame(() => document.getElementById('supplement-sent')?.scrollIntoView({ block: 'start' })); }} />}
    </>
  );
}

function AppendixRows({ state, onRequest }: { state: Load<CustomerAppendixItem[]>; onRequest: (code: string) => void }) {
  if (state.kind === 'loading') return <p role="status">Đang tải phụ lục…</p>;
  if (state.kind === 'error') return <p className="price-field-error">{state.message}</p>;
  if (state.data.length === 0) return <p className="price-empty">Hợp đồng chưa có phụ lục.</p>;
  return (
    <table className="price-table">
      <thead><tr><th>Mã phụ lục</th><th>Tiêu đề</th><th>Loại điều chỉnh</th><th>Hiệu lực</th><th>Trạng thái</th><th aria-label="Thao tác" /></tr></thead>
      <tbody>
        {state.data.map((a) => {
          const b = documentBadge(a.status);
          return (
            <tr key={a.code}>
              <td><Link to={ROUTES.appendixDetail(a.code)}>{a.code}</Link></td>
              <td>{a.title}</td>
              <td>{a.adjustmentTypes.map(adjustment).join(', ') || '—'}</td>
              <td>{formatDate(a.effectiveFrom)}{a.applicableUntil ? ` – ${formatDate(a.applicableUntil)}` : ''}</td>
              <td><StatusBadge label={b.label} tone={b.tone} /></td>
              <td><Button variant="ghost" onClick={() => onRequest(a.code)}>Đề nghị bổ sung</Button></td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}

function SupplementDialog({ customerCode, target, onClose, onSent }: {
  customerCode: string; target: Target; onClose: () => void; onSent: (result: { documentCode: string; requestedAt: string }) => void;
}) {
  const [content, setContent] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    const text = content.trim();
    if (!text) { setError('Vui lòng nhập nội dung cần làm rõ.'); focusFirstError(); return; }
    setBusy(true); setError('');
    try { onSent(await contractCustomersApi.requestSupplement(customerCode, { ...target, content: text })); }
    catch (e) { setError(String((e as { detail?: { message?: string } })?.detail?.message ?? 'Không gửi được đề nghị. Vui lòng thử lại.')); }
    finally { setBusy(false); }
  };
  return (
    <Dialog title="Đề nghị bổ sung hồ sơ" tone="info" icon="mail" width={520} initialFocus="first" onClose={onClose}
      description={`Gửi cho người phụ trách ${target.appendixCode ? `phụ lục ${target.appendixCode}` : `hợp đồng ${target.contractCode}`}.`}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Hủy</Button>
        <Button onClick={submit} disabled={busy}>{busy ? 'Đang gửi…' : 'Gửi đề nghị'}</Button>
      </>}>
      <TextAreaField label="Nội dung cần làm rõ hoặc bổ sung" required rows={5} maxLength={MAX_CONTENT} value={content}
        error={error || undefined} hint={`${content.length}/${MAX_CONTENT} ký tự`} onChange={(e) => { setContent(e.target.value); setError(''); }}
        onBlur={(e) => { if (leftField(e) && !content.trim()) setError('Vui lòng nhập nội dung cần làm rõ.'); }} />
    </Dialog>
  );
}
