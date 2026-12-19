import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { TextAreaField } from '@/components/form/TextAreaField';
import { SelectField } from '@/components/form/SelectField';
import { InlineLoadError } from '@/components/feedback/InlineLoadError';
import { useAuth } from '@/app/providers/AuthProvider';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { EvidenceList } from '@/features/outputs/components/OutputEvidence';
import { useResource } from '@/hooks/useResource';
import '@/features/pricing/pages/PriceList.css';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { billingDossierApi, type BillingLine, type BillingMark, type BillingStatement } from '../api/billingDossierApi';
import './BillingDossier.css';

const MAX_NOTE = 2000;
const STATUS: Record<string, { label: string; tone: BadgeTone }> = {
  Draft: { label: 'Nháp', tone: 'neutral' },
  Calculated: { label: 'Đã tính', tone: 'info' },
  Reconciled: { label: 'Đã đối soát', tone: 'info' },
  Submitted: { label: 'Chờ phê duyệt', tone: 'warning' },
  Approved: { label: 'Đã phê duyệt', tone: 'success' },
  Signing: { label: 'Đang ký', tone: 'warning' },
  Signed: { label: 'Đã ký', tone: 'success' },
  Issued: { label: 'Đã phát hành', tone: 'success' },
  Rejected: { label: 'Bị từ chối', tone: 'danger' },
  Revision: { label: 'Đang chỉnh sửa', tone: 'warning' },
  Cancelled: { label: 'Đã hủy', tone: 'neutral' },
};
const FOLLOW_UP: Record<NonNullable<BillingStatement['followUp']>, string> = {
  complete: 'Cần hoàn thiện',
  approval: 'Chờ phê duyệt',
  revision: 'Đề nghị chỉnh sửa nếu cần',
  replacement: 'Lập bảng thay thế',
};
const MARK: Record<BillingMark, { label: string; tone: BadgeTone }> = {
  'matches-plan': { label: 'Khớp phương án', tone: 'success' },
  'needs-clarification': { label: 'Cần làm rõ', tone: 'warning' },
};
const ERRORS: Record<string, string> = {
  CUSTOMER_NOT_SUSPENDED: 'Khách hàng không còn ở trạng thái tạm ngưng.',
  LINE_NOT_FOUND: 'Dòng sản lượng đã được đưa vào bảng thanh toán khác. Vui lòng tải lại.',
  LINE_BEFORE_SUSPENSION: 'Chỉ đánh dấu được dòng phát sinh sau thời điểm tạm ngưng.',
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
};

type ApiFailure = { code?: string };
const message = (e: unknown, fallback: string) => ERRORS[(e as ApiFailure)?.code ?? ''] ?? fallback;
const needsClarification = (l: BillingLine) => l.mark === 'needs-clarification';
const dossierError = (error: unknown) => message(error, 'Không tải được hồ sơ tính phí.');
const scopeKey = (line: BillingLine) => `${line.contractId}:${line.billingPeriod}`;

/** Hồ sơ tính phí của khách hàng tạm ngưng: sản lượng chưa lập bảng chia theo thời điểm tạm ngưng. */
export function BillingDossierPage() {
  const { code = '' } = useParams();
  return <BillingDossierRecord key={code} code={code} />;
}

