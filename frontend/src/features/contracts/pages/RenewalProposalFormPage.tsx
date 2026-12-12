import { ContractSidebar } from '../components/ContractRelatedRecords';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ROUTES } from '@/constants/routes';
import { formatDate, todayIso } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { contractsApi } from '../api/contractsApi';
import { renewalsApi, type ProposalInput, type RenewalProposal } from '../api/renewalsApi';
import { PROPOSAL_STATUS_BADGE } from '../utils/renewal';
import './Contracts.css';
import './Renewal.css';

type Context = {
  contractCode: string; contractTitle: string; customerName: string; startDate: string; currentEnd: string; daysLeft: number;
  proposal: RenewalProposal | null;
};
type Load = { kind: 'loading' } | { kind: 'ok'; context: Context } | { kind: 'blocked'; title: string; body: string; link?: { to: string; label: string } } | { kind: 'error' };
type Errors = Partial<Record<keyof ProposalInput | 'files', string>>;

const EMPTY: ProposalInput = {
  newEndDate: '', adjustPrice: false, adjustTerms: false, adjustmentNote: '', discussedOn: '', contactName: '', discussionNote: '',
  overdueDebt: null, debtNote: '',
};

function inputOf(p: RenewalProposal): ProposalInput {
  return {
    newEndDate: p.newEndDate, adjustPrice: p.adjustPrice, adjustTerms: p.adjustTerms, adjustmentNote: p.adjustmentNote ?? '',
    discussedOn: p.discussedOn, contactName: p.contactName, discussionNote: p.discussionNote, overdueDebt: p.overdueDebt, debtNote: p.debtNote ?? '',
  };
}

function validate(input: ProposalInput, currentEnd: string): Errors {
  const errors: Errors = {};
  if (!input.newEndDate) errors.newEndDate = 'Nhập ngày kết thúc mới dự kiến.';
  else if (input.newEndDate <= currentEnd) errors.newEndDate = `Ngày kết thúc mới phải sau ngày kết thúc hiện hành ${formatDate(currentEnd)}.`;
  if ((input.adjustPrice || input.adjustTerms) && !input.adjustmentNote.trim()) errors.adjustmentNote = 'Mô tả nội dung điều chỉnh.';
  if (!input.discussedOn) errors.discussedOn = 'Nhập ngày trao đổi.';
  else if (input.discussedOn > todayIso()) errors.discussedOn = 'Ngày trao đổi không được sau hôm nay.';
  if (!input.contactName.trim()) errors.contactName = 'Nhập người liên hệ.';
  if (!input.discussionNote.trim()) errors.discussionNote = 'Nhập nội dung trao đổi.';
  if (input.overdueDebt === null) errors.overdueDebt = 'Chọn tình hình công nợ.';
  return errors;
}