function BillingDossierRecord({ code }: { code: string }) {
  const navigate = useNavigate();
  const { can } = useAuth();
  const { showToast } = useToast();
  const [selected, setSelected] = useState('');
  const [marking, setMarking] = useState<BillingLine>();
  const { result: d, pending, error, retry } = useResource(signal => billingDossierApi.get(code, signal), code, dossierError);
  if (pending) return <p role="status">Đang tải hồ sơ tính phí…</p>;
  if (!d) return <InlineLoadError message={error} onRetry={retry} />;

  const lines = [...d.beforeSuspension, ...d.afterSuspension];
  const blocked = new Set(lines.filter(needsClarification).map(scopeKey));
  const options = new Map(lines.filter(line => line.periodLocked && !blocked.has(scopeKey(line))).map(line => [scopeKey(line), line]));
  const chosen = options.get(selected);
  const create = () => {
    if (!chosen || !can('payments.create')) return;
    const params = new URLSearchParams({ contract: chosen.contractId, period: chosen.billingPeriod });
    navigate(`${ROUTES.paymentCreate}?${params}`);
  };

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Hồ sơ tính phí — {d.name}</h1>
        </div>
        {can('payments.create') && <div className="page-header__actions">
          <Button disabled={!chosen} onClick={create}>Lập bảng thanh toán</Button>
        </div>}
      </div>
      {can('payments.create') && lines.length > 0 && <section className="price-card billing-section">
        <SelectField label="Hợp đồng và kỳ tính phí" placeholder="Chọn hợp đồng và kỳ" value={chosen ? selected : ''} onChange={setSelected}
          disabled={!options.size} options={Array.from(options, ([value, line]) => ({ value, label: `${line.contractCode} · ${line.billingPeriod}` }))} />
        <p className="price-card__hint">Bảng thanh toán được lập theo toàn bộ dữ liệu đủ điều kiện của hợp đồng trong kỳ đã khóa.</p>
        {blocked.size > 0 && <p className="price-card__hint">Hoàn tất đối chiếu các dòng cần làm rõ để chọn hợp đồng và kỳ tương ứng.</p>}
      </section>}

      <section className="price-card billing-section">
        <h2>Phương án xử lý đã xác nhận</h2>
        {d.plan.length === 0 && <p className="price-card__hint">{d.followUpPlan ?? 'Quyết định tạm ngưng không ghi phương án xử lý.'}</p>}
        {d.plan.length > 0 && (
          <ul className="billing-plan">
            {d.plan.map((p) => <li key={`${p.kind}-${p.code}`}><strong>{p.code}</strong> · {p.option}{p.department ? ` · ${p.department}` : ''}</li>)}
          </ul>
        )}
      </section>

      {lines.length === 0 && <section className="price-card billing-section"><p className="price-empty">Không có sản lượng chưa tính phí.</p></section>}
      {lines.length > 0 && <>
        <LineGroup title="Phát sinh trước thời điểm tạm ngưng" hint="Tính phí theo hợp đồng như bình thường."
          lines={d.beforeSuspension} />
        <LineGroup title="Phát sinh sau thời điểm tạm ngưng" hint="Đối chiếu từng dòng với phương án xử lý trước khi lập bảng."
          lines={d.afterSuspension} mark={setMarking} />
      </>}

      <section className="price-card billing-section">
        <h2>Bảng thanh toán liên quan</h2>
        {d.statements.length === 0 && <p className="price-empty">Khách hàng chưa có bảng thanh toán.</p>}
        {d.statements.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table">
              <thead><tr><th>Hợp đồng</th><th>Kỳ</th><th>Tổng tiền</th><th>Trạng thái</th><th>Cần xử lý</th><th>Lập lúc</th></tr></thead>
              <tbody>
                {d.statements.map((s) => (
                  <tr key={s.id}>
                    <td>{can('payments.view')
                      ? <Link to={ROUTES.paymentWorkflow(s.id, 'record')}><strong>{s.contractCode}</strong></Link>
                      : <strong>{s.contractCode}</strong>}</td>
                    <td>{s.billingPeriod}</td>
                    <td>{formatMoney(s.totalAmount)}</td>
                    <td><StatusBadge label={STATUS[s.status]?.label ?? s.status} tone={STATUS[s.status]?.tone ?? 'neutral'} /></td>
                    <td>{s.followUp ? FOLLOW_UP[s.followUp] : '—'}</td>
                    <td>{formatDateTime(s.createdAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {marking && (
        <MarkDialog customer={d.code} line={marking} onClose={() => setMarking(undefined)}
          onDone={(mark) => {
            if (mark === 'needs-clarification' && selected === scopeKey(marking)) setSelected('');
            setMarking(undefined);
            showToast({ title: 'Đã lưu đối chiếu', description: `${marking.recordCode ?? marking.serviceName}: ${MARK[mark].label}.` });
            retry();
          }} />
      )}
    </>
  );
}

function LineGroup({ title, hint, lines, mark }: {
  title: string; hint: string; lines: BillingLine[]; mark?: (line: BillingLine) => void;
}) {
  const [open, setOpen] = useState<string>();
  return (
    <section className="price-card billing-section">
      <h2>{title} <span className="billing-count">{lines.length}</span></h2>
      <p className="price-card__hint">{hint}</p>
      {lines.length === 0 && <p className="price-empty">Không có sản lượng chưa tính phí.</p>}
      {lines.length > 0 && (
        <div className="price-table-wrap">
          <table className="price-table">
            <thead>
              <tr>
                <th>Hợp đồng</th><th>Dịch vụ</th><th>Ngày thực hiện</th><th>Số lượng</th><th>Kỳ</th><th>Chứng từ</th>
                {mark && <th>Đối chiếu phương án</th>}
              </tr>
            </thead>
            <tbody>
              {lines.map((l) => (
                <tr key={l.id}>
                  <td><strong>{l.contractCode}</strong>{l.recordCode && <div className="price-table__sub">{l.recordCode}</div>}</td>
                  <td>{l.serviceName}{l.areaName && <div className="price-table__sub">{l.areaName}</div>}</td>
                  <td>{l.performedAt ? formatDate(l.performedAt) : '—'}</td>
                  <td>{l.quantity.toLocaleString('vi-VN')} {l.unit}</td>
                  <td>{l.billingPeriod}{l.periodLocked && <div className="price-table__sub">Đã khóa</div>}</td>
                  <td>
                    <Button variant="ghost" onClick={() => setOpen(open === l.id ? undefined : l.id)}>
                      {l.evidence.length} tệp
                    </Button>
                    {open === l.id && <EvidenceList line={l.id} files={l.evidence} />}
                  </td>
                  {mark && (
                    <td>
                      {l.mark && <StatusBadge label={MARK[l.mark].label} tone={MARK[l.mark].tone} />}
                      {l.markNote && <div className="price-table__sub">{l.markNote}</div>}
                      <Button variant="ghost" onClick={() => mark(l)}>{l.mark ? 'Sửa đối chiếu' : 'Đối chiếu'}</Button>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

function MarkDialog({ customer, line, onClose, onDone }: {
  customer: string; line: BillingLine; onClose: () => void; onDone: (mark: BillingMark) => void;
}) {
  const [mark, setMark] = useState<BillingMark>(line.mark ?? 'matches-plan');
  const [note, setNote] = useState(line.markNote ?? '');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const noteMissing = mark === 'needs-clarification' && !note.trim();

  const save = async () => {
    if (noteMissing) { setError('Nhập nội dung cần làm rõ.'); return; }
    setSaving(true); setError('');
    try { await billingDossierApi.mark(customer, line.id, mark, note.trim()); onDone(mark); }
    catch (e) { setError(message(e, 'Không lưu được đối chiếu. Vui lòng thử lại.')); }
    finally { setSaving(false); }
  };

  return (
    <Dialog title="Đối chiếu với phương án xử lý" icon="info" tone="info" width={560} onClose={onClose}
      description={`${line.contractCode} · ${line.serviceName} · ${line.performedAt ? formatDate(line.performedAt) : ''}`}
      actions={<>
        <Button variant="secondary" onClick={onClose} disabled={saving}>Hủy</Button>
        <Button onClick={save} disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu'}</Button>
      </>}>
      <fieldset className="billing-marks">
        <legend>Kết quả đối chiếu</legend>
        {(Object.keys(MARK) as BillingMark[]).map((value) => (
          <label key={value}>
            <input type="radio" name="billing-mark" value={value} checked={mark === value} onChange={() => { setMark(value); setError(''); }} />
            {MARK[value].label}
          </label>
        ))}
      </fieldset>
      <TextAreaField label="Ghi chú" required={mark === 'needs-clarification'} rows={4} maxLength={MAX_NOTE} value={note}
        error={error || undefined} onChange={(e) => { setNote(e.target.value); setError(''); }} />
    </Dialog>
  );
}