/** Lập hoặc sửa đề xuất gia hạn hợp đồng. */
export function RenewalProposalFormPage() {
  const { code = '', proposalCode } = useParams();
  const navigate = useNavigate();
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const [input, setInput] = useState<ProposalInput>(EMPTY);
  const [files, setFiles] = useState<File[]>([]);
  const [removed, setRemoved] = useState<string[]>([]);
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<{ title: string; body: string; link?: { to: string; label: string } } | null>(null);
  const [saving, setSaving] = useState<'draft' | 'submit' | null>(null);
  const picker = useRef<HTMLInputElement>(null);

  useEffect(() => {
    let active = true;
    setLoad({ kind: 'loading' });
    const task = proposalCode
      ? renewalsApi.get(proposalCode).then((p): Load => {
          setInput(inputOf(p));
          if (!p.actions.edit) return { kind: 'blocked', title: 'Đề xuất không còn sửa được', body: `Đề xuất ${p.code} đang ở trạng thái ${PROPOSAL_STATUS_BADGE[p.status].label}.`, link: { to: ROUTES.renewalDetail(p.code), label: 'Mở đề xuất' } };
          return { kind: 'ok', context: { contractCode: p.contractCode, contractTitle: p.contractTitle, customerName: p.customerName, startDate: p.startDate, currentEnd: p.currentEnd, daysLeft: p.daysLeft, proposal: p } };
        })
      : Promise.all([contractsApi.getDetail({ code }), renewalsApi.view(code)]).then(([contract, renewal]): Load => {
          if (renewal.openProposal)
            return { kind: 'blocked', title: 'Hợp đồng đã có đề xuất gia hạn đang xử lý', body: `Đề xuất ${renewal.openProposal.code} đang ở trạng thái ${PROPOSAL_STATUS_BADGE[renewal.openProposal.status].label}. Không tạo đề xuất mới.`, link: { to: ROUTES.renewalDetail(renewal.openProposal.code), label: 'Mở đề xuất' } };
          if (!renewal.canPropose)
            return { kind: 'blocked', title: 'Hợp đồng không đủ điều kiện đề xuất gia hạn', body: 'Chỉ người phụ trách được đề xuất gia hạn hợp đồng đang Có hiệu lực.' };
          return { kind: 'ok', context: { contractCode: contract.code, contractTitle: contract.title, customerName: contract.customerName, startDate: contract.effectiveFrom, currentEnd: renewal.currentEnd, daysLeft: renewal.daysLeft ?? 0, proposal: null } };
        });
    task.then((next) => active && setLoad(next)).catch(() => active && setLoad({ kind: 'error' }));
    return () => { active = false; };
  }, [code, proposalCode, retry]);

  const contractCode = load.kind === 'ok' ? load.context.contractCode : code;
  const breadcrumb = (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <Link to={ROUTES.contracts}>Hợp đồng</Link><span className="breadcrumb__separator">/</span>
      {contractCode && <><Link to={ROUTES.contractDetail(contractCode)}>{contractCode}</Link><span className="breadcrumb__separator">/</span></>}
      <span className="breadcrumb__current" aria-current="page">{proposalCode ? `Sửa ${proposalCode}` : 'Đề xuất gia hạn'}</span>
    </nav>
  );
  if (load.kind === 'loading') return <>{breadcrumb}<p className="contract-loading" role="status">Đang tải thông tin hợp đồng…</p></>;
  if (load.kind === 'error')
    return <>{breadcrumb}<Alert tone="danger" title="Không tải được thông tin" action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>Hãy thử lại.</Alert></>;
  if (load.kind === 'blocked')
    return <>{breadcrumb}<Alert tone="warning" title={load.title} action={load.link && <Link className="alert__link" to={load.link.to}>{load.link.label}</Link>}>{load.body}</Alert></>;

  const { context } = load;
  const set = <K extends keyof ProposalInput>(key: K, value: ProposalInput[K]) => {
    setInput((current) => ({ ...current, [key]: value }));
    setErrors((current) => ({ ...current, [key]: undefined }));
  };
  const keptFiles = context.proposal?.files.filter((f) => !removed.includes(f.id)) ?? [];

  async function save(submit: boolean, event?: FormEvent) {
    event?.preventDefault();
    setFailure(null);
    const local = validate(input, context.currentEnd);
    setErrors(local);
    if (Object.keys(local).length) {
      setFailure({ title: 'Thông tin chưa hợp lệ', body: 'Sửa các trường được đánh dấu rồi gửi lại.' });
      return;
    }
    setSaving(submit ? 'submit' : 'draft');
    try {
      const result = context.proposal
        ? await renewalsApi.update(context.proposal.code, context.proposal.version, input, submit, files, removed)
        : await renewalsApi.create(context.contractCode, input, submit, files);
      navigate(ROUTES.renewalDetail(result.code), { replace: true, state: { saved: submit ? 'submitted' : 'draft' } });
    } catch (error) {
      if (!(error instanceof ApiError)) setFailure({ title: 'Không thể lưu đề xuất', body: 'Mất kết nối. Đề xuất chưa được lưu; hãy thử lại.' });
      else if (error.code === 'VALIDATION') {
        setErrors((error.details.fieldErrors ?? {}) as Errors);
        setFailure({ title: 'Thông tin chưa hợp lệ', body: 'Sửa các trường được đánh dấu rồi gửi lại.' });
      } else if (error.code === 'RENEWAL_OPEN_EXISTS')
        setFailure({ title: 'Hợp đồng đã có đề xuất gia hạn đang xử lý', body: `Đề xuất ${String(error.details.code ?? '')} đang được xử lý. Không tạo đề xuất mới.`, link: error.details.code ? { to: ROUTES.renewalDetail(String(error.details.code)), label: 'Mở đề xuất' } : undefined });
      else if (error.code === 'CONTRACT_NOT_ACTIVE')
        setFailure({ title: 'Hợp đồng không còn Có hiệu lực', body: 'Không thể đề xuất gia hạn hợp đồng ở trạng thái hiện tại.' });
      else if (error.code === 'CONFLICT')
        setFailure({ title: 'Đề xuất đã thay đổi', body: 'Đề xuất vừa được cập nhật bởi người khác. Tải lại để xem nội dung mới nhất.' });
      else if (error.code === 'NO_APPROVER')
        setFailure({ title: 'Chưa xác định được Trưởng phòng Kinh doanh', body: 'Phòng sở hữu hợp đồng chưa có Trưởng phòng đang hoạt động. Lưu nháp và liên hệ Quản trị hệ thống.' });
      else if (error.status === 403) setFailure({ title: 'Không đủ quyền', body: 'Chỉ người phụ trách hợp đồng được đề xuất gia hạn.' });
      else setFailure({ title: 'Không thể lưu đề xuất', body: 'Hệ thống chưa lưu đề xuất; hãy thử lại.' });
    } finally {
      setSaving(null);
    }
  }

  return (
    <>
      {breadcrumb}
      <div className="page-header">
        <div className="page-header__title">
          <h1>{context.proposal ? `Sửa đề xuất gia hạn ${context.proposal.code}` : 'Đề xuất gia hạn hợp đồng'}</h1>
          <p>Đề xuất được Trưởng phòng Kinh doanh quyết định trước khi lập phụ lục gia hạn. Hợp đồng gốc giữ nguyên ngày kết thúc.</p>
        </div>
      </div>
      {context.proposal?.status === 'AwaitingPayment' && (
        <Alert tone="warning" title="Chờ khách hàng thanh toán">
          Hạn thanh toán {context.proposal.paymentDueDate ? formatDate(context.proposal.paymentDueDate) : '—'}. Khi Phòng Kế toán xác nhận khách hàng đã thanh toán, cập nhật tình hình công nợ và gửi lại.
        </Alert>
      )}
      {failure && <Alert tone="danger" title={failure.title} action={failure.link && <Link className="alert__link" to={failure.link.to}>{failure.link.label}</Link>}>{failure.body}</Alert>}
      <form className="renewal-form" noValidate onSubmit={(event) => void save(true, event)}>
        <div className="contract-layout">
          <div className="renewal-form__main">
            <section className="contract-card contract-section">
              <h2 className="renewal-card__title">Thông tin hợp đồng</h2>
              <dl className="contract-summary">
                <div><dt>Hợp đồng</dt><dd>{context.contractCode} · {context.contractTitle}</dd></div>
                <div><dt>Khách hàng</dt><dd>{context.customerName}</dd></div>
                <div><dt>Hiệu lực hiện hành</dt><dd>{formatDate(context.startDate)} – {formatDate(context.currentEnd)}</dd></div>
                <div><dt>Còn lại</dt><dd>{context.daysLeft} ngày</dd></div>
              </dl>
            </section>
            <section className="contract-card contract-section">
              <h2 className="renewal-card__title">Phương án gia hạn</h2>
              <div className="contract-grid">
                <InputField label="Ngày kết thúc mới dự kiến" required type="date" value={input.newEndDate} min={context.currentEnd}
                  error={errors.newEndDate} hint={`Sau ngày kết thúc hiện hành ${formatDate(context.currentEnd)}`} onChange={(e) => set('newEndDate', e.target.value)} />
                <fieldset className="renewal-choices renewal-choices--row">
                  <legend className="field__label">Nội dung điều chỉnh kèm theo <span className="field__required">*</span></legend>
                  <label><input type="checkbox" checked={!input.adjustPrice && !input.adjustTerms}
                    onChange={(e) => { if (e.target.checked) { set('adjustPrice', false); set('adjustTerms', false); } }} />Không điều chỉnh</label>
                  <label><input type="checkbox" checked={input.adjustPrice} onChange={(e) => set('adjustPrice', e.target.checked)} />Điều chỉnh đơn giá</label>
                  <label><input type="checkbox" checked={input.adjustTerms} onChange={(e) => set('adjustTerms', e.target.checked)} />Điều chỉnh điều khoản khác</label>
                </fieldset>
                <div className="contract-span-2">
                  <TextAreaField label="Mô tả điều chỉnh" rows={3} maxLength={4000} value={input.adjustmentNote} error={errors.adjustmentNote}
                    required={input.adjustPrice || input.adjustTerms} onChange={(e) => set('adjustmentNote', e.target.value)} />
                </div>
              </div>
            </section>
            <section className="contract-card contract-section">
              <h2 className="renewal-card__title">Kết quả trao đổi với khách hàng</h2>
              <div className="contract-grid">
                <InputField label="Ngày trao đổi" required type="date" max={todayIso()} value={input.discussedOn} error={errors.discussedOn}
                  onChange={(e) => set('discussedOn', e.target.value)} />
                <InputField label="Người liên hệ" required maxLength={200} value={input.contactName} error={errors.contactName}
                  onChange={(e) => set('contactName', e.target.value)} />
                <div className="contract-span-2">
                  <TextAreaField label="Nội dung" required rows={3} maxLength={4000} value={input.discussionNote} error={errors.discussionNote}
                    onChange={(e) => set('discussionNote', e.target.value)} />
                </div>
              </div>
            </section>
            <section className="contract-card contract-section">
              <div>
                <h2 className="renewal-card__title">Tình hình công nợ</h2>
                <p className="side-card__subtitle">Theo xác nhận của Phòng Kế toán</p>
              </div>
              <div className="renewal-choices renewal-choices--row" role="radiogroup" aria-label="Tình hình công nợ" aria-invalid={!!errors.overdueDebt || undefined}>
                <label><input type="radio" name="overdue" checked={input.overdueDebt === false} onChange={() => set('overdueDebt', false)} />Không có công nợ quá hạn</label>
                <label><input type="radio" name="overdue" checked={input.overdueDebt === true} onChange={() => set('overdueDebt', true)} />Có công nợ quá hạn</label>
              </div>
              {errors.overdueDebt && <p className="field__error">{errors.overdueDebt}</p>}
              <InputField label="Ghi chú" maxLength={4000} value={input.debtNote} onChange={(e) => set('debtNote', e.target.value)} />
            </section>
          </div>
          <ContractSidebar records={{ code: context.contractCode, showLockedVolume: true }}>
            <section className="side-card">
              <h2 className="side-card__title">Tài liệu đính kèm</h2>
              <p className="side-card__subtitle">Không bắt buộc</p>
              {keptFiles.map((f) => (
                <div key={f.id} className="renewal-file">
                  <span>{f.name}</span>
                  <button type="button" className="contract-link" onClick={() => setRemoved((r) => [...r, f.id])}>Bỏ</button>
                </div>
              ))}
              {files.map((f, i) => (
                <div key={`${f.name}-${i}`} className="renewal-file">
                  <span>{f.name}</span>
                  <button type="button" className="contract-link" onClick={() => setFiles((list) => list.filter((_, n) => n !== i))}>Bỏ</button>
                </div>
              ))}
              <input ref={picker} type="file" multiple hidden onChange={(e) => {
                const picked = Array.from(e.target.files ?? []);
                e.target.value = '';
                if (picked.some((f) => f.size > 20 * 1024 * 1024)) { setErrors((c) => ({ ...c, files: 'Mỗi tệp không quá 20 MB.' })); return; }
                setErrors((c) => ({ ...c, files: undefined }));
                setFiles((list) => [...list, ...picked]);
              }} />
              <div><Button type="button" variant="secondary" disabled={saving !== null} onClick={() => picker.current?.click()}>Tải tệp lên</Button></div>
              {errors.files && <p className="field__error">{errors.files}</p>}
            </section>
          </ContractSidebar>
        </div>
        <div className="renewal-form__actions">
          <Button type="button" variant="secondary" disabled={saving !== null}
            onClick={() => navigate(context.proposal ? ROUTES.renewalDetail(context.proposal.code) : ROUTES.contractDetail(context.contractCode))}>Hủy</Button>
          <Button type="button" variant="secondary" disabled={saving !== null} onClick={() => void save(false)}>
            {saving === 'draft' ? 'Đang lưu…' : 'Lưu nháp'}
          </Button>
          <Button type="submit" disabled={saving !== null}>{saving === 'submit' ? 'Đang gửi…' : 'Gửi Trưởng phòng'}</Button>
        </div>
      </form>
    </>
  );
}
