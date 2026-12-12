import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useUnsavedChanges } from '@/app/providers/SessionProvider';
import { Alert } from '@/components/feedback/Alert';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { InputField } from '@/components/form/InputField';
import { MultiSelectField, SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, todayIso } from '@/utils/format';
import { contractExitApi, type ExitAction, type ExitBasis, type ExitCase, type ExitDraft, type ExitKind, type ExitOptions, type ExitStage, type ExitTask } from '../api/contractExitApi';
import { ApiError } from '../api/contractHttp';
import { ContractApprovalPanel } from '../components/ContractApprovalPanel';
import { ContractSection, Summary } from '../components/ContractFormParts';
import { documentBadge, documentErrorMessage } from '../utils/documentPresentation';
import { ConfirmedResults, ExitResultFields, checkResult, initialResult, type ExitResult } from './ExitResultFields';
import { ExitContextPanel, ReviewGuide } from './ExitContextPanel';
import './Contracts.css';
import './ContractExit.css';

const EXIT_PATH = ROUTES.contractExits;
const exitDetail = ROUTES.contractExit;

const KINDS = { cancellation: 'Hủy ngang', termination: 'Chấm dứt trước hạn' };
const STAGES = { legal: 'Pháp chế', operations: 'Khai thác', accounting: 'Kế toán' };
const STAGE_NAMES = { legal: 'Yêu cầu rà soát pháp lý', operations: 'Yêu cầu xác nhận sản lượng và chi phí', accounting: 'Yêu cầu xác nhận nghĩa vụ tài chính' };
const STATUS: Record<string, string> = {
  draft: 'Nháp', review: 'Chờ xác nhận', accounting: 'Chờ xác nhận', 'revision-requested': 'Bổ sung',
  negotiating: 'Đang đàm phán', ready: 'Đã xác nhận',
};
const TASK_STATUS: Record<string, string> = {
  unassigned: 'Chờ xác nhận', 'in-progress': 'Chờ xác nhận', 'revision-requested': 'Bổ sung',
  negotiating: 'Đang đàm phán', confirmed: 'Đã xác nhận',
};
const DOCUMENT_STATUS: Record<string, string> = {
  'under-review': 'Chờ Giám đốc duyệt', rejected: 'Giám đốc từ chối',
  approved: 'Đã duyệt, chờ ký', signing: 'Đang ký', signed: 'Đã ký',
};
const DOCUMENT_NAME = { cancellation: 'Thỏa thuận hủy ngang', termination: 'Biên bản chấm dứt' };
const caseLabel = (record: ExitCase) => record.parentStatus === 'cancelled' && record.document?.status === 'signed' ? 'Hoàn tất, hợp đồng đã hủy'
  : record.parentStatus === 'terminated' ? 'Hoàn tất, hợp đồng đã chấm dứt'
  : record.document ? DOCUMENT_STATUS[record.document.status] ?? record.document.status : STATUS[record.status] ?? record.status;
const boardComment = (record: ExitCase) => record.document?.rounds.at(-1)?.steps.find(step => step.comment)?.comment;
const OUTCOMES = [{ value: 'agreed', label: 'Đã thống nhất' }, { value: 'not-agreed', label: 'Chưa thống nhất' }];
const OTHER = 'Khác (ghi rõ ở phần mô tả)';
const SUPPLEMENT_ITEMS = ['Văn bản đề nghị của khách hàng', 'Ngày đề nghị hoặc ngày dự kiến', 'Lý do hủy/chấm dứt', 'Bên đề nghị',
  'Biên bản làm việc với khách hàng', 'Tài liệu chứng minh khác', OTHER];
const NEGOTIATION_ITEMS: Record<ExitStage, string[]> = {
  legal: ['Phí hủy ngang/chấm dứt', 'Phạt vi phạm', 'Bồi thường thiệt hại', 'Miễn trừ trách nhiệm', 'Điều khoản hợp đồng chưa quy định', 'Bên chịu trách nhiệm', OTHER],
  operations: ['Ngày ngừng dịch vụ', 'Sản lượng hoặc kỳ chưa chốt', 'Chi phí chuẩn bị vận hành đã phát sinh', 'Thời hạn quyết toán bổ sung', OTHER],
  accounting: ['Số tiền phải thu/phải trả', 'Công nợ còn lại', 'Hạn thanh toán', 'Hoàn cọc/hoàn tiền', 'Bảng thanh toán đã phát hành', OTHER],
};
const roundTitle = (round: { type?: string }) => round.type === 'supplement' ? 'Yêu cầu bổ sung' : 'Yêu cầu đàm phán';
const PARTIES = [{ value: 'customer', label: 'Khách hàng' }, { value: 'company', label: 'Doanh nghiệp' }, { value: 'both', label: 'Cả hai bên' }];
const showDate = (value: string | null | undefined) => value ? formatDate(value) : '—';
const ERRORS: Record<string, string> = {
  CONTRACT_EXIT_INELIGIBLE: 'Trạng thái hoặc thời hạn hợp đồng không còn phù hợp với loại đề nghị.',
  CONTRACT_EXIT_BASIS_CHANGED: 'Căn cứ đã thay đổi. Làm mới hồ sơ và kiểm tra lại trước khi xác nhận.',
  CONTRACT_EXIT_BASIS_UNAVAILABLE: 'Chưa đủ căn cứ để xác nhận chính thức.',
  CONTRACT_EXIT_VOLUME_ACTIVITY_EXISTS: 'Đã ghi nhận sản lượng. Không thể xác nhận không phát sinh; hãy đối soát hoặc chọn quyết toán bổ sung.',
  CONTRACT_EXIT_RESOLUTION_REQUIRED: 'Phân loại và ghi căn cứ xử lý cho tất cả các kỳ sản lượng và bảng thanh toán.',
  CONTRACT_EXIT_RESOLUTION_INVALID: 'Kiểm tra phân loại, căn cứ, hạn và bên phụ trách của từng khoản. Hạn bổ sung không trước ngày chấm dứt; chỉ bảng đủ điều kiện được đưa vào phải thu.',
  CONTRACT_EXIT_WAITING_FOR_CONFIRMATION: 'Hồ sơ đang chờ Pháp chế và Khai thác xác nhận chính thức.',
  CONTRACT_EXIT_LEGAL_RESULT_REQUIRED: 'Bổ sung điều khoản, bên chịu nghĩa vụ, loại nghĩa vụ và căn cứ tính.',
  CONTRACT_EXIT_COSTS_REQUIRED: 'Nhập khoản chi phí vận hành hoặc xác nhận không phát sinh chi phí.',
  CONTRACT_EXIT_INVALID_COST: 'Kiểm tra nội dung chi phí, ngày, số tiền và chứng từ đi kèm.',
  CONTRACT_EXIT_CHARGES_REQUIRED: 'Nhập các khoản nghĩa vụ cần xác nhận.',
  CONTRACT_EXIT_INVALID_CHARGE: 'Kiểm tra loại, số tiền, chiều phải thu/phải trả, căn cứ và hạn thanh toán từng khoản. Hoàn cọc/hoàn tiền luôn là phải trả.',
  CONTRACT_EXIT_DUPLICATE_CHARGE: 'Có khoản nghĩa vụ bị tính trùng.',
  CONTRACT_EXIT_DUPLICATE_STATEMENT_FAMILY: 'Không thể tính đồng thời bảng thanh toán gốc và bảng điều chỉnh cùng nhóm. Đối soát và chọn bảng đại diện cho nghĩa vụ còn lại.',
  CONTRACT_EXIT_UNBILLED_RESOLUTION_CONFLICT: 'Kỳ sản lượng được tính tự động đang có phân loại chưa phù hợp. Hoàn tất đối soát các kỳ được tính hoặc bỏ tính tự động và ghi phương án xử lý.',
  CONTRACT_EXIT_DEBT_EVIDENCE_REQUIRED: 'Công nợ khác lớn hơn 0 cần chiều công nợ và chứng từ đối chiếu thuộc hồ sơ.',
  CONTRACT_EXIT_NO_CHARGES_BASIS_REQUIRED: 'Nhập căn cứ không phát sinh phí/phạt/nghĩa vụ khác.',
  CONTRACT_EXIT_ALREADY_SENT: 'Yêu cầu đã được gửi. Làm mới để xem trạng thái hiện tại.',
  CONTRACT_EXIT_RESPONSE_REQUIRED: 'Trả lời từng yêu cầu bổ sung ở mục “Yêu cầu bổ sung và đàm phán” trước khi gửi lại.',
  CONTRACT_EXIT_BASIS_IMMUTABLE: 'Hồ sơ đã gửi chỉ cho bổ sung thông tin. Căn cứ và ngày đề nghị cần được rà soát lại.',
  CONTRACT_EXIT_STATUS: 'Trạng thái hồ sơ không cho phép thao tác này.',
  CONTRACT_EXIT_TASK_STATUS: 'Bước này đang chờ Kinh doanh (bổ sung/đàm phán) hoặc đã đổi trạng thái. Hãy làm mới hồ sơ.',
  CONTRACT_EXIT_INVALID_ASSIGNMENT: 'Người được chọn chưa đủ điều kiện nhận yêu cầu.',
  CONTRACT_EXIT_SCOPE_REQUIRED: 'Ngày chấm dứt phải trùng ngày hiệu lực hồ sơ; nhập phạm vi và phương án quyết toán toàn bộ hợp đồng.',
  CONTRACT_EXIT_EFFECTIVE_DATE_PASSED: 'Ngày hiệu lực dự kiến đã qua nhưng văn bản chưa được ký đầy đủ. Thống nhất lại ngày hiệu lực và trình duyệt lại; không tự hồi tố.',
  CONTRACT_EXIT_PREPARATION_REVIEW_REQUIRED: 'Khai thác cần xác nhận đã rà soát cam kết và chi phí chuẩn bị, kể cả khi không có sản lượng thực tế.',
  CONTRACT_EXIT_PREPARATION_INVALID: 'Kiểm tra hạng mục cam kết/chuẩn bị, ngày thực hiện, giá trị tham chiếu và phần thu hồi.',
  CONTRACT_EXIT_PREPARATION_BASIS_REQUIRED: 'Khoản cam kết hoặc chuẩn bị cần liên kết mục Pháp lý đúng nhóm nghĩa vụ và hạng mục Khai thác tương ứng. Tách cam kết và chi phí chuẩn bị thành hai mục riêng.',
  CONTRACT_EXIT_SUPPLEMENTAL_REQUIRED: 'Nhập hạn và bên phụ trách quyết toán bổ sung.',
  CONTRACT_EXIT_INVALID_STATEMENT: 'Kiểm tra kỳ thanh toán, số dư và chứng từ đối soát của các kỳ đã chọn.',
  CONTRACT_EXIT_STATEMENT_INVALID: 'Kỳ thanh toán không hợp lệ hoặc bị chọn trùng. Kiểm tra số dư và chứng từ đối soát.',
  CONTRACT_EXIT_ADDITIONAL_DEBT_BASIS_REQUIRED: 'Nhập căn cứ công nợ khác, không bao gồm số tiền của các kỳ đã chọn.',
  CONTRACT_EXIT_IN_APPROVAL: 'Hồ sơ đang trình Giám đốc hoặc đang ký nên không sửa được.',
  CONTRACT_EXIT_NOT_READY: 'Cần Pháp chế, Khai thác và Kế toán xác nhận đủ trước khi trình Giám đốc.',
  CONTRACT_EXIT_VOLUME_NOT_SETTLED: 'Sản lượng chưa chốt. Chọn phương án quyết toán bổ sung hoặc hoàn tất bản khóa thực tế.',
};

function ExitBadge({ status, task }: { status: string; task?: ExitTask }) {
  const label = (task ? TASK_STATUS : STATUS)[status] ?? status;
  const tone = ['confirmed', 'ready'].includes(status) ? 'success' : ['revision-requested', 'negotiating'].includes(status) ? 'warning' : 'neutral';
  return <StatusBadge label={label} tone={tone} />;
}

function Header({ title, description, children }: { title: string; description?: string; children?: ReactNode }) {
  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn"><Link to={EXIT_PATH}>Hủy ngang / chấm dứt</Link><span className="breadcrumb__separator">/</span><span aria-current="page">{title}</span></nav>
    <div className="page-header contract-exit-header"><div className="page-header__title"><h1>{title}</h1>{description && <p>{description}</p>}</div>{children && <div className="page-header__actions">{children}</div>}</div>
  </>;
}

function Failure({ error }: { error: unknown }) {
  if (!error) return null;
  const fields = error instanceof ApiError && error.details.fieldErrors;
  const messages = fields && typeof fields === 'object' ? Object.values(fields).filter((value): value is string => typeof value === 'string') : [];
  const message = error instanceof ApiError ? ERRORS[error.code] : undefined;
  const details = error instanceof ApiError && Array.isArray(error.details.issues) ? error.details.issues.filter((value): value is string => typeof value === 'string') : [];
  return <Alert tone="danger" title="Không thể hoàn tất thao tác">{messages.join(' ') || message || documentErrorMessage(error)}
    {details.length > 0 && <ul>{details.map(issue => <li key={issue}>{issue}</li>)}</ul>}
  </Alert>;
}

const columns: Column<ExitCase>[] = [
  { key: 'code', header: 'Mã hồ sơ', render: row => <Link className="contract-list__code" to={exitDetail(row.code)}>{row.code}</Link> },
  { key: 'kind', header: 'Loại đề nghị', render: row => KINDS[row.kind] },
  { key: 'contract', header: 'Hợp đồng · Khách hàng', render: row => <span className="contract-list__stack"><strong>{row.contractCode}</strong><small>{row.customerName}</small></span> },
  { key: 'date', header: 'Ngày dự kiến', render: row => showDate(row.effectiveOn) },
  { key: 'status', header: 'Trạng thái', render: row => <ExitBadge status={row.status} /> },
];

export function ContractExitListPage() {
  const { user } = useAuth();
  const stage = exitStage(user?.primaryRole.code);
  const [rows, setRows] = useState<ExitCase[] | null>(null);
  const [error, setError] = useState<unknown>();
  const [reload, setReload] = useState(0);
  const [filter, setFilter] = useState('all');
  useEffect(() => {
    const controller = new AbortController();
    setError(undefined);
    setRows(null);
    contractExitApi.list(controller.signal).then(next => {
      if (!controller.signal.aborted) setRows(next);
    }).catch(cause => {
      if (!controller.signal.aborted) setError(cause);
    });
    return () => controller.abort();
  }, [reload, user?.id]);
  const filtered = rows?.filter(row => {
    const currentTask = stage ? row.tasks.find(task => task.stage === stage) : undefined;
    const status = stage ? currentTask?.status : row.status;
    return status && (filter === 'all' || (filter === 'confirmed' ? ['confirmed', 'ready'].includes(status) : !['confirmed', 'ready'].includes(status)));
  });
  return <>
    <Header title={stage ? STAGE_NAMES[stage] : 'Hồ sơ hủy ngang / chấm dứt'} description="Theo dõi hồ sơ và các yêu cầu trong phạm vi của bạn.">
      <Button variant="secondary" onClick={() => { setError(undefined); setReload(n => n + 1); }}>Làm mới</Button>
    </Header>
    <Failure error={error} />
    <section className="contract-card" aria-busy={!rows && !error}>
      <div className="contract-filters"><SelectField label="Trạng thái" placeholder="Chọn trạng thái" value={filter} onChange={setFilter} options={[
        { value: 'all', label: 'Tất cả' }, { value: 'open', label: 'Cần xử lý' }, { value: 'confirmed', label: 'Đã xác nhận' },
      ]} /></div>
      {!rows && !error ? <p role="status" className="contract-loading">Đang tải hồ sơ…</p> : <DataTable
        columns={stage ? columns.map(column => column.key === 'status' ? {
          ...column, render: (row: ExitCase) => <ExitBadge status={row.tasks.find(task => task.stage === stage)?.status ?? row.status} task={row.tasks.find(task => task.stage === stage)} />,
        } : column) : columns} rows={filtered ?? []} rowKey={row => row.code} emptyText="Không có hồ sơ trong phạm vi này." />}
    </section>
  </>;
}

function ParentSummary({ record }: { record: ExitOptions }) {
  return <ContractSection title="Thông tin hợp đồng gốc"><dl className="contract-summary">
    <Summary label="Mã hợp đồng" value={record.code} />
    <Summary label="Tên hợp đồng" value={record.title} />
    <Summary label="Khách hàng" value={record.customerName} />
    <Summary label="Ngày ký" value={showDate(record.signedOn)} />
    <Summary label="Thời gian hiệu lực" value={`${showDate(record.startDate)} – ${showDate(record.endDate)}`} />
    <Summary label="Trạng thái" value={documentBadge(record.status).label} />
  </dl></ContractSection>;
}

function Notice({ draft, required }: { draft: ExitDraft; required?: number | null }) {
  if (draft.kind !== 'termination') return null;
  const actual = (Date.parse(draft.effectiveOn) - Date.parse(draft.requestedOn)) / 86400000;
  const haveActual = Number.isFinite(actual);
  if (haveActual && actual < 0) return <Alert tone="danger" title="Ngày chấm dứt chưa hợp lệ">Ngày chấm dứt phải bằng hoặc sau ngày đề nghị.</Alert>;
  if (!haveActual) return null;
  const warning = required != null && actual < required;
  return <Alert tone={warning ? 'warning' : 'info'} title="Thời hạn báo trước">
    {required != null ? `Theo hợp đồng: ${required} ngày. ` : ''}Báo trước thực tế: {actual} ngày.
  </Alert>;
}

type DraftErrors = Partial<Record<'title' | 'requestingParty' | 'requestedOn' | 'effectiveOn' | 'reason', string>>;
type DraftScope = { signedOn?: string | null; startDate: string; endDate: string };

function DraftFields({ draft, onChange, busy, required, errors = {} }: { draft: ExitDraft; onChange: (draft: ExitDraft) => void; busy: boolean; required?: number | null; errors?: DraftErrors }) {
  const change = (field: keyof ExitDraft, value: string) => onChange({ ...draft, [field]: value });
  const cancellation = draft.kind === 'cancellation';
  return <ContractSection title="Thông tin đề nghị">
    <div className="contract-grid">
      <InputField label="Tên hồ sơ" required maxLength={500} value={draft.title} disabled={busy} error={errors.title}
        hint={cancellation ? 'Ví dụ: Hủy ngang HĐ 2026/015 do khách hàng thay đổi kế hoạch.' : 'Ví dụ: Chấm dứt trước hạn HĐ 2025/120 theo đề nghị của khách hàng.'}
        onChange={event => change('title', event.target.value)} />
      <SelectField label="Bên đề nghị" required value={draft.requestingParty} disabled={busy} placeholder="Chọn bên đề nghị" options={PARTIES} error={errors.requestingParty} onChange={value => change('requestingParty', value)} />
      <InputField type="date" label="Ngày nhận/lập đề nghị" required value={draft.requestedOn} max={todayIso()} disabled={busy} error={errors.requestedOn}
        hint="Ngày bên đề nghị gửi yêu cầu; không sau hôm nay." onChange={event => change('requestedOn', event.target.value)} />
      <InputField type="date" label={cancellation ? 'Ngày hủy dự kiến' : 'Ngày chấm dứt dự kiến'} required value={draft.effectiveOn} disabled={busy} error={errors.effectiveOn}
        hint={cancellation ? 'Phải trước ngày hợp đồng bắt đầu hiệu lực.' : 'Trong thời hạn hiệu lực của hợp đồng.'} onChange={event => change('effectiveOn', event.target.value)} />
    </div>
    <Notice draft={draft} required={required} />
    <TextAreaField label={cancellation ? 'Lý do hủy' : 'Lý do chấm dứt'} required maxLength={4000} rows={4} value={draft.reason} disabled={busy} error={errors.reason} onChange={event => change('reason', event.target.value)} />
  </ContractSection>;
}

function draftErrors(draft: ExitDraft, scope: DraftScope): DraftErrors {
  const errors: DraftErrors = {};
  const today = todayIso();
  if (!draft.title.trim()) errors.title = 'Nhập tên hồ sơ.';
  if (!draft.requestingParty) errors.requestingParty = 'Chọn bên đề nghị.';
  if (!draft.requestedOn) errors.requestedOn = 'Chọn ngày đề nghị.';
  else if (draft.requestedOn > today) errors.requestedOn = 'Không được sau hôm nay.';
  else if (draft.kind === 'cancellation' && scope.signedOn && draft.requestedOn < scope.signedOn) errors.requestedOn = `Không trước ngày ký ${showDate(scope.signedOn)}.`;
  if (!draft.effectiveOn) errors.effectiveOn = 'Chọn ngày dự kiến.';
  else if (draft.requestedOn && draft.effectiveOn < draft.requestedOn) errors.effectiveOn = 'Không trước ngày đề nghị.';
  else if (draft.kind === 'cancellation' && draft.effectiveOn >= scope.startDate) errors.effectiveOn = `Phải trước ngày hiệu lực ${showDate(scope.startDate)}.`;
  else if (draft.kind === 'termination' && (draft.effectiveOn < scope.startDate || draft.effectiveOn >= scope.endDate))
    errors.effectiveOn = `Từ ${showDate(scope.startDate)} đến trước ${showDate(scope.endDate)}.`;
  if (!draft.reason.trim()) errors.reason = 'Nhập lý do.';
  return errors;
}

function InvalidNotice({ count, general = [] }: { count: number; general?: string[] }) {
  if (!count && !general.length) return null;
  return <Alert tone="danger" title="Chưa thể thực hiện">
    {count > 0 && <p>Còn {count} ô chưa hợp lệ (viền đỏ). Bổ sung rồi bấm lại.</p>}
    {general.length > 0 && <ul>{general.map(issue => <li key={issue}>{issue}</li>)}</ul>}
  </Alert>;
}

/** Đưa ô lỗi đầu tiên vào tầm nhìn sau khi giao diện đã tô đỏ. */
function focusFirstInvalid() {
  requestAnimationFrame(() => {
    const box = document.querySelector<HTMLElement>('.field__box--error') ?? document.querySelector<HTMLElement>('.alert--danger');
    box?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    box?.querySelector<HTMLElement>('input, select, textarea, button')?.focus({ preventScroll: true });
  });
}

export function ContractExitCreatePage({ kind }: { kind: ExitKind }) {
  const { code = '' } = useParams();
  return <CreateExit key={`${code}:${kind}`} code={code} kind={kind} />;
}

function CreateExit({ code, kind }: { code: string; kind: ExitKind }) {
  const navigate = useNavigate();
  const [options, setOptions] = useState<ExitOptions>();
  const [draft, setDraft] = useState<ExitDraft>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>();
  const [showErrors, setShowErrors] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    contractExitApi.options(code, controller.signal).then(record => {
      if (controller.signal.aborted) return;
      setOptions(record);
      setDraft({ contractCode: code, version: record.version, kind, title: `${kind === 'cancellation' ? 'Hủy ngang' : 'Chấm dứt'} hợp đồng ${record.code}`, requestingParty: 'customer', requestedOn: todayIso(), effectiveOn: '', reason: '' });
    }).catch(cause => { if (!controller.signal.aborted) setError(cause); });
    return () => controller.abort();
  }, [code, kind]);
  async function save(event: FormEvent) {
    event.preventDefault();
    if (!draft || !options || busy || options.existing) return;
    if (Object.keys(draftErrors(draft, options)).length) { setShowErrors(true); focusFirstInvalid(); return; }
    setBusy(true);
    setError(undefined);
    try {
      const saved = await contractExitApi.save(draft);
      navigate(exitDetail(saved.code), { replace: true });
    } catch (cause) { setError(cause); }
    finally { setBusy(false); }
  }
  return <>
    <Header title={kind === 'cancellation' ? 'Lập hồ sơ hủy ngang' : 'Lập hồ sơ chấm dứt hợp đồng trước thời hạn'} description="Hồ sơ được lưu nháp trước khi gửi yêu cầu xác nhận." />
    <Failure error={error} />
    {options && draft && showErrors && <InvalidNotice count={Object.keys(draftErrors(draft, options)).length} />}
    {options && draft ? <form onSubmit={save} noValidate>
      <div className="contract-layout contract-layout--exit">
        <div className="contract-card contract-form"><ParentSummary record={options} /><hr className="contract-divider" />
          {options.existing ? <Alert tone="warning" title="Hợp đồng đã có hồ sơ đang xử lý"><Link to={exitDetail(options.existing.code)}>{options.existing.code}</Link></Alert>
            : <DraftFields draft={draft} onChange={setDraft} busy={busy} required={options.noticeRequiredDays} errors={showErrors ? draftErrors(draft, options) : undefined} />}
        </div>
        <aside className="contract-layout__side"><section className="side-card"><h2 className="side-card__title">Quy trình xử lý</h2><ol>
          <li>Kinh doanh lập hồ sơ nháp và gửi yêu cầu xác nhận.</li>
          <li>Trưởng phòng Pháp chế và Trưởng phòng Khai thác phân công người xử lý (nhân viên xử lý ngay, không cần tiếp nhận); hai bộ phận xử lý song song: Pháp chế rà soát điều khoản và nghĩa vụ, Khai thác {kind === 'cancellation' ? 'tập hợp chi phí chuẩn bị vận hành' : 'chốt ngày ngừng dịch vụ và sản lượng'}.</li>
          <li>Khi cả hai đã xác nhận, Kế toán xác nhận số tiền phải thu/phải trả.</li>
          <li>Bộ phận nào cũng có thể yêu cầu Kinh doanh bổ sung hồ sơ hoặc đàm phán lại với khách hàng; Kinh doanh ghi kết quả đàm phán kèm tài liệu và hồ sơ quay về bộ phận đó.</li>
          <li>Khi ba bộ phận đã xác nhận, Kinh doanh trình Giám đốc. Giám đốc được phân công tiếp nhận văn bản, rồi duyệt hoặc từ chối kèm lý do; sau khi duyệt, Kinh doanh tạo phiên ký với khách hàng.</li>
        </ol></section></aside>
      </div>
      <div className="page-header__actions"><ButtonLink to={ROUTES.contractDetail(code)} variant="secondary">Hủy</ButtonLink>
        <Button type="submit" disabled={busy || !!options.existing}>Lưu nháp</Button></div>
    </form> : !error && <p className="contract-loading" role="status">Đang tải hợp đồng gốc…</p>}
  </>;
}

function exitStage(role?: string): ExitStage | undefined {
  if (role && ['NV_PC', 'TP_PC'].includes(role)) return 'legal';
  if (role && ['NV_KT', 'TP_KT'].includes(role)) return 'operations';
  if (role === 'NV_KTOAN') return 'accounting';
  return undefined;
}

const STAGE_GUIDE: Record<ExitStage, Record<ExitKind, string>> = {
  legal: {
    cancellation: 'Xác định điều khoản phí hủy, bên chịu chi phí và căn cứ tính. Nếu hợp đồng không quy định, ghi “Chưa có điều khoản”, đề xuất phương án và bấm “Yêu cầu đàm phán”.',
    termination: 'Xác định điều khoản chấm dứt, bên vi phạm, phạt vi phạm, bồi thường và miễn trừ (nếu có). Ghi chú cả việc không đảm bảo thời hạn báo trước.',
  },
  operations: {
    cancellation: 'Tập hợp chi phí chuẩn bị vận hành đã phát sinh từ ngày ký đến ngày hủy, mỗi khoản kèm chứng từ; hoặc xác nhận không phát sinh.',
    termination: 'Xác nhận ngày ngừng dịch vụ và phương án chốt sản lượng đến ngày đó. Kế toán chỉ bắt đầu khi Pháp chế và Khai thác đã xác nhận.',
  },
  accounting: {
    cancellation: 'Xác nhận phí hủy dựa trên chi phí Khai thác đã tập hợp và kết quả Pháp chế, phân biệt phải thu/phải trả.',
    termination: 'Phân loại từng kỳ sản lượng và bảng thanh toán, nhập công nợ khác và các khoản phí/phạt/bồi thường theo kết quả Pháp chế.',
  },
};

function StagePanel({ record, task, reload, save, onRecordUpdated }: {
  record: ExitCase; task: ExitTask; reload: number;
  save: (work: () => Promise<ExitCase>) => Promise<void>;
  onRecordUpdated: (record: ExitCase) => void;
}) {
  const { user } = useAuth();
  const assigned = task.assigneeId === user?.id;
  const assignable = record.mayAssignStage === task.stage && task.status === 'unassigned';
  const editing = assigned && task.status === 'in-progress';
  const reopenTargets = record.tasks.filter(item => item.stage !== 'accounting' && item.status === 'confirmed');
  const canReopen = editing && task.stage === 'accounting' && reopenTargets.length > 0;
  const [assignee, setAssignee] = useState(task.assigneeId ?? '');
  const [candidates, setCandidates] = useState<{ id: string; name: string }[]>([]);
  const [note, setNote] = useState(task.note ?? '');
  const [result, setResult] = useState<ExitResult>(task.result ?? initialResult(task.stage, record));
  const [basis, setBasis] = useState<ExitBasis>();
  const [targetStage, setTargetStage] = useState<ExitStage | ''>(reopenTargets.length === 1 ? reopenTargets[0].stage : '');
  const [error, setError] = useState<unknown>();
  const [working, setWorking] = useState(false);
  const [shown, setShown] = useState<'none' | 'confirm' | 'note' | 'assign' | 'reopen' | 'request'>('none');
  const [requestKind, setRequestKind] = useState<'supplement' | 'negotiate'>();
  const [requestItems, setRequestItems] = useState<string[]>([]);
  const [requestText, setRequestText] = useState('');
  const requestErrors: Record<string, string> = shown !== 'request' ? {}
    : !requestItems.length && !requestText.trim() ? { requestItems: 'Chọn ít nhất một nội dung hoặc nhập mô tả.', requestText: 'Nhập mô tả nếu không chọn nội dung.' }
    : requestItems.includes(OTHER) && !requestText.trim() ? { requestText: 'Mô tả nội dung "Khác".' } : {};
  const [currentRecord, setCurrentRecord] = useState(record);
  useEffect(() => { setCurrentRecord(record); }, [record]);
  const check = checkResult(task.stage, currentRecord, result, basis, note);
  const fieldErrors: Record<string, string> = shown === 'confirm' ? check.fields
    : shown === 'note' || shown === 'reopen' ? (note.trim() ? {} : { note: 'Nhập lý do hoặc nội dung cần bổ sung.' }) : {};
  if (shown === 'reopen' && !targetStage) fieldErrors.targetStage = 'Chọn bộ phận cần xác nhận lại.';
  const dirty = editing && (note !== (task.note ?? '') || JSON.stringify(result) !== JSON.stringify(task.result ?? initialResult(task.stage, record)));
  useUnsavedChanges(dirty ? 'Kết quả xác nhận chưa lưu' : null);
  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => { event.preventDefault(); event.returnValue = ''; };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);
  const loadBasis = editing;
  useEffect(() => {
    const controller = new AbortController();
    if (assignable) contractExitApi.candidates(record.code, task.stage, controller.signal).then(rows => {
      if (!controller.signal.aborted) setCandidates(rows);
    }).catch(cause => {
      if (!controller.signal.aborted && !(cause instanceof ApiError && cause.status === 403)) setError(cause);
    });
    setBasis(undefined);
    if (loadBasis) contractExitApi.basis(record.code, task.stage, controller.signal).then(value => {
      if (!controller.signal.aborted) setBasis(value);
    }).catch(cause => { if (!controller.signal.aborted) setError(cause); });
    return () => controller.abort();
  }, [assignable, loadBasis, record.code, record.version, task.stage, reload]);

  function blocked(kind: typeof shown) {
    const fields = kind === 'confirm' ? check.fields : {};
    const missingNote = ['note', 'reopen'].includes(kind) && !note.trim();
    const missingAssignee = kind === 'assign' && !assignee;
    const missingTarget = kind === 'reopen' && !targetStage;
    const general = kind === 'confirm' ? check.general : [];
    if (!Object.keys(fields).length && !missingNote && !missingAssignee && !missingTarget && !general.length) return false;
    setShown(kind);
    focusFirstInvalid();
    return true;
  }
  async function act(action: ExitAction) {
    if (working) return;
    if (action === 'confirm' && blocked('confirm')) return;
    if (['supplement', 'negotiate'].includes(action)) {
      const invalid = !requestItems.length && !requestText.trim() || requestItems.includes(OTHER) && !requestText.trim();
      if (invalid) { setShown('request'); focusFirstInvalid(); return; }
    }
    if (action === 'reopen' && blocked('reopen')) return;
    if (action === 'assign' && blocked('assign')) return;
    setShown('none');
    setWorking(true);
    try {
      await save(() => contractExitApi.action(record.code, task.stage, {
        action, version: currentRecord.version,
        ...(action === 'assign' ? { assigneeId: assignee } : {}),
        ...(['save', 'confirm', 'negotiate'].includes(action) ? { result, sourceVersion: basis?.version } : {}),
        ...(['save', 'confirm', 'reopen'].includes(action) ? { note } : {}),
        ...(['supplement', 'negotiate'].includes(action) ? { note: requestText.trim(), items: requestItems } : {}),
        ...(action === 'reopen' && targetStage ? { targetStage } : {}),
      }));
    } finally { setWorking(false); }
  }
  const confirmLabel = task.stage === 'operations' && record.kind === 'termination' ? 'Xác nhận phạm vi và phương án quyết toán'
    : task.stage === 'legal' ? 'Xác nhận hoàn tất rà soát' : 'Xác nhận kết quả';
  const openRound = record.negotiations?.find(round => round.stage === task.stage && round.status === 'open');
  const lastRound = record.negotiations?.filter(round => round.stage === task.stage && round.status === 'closed').at(-1);
  return <div className="contract-exit-stage"><ContractSection title={STAGE_NAMES[task.stage]}>
    <ExitBadge status={task.status} task={task} />
    {editing && <p className="side-card__subtitle">{STAGE_GUIDE[task.stage][record.kind]}</p>}
    {editing && <ReviewGuide stage={task.stage} kind={record.kind} />}
    {task.status === 'revision-requested' && <Alert tone="warning" title="Đang chờ Kinh doanh bổ sung hồ sơ">{task.note}</Alert>}
    {task.status === 'negotiating' && <Alert tone="warning" title="Đang chờ Kinh doanh đàm phán với khách hàng">{task.note ?? openRound?.topic}</Alert>}
    {editing && lastRound && <Alert tone={lastRound.outcome === 'not-agreed' ? 'warning' : 'success'}
      title={lastRound.type === 'supplement' ? 'Kinh doanh đã bổ sung' : `Kết quả đàm phán: ${OUTCOMES.find(item => item.value === lastRound.outcome)?.label ?? ''}`}>{lastRound.agreement}</Alert>}
    <Failure error={error} />
    {shown === 'confirm' && <InvalidNotice count={Object.keys(check.fields).length} general={check.general} />}
    {editing && !basis && !error && <p role="status">Đang tải căn cứ xác nhận…</p>}
    {!!error && loadBasis && <Button variant="secondary" onClick={() => {
      setError(undefined);
      void contractExitApi.basis(record.code, task.stage).then(setBasis).catch(setError);
    }}>Tải lại căn cứ</Button>}
    {assignable && <div className="contract-grid">
      <SelectField label="Người xử lý" required placeholder="Chọn người xử lý" options={candidates.map(item => ({ value: item.id, label: item.name }))} value={assignee}
        onChange={setAssignee} disabled={working} error={shown === 'assign' && !assignee ? 'Chọn người xử lý.' : undefined} />
      <div className="page-header__actions"><Button disabled={working} onClick={() => void act('assign')}>Phân công</Button></div>
    </div>}
    {editing && <ExitResultFields record={currentRecord} stage={task.stage} result={result} onChange={setResult} basis={basis}
      disabled={!editing || working} errors={fieldErrors} onUploadDebtProof={async file => {
        if (working) return;
        setWorking(true);
        setError(undefined);
        try {
          const updated = await contractExitApi.upload(record.code, currentRecord.version, file);
          setCurrentRecord(updated);
          onRecordUpdated(updated);
          const added = updated.attachments?.find(item => !currentRecord.attachments?.some(previous => previous.id === item.id));
          if (added) setResult(previous => ({ ...previous, debtAttachmentId: added.id }));
        } catch (cause) { setError(cause); }
        finally { setWorking(false); }
      }} />}
    {(editing || canReopen) ? <>
      <TextAreaField label="Nhận xét và kết luận" maxLength={4000} rows={4} value={note} disabled={working} error={fieldErrors.note}
        hint="Bắt buộc khi xác nhận hoặc yêu cầu xác nhận lại — nội dung được gửi kèm thông báo."
        onChange={event => setNote(event.target.value)} />
      {canReopen && <div id="exit-reopen"><SelectField label="Bộ phận cần xác nhận lại" placeholder="Chọn bộ phận" value={targetStage} onChange={value => setTargetStage(value as ExitStage)}
        error={fieldErrors.targetStage} options={reopenTargets.map(item => ({ value: item.stage, label: STAGES[item.stage] }))} /></div>}
      <div className="page-header__actions">
        {editing && <>
          <Button variant="secondary" disabled={working} onClick={() => void act('save')}>Lưu nháp kết quả</Button>
          <Button variant="secondary" disabled={working} onClick={() => { setRequestKind('supplement'); setRequestItems([]); setRequestText(''); setShown('none'); }}>Yêu cầu Kinh doanh bổ sung</Button>
          <Button variant="secondary" disabled={working} onClick={() => { setRequestKind('negotiate'); setRequestItems([]); setRequestText(''); setShown('none'); }}>Yêu cầu đàm phán</Button>
          <Button disabled={working} onClick={() => void act('confirm')}>{confirmLabel}</Button>
        </>}
        {canReopen && <Button variant="secondary" disabled={working} onClick={() => void act('reopen')}>Yêu cầu xác nhận lại</Button>}
      </div>
      {editing && requestKind && <div className="contract-content-readonly" ref={node => node?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })}>
        <h3>{requestKind === 'supplement' ? 'Yêu cầu Kinh doanh bổ sung' : 'Yêu cầu Kinh doanh đàm phán với khách hàng'}</h3>
        <MultiSelectField label={requestKind === 'supplement' ? 'Nội dung cần bổ sung' : 'Nội dung cần thống nhất với khách hàng'} placeholder="Chọn một hoặc nhiều nội dung"
          options={(requestKind === 'supplement' ? SUPPLEMENT_ITEMS : NEGOTIATION_ITEMS[task.stage]).map(item => ({ value: item, label: item }))}
          value={requestItems} disabled={working} error={requestErrors.requestItems} onChange={setRequestItems} />
        <TextAreaField label="Mô tả chi tiết" rows={3} maxLength={4000} value={requestText} disabled={working} error={requestErrors.requestText}
          hint={requestKind === 'supplement' ? 'Ví dụ: Cần bản scan văn bản đề nghị có chữ ký của khách hàng.' : 'Ví dụ: Hợp đồng không quy định phí chấm dứt; đề xuất khách hàng chịu 1 tháng phí dịch vụ.'}
          onChange={event => setRequestText(event.target.value)} />
        <div className="page-header__actions">
          <Button variant="secondary" disabled={working} onClick={() => { setRequestKind(undefined); setShown('none'); }}>Hủy</Button>
          <Button disabled={working} onClick={() => void act(requestKind)}>Gửi yêu cầu cho Kinh doanh</Button>
        </div>
      </div>}
    </> : task.note && task.status === 'confirmed' && <p className="contract-content-readonly">{task.note}</p>}
  </ContractSection></div>;
}

function Negotiations({ record, owner, working, pendingChanges, save }: {
  record: ExitCase; owner: boolean; working: boolean; pendingChanges: boolean; save: (work: () => Promise<ExitCase>) => Promise<void>;
}) {
  const empty = { outcome: '', agreement: '', customerPosition: '', attachmentIds: [] as string[] };
  const [forms, setForms] = useState<Record<string, typeof empty>>({});
  const [shown, setShown] = useState<string>();
  const files = (record.attachments ?? []).map(file => ({ value: file.id, label: file.name }));
  const fileName = (id: string) => record.attachments?.find(file => file.id === id)?.name ?? id;
  function submit(id: string, supplement: boolean) {
    if (supplement && pendingChanges) { document.querySelector<HTMLElement>('.contract-exit-save-supplement')?.focus(); return; }
    const form = { ...empty, ...forms[id], ...(supplement ? { outcome: 'supplemented' } : {}) };
    if (!form.outcome || !form.agreement.trim()) { setShown(id); focusFirstInvalid(); return; }
    setShown(undefined);
    void save(() => contractExitApi.recordNegotiation(record.code, id, { version: record.version, ...form }));
  }
  return <ContractSection title="Yêu cầu bổ sung và đàm phán">
    {record.negotiations!.map((round, index) => {
      const supplement = round.type === 'supplement';
      const form = { ...empty, ...forms[round.id] };
      const set = (patch: Partial<typeof empty>) => setForms({ ...forms, [round.id]: { ...form, ...patch } });
      const errors = shown === round.id ? {
        outcome: supplement || form.outcome ? undefined : 'Chọn kết quả.',
        agreement: form.agreement.trim() ? undefined : supplement ? 'Nhập nội dung đã bổ sung.' : 'Nhập nội dung đã thống nhất hoặc lý do chưa thống nhất.',
      } : {};
      return <div key={round.id} className="contract-content-readonly">
        <p><strong>{index + 1}. {roundTitle(round)} · {STAGES[round.stage]} · {showDate(round.requestedAt)}</strong> — {round.status === 'open' ? 'đang chờ Kinh doanh'
          : supplement ? 'đã bổ sung' : OUTCOMES.find(item => item.value === round.outcome)?.label}</p>
        {!!round.items?.length && <ul>{round.items.map(item => <li key={item}>{item}</li>)}</ul>}
        {round.topic && <p>Mô tả: {round.topic}</p>}
        {round.status === 'closed' && <>
          <p>{supplement ? 'Nội dung đã bổ sung' : 'Kết quả'}: {round.agreement}</p>
          {round.customerPosition && <p>Ý kiến khách hàng: {round.customerPosition}</p>}
          {!!round.attachmentIds?.length && <p>Tài liệu: {round.attachmentIds.map(fileName).join(', ')}</p>}
        </>}
        {round.status === 'open' && owner && <>
          <div className="contract-grid">
            {!supplement && <SelectField label="Kết quả đàm phán" required placeholder="Chọn kết quả" options={OUTCOMES} value={form.outcome} disabled={working}
              error={errors.outcome} onChange={value => set({ outcome: value })} />}
            <MultiSelectField label={supplement ? 'Tài liệu đã bổ sung' : 'Tài liệu chứng minh (biên bản, email…)'} placeholder="Chọn tài liệu đã tải lên" options={files}
              value={form.attachmentIds} disabled={working} onChange={value => set({ attachmentIds: value })} />
          </div>
          <TextAreaField label={supplement ? 'Nội dung đã bổ sung' : 'Nội dung đã thống nhất'} required rows={3} maxLength={4000} value={form.agreement} disabled={working}
            error={errors.agreement} hint={supplement ? 'Ví dụ: Đã tải văn bản đề nghị có chữ ký khách hàng; đã sửa ngày dự kiến thành 31/12.'
              : 'Ví dụ: Khách hàng đồng ý chịu phí chấm dứt bằng 1 tháng phí dịch vụ, thanh toán trước 31/12.'}
            onChange={event => set({ agreement: event.target.value })} />
          {!supplement && <TextAreaField label="Ý kiến/đề xuất của khách hàng" rows={2} maxLength={4000} value={form.customerPosition} disabled={working}
            onChange={event => set({ customerPosition: event.target.value })} />}
          {supplement && pendingChanges && <Alert tone="warning" title="Thông tin hồ sơ chưa lưu">Bấm “Lưu bổ sung” trước khi gửi phần bổ sung.</Alert>}
          <div className="page-header__actions"><Button disabled={working} onClick={() => submit(round.id, supplement)}>
            {supplement ? `Gửi phần bổ sung cho ${STAGES[round.stage]}` : `Ghi kết quả và chuyển lại ${STAGES[round.stage]}`}</Button></div>
        </>}
      </div>;
    })}
  </ContractSection>;
}

export function ContractExitDetailPage() {
  const { code = '' } = useParams();
  const { user } = useAuth();
  return <ExitDetail key={`${code}:${user?.id}`} code={code} />;
}

function ExitDetail({ code }: { code: string }) {
  const { user } = useAuth();
  const stage = exitStage(user?.primaryRole.code);
  const [record, setRecord] = useState<ExitCase>();
  const [draft, setDraft] = useState<ExitDraft>();
  const [error, setError] = useState<unknown>();
  const [working, setWorking] = useState(false);
  const [reload, setReload] = useState(0);
  const [showDraftErrors, setShowDraftErrors] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    contractExitApi.get(code, controller.signal).then(next => {
      if (!controller.signal.aborted) { setRecord(next); setDraft(next); }
    })
      .catch(cause => { if (!controller.signal.aborted) setError(cause); });
    return () => controller.abort();
  }, [code, reload]);
  async function save(operation: () => Promise<ExitCase>) {
    if (working) return;
    setWorking(true);
    setError(undefined);
    try { const next = await operation(); setRecord(next); setDraft(next); }
    catch (cause) { setError(cause); }
    finally { setWorking(false); }
  }
  if (!record || !draft) return <><Header title={code || 'Chi tiết hồ sơ'} /><Failure error={error} />{!error && <p role="status" className="contract-loading">Đang tải hồ sơ…</p>}</>;
  const owner = record.ownerId === user?.id;
  const editable = owner && record.status === 'draft';
  const needsSupplement = owner && record.tasks.some(value => value.status === 'revision-requested');
  const openSupplements = record.negotiations?.some(round => round.type === 'supplement' && round.status === 'open') ?? false;
  const doc = record.document;
  const locked = !!doc;
  const task = !locked && stage ? record.tasks.find(value => value.stage === stage) : undefined;
  const negotiationOpen = owner && record.tasks.some(value => value.status === 'negotiating');
  const canUpload = !locked && (editable || needsSupplement || negotiationOpen ||
    task?.assigneeId === user?.id && !!task && task.status === 'in-progress');
  const canSubmitApproval = owner && record.status === 'ready' && !locked;
  const changeSinceSave = ['title', 'requestingParty', 'requestedOn', 'effectiveOn', 'reason'].some(key => draft[key as keyof ExitDraft] !== record[key as keyof ExitDraft]);
  const errors = draftErrors(draft, record);
  const invalid = Object.keys(errors).length > 0;
  function saveDraft(submit: boolean) {
    if (invalid && (changeSinceSave || submit)) { setShowDraftErrors(true); focusFirstInvalid(); return; }
    setShowDraftErrors(false);
    void save(async () => {
      const saved = changeSinceSave ? await contractExitApi.save(draft!, code) : record!;
      return submit ? contractExitApi.submit(code, saved.version) : saved;
    });
  }
  const draftForm = <>
    {showDraftErrors && <InvalidNotice count={Object.keys(errors).length} />}
    <DraftFields draft={draft} onChange={setDraft} busy={working} required={record.noticeRequiredDays} errors={showDraftErrors ? errors : undefined} />
  </>;
  const page = ({ reviewAction, reviewNotice, reviewCard }: { reviewAction?: ReactNode; reviewNotice?: ReactNode; reviewCard?: ReactNode }) => <>
    <Header title={stage ? STAGE_NAMES[stage] : KINDS[record.kind]} description={record.title}>
      {reviewAction}
      {owner && doc?.status === 'approved' && <ButtonLink to={ROUTES.signing(doc.code, 'exit')}>Gửi ký</ButtonLink>}
      {doc && ['signing', 'signed'].includes(doc.status) && <ButtonLink to={ROUTES.signingProgress(doc.code, 'exit')} variant="secondary">Theo dõi ký kết</ButtonLink>}
      <ButtonLink to={EXIT_PATH} variant="secondary">Về danh sách</ButtonLink>
      <Button variant="secondary" disabled={working} onClick={() => { setError(undefined); setReload(n => n + 1); }}>Làm mới</Button>
    </Header>
    <Failure error={error} />
    {reviewNotice}
    <div className="contract-layout contract-layout--exit">
      <div className="contract-card contract-form">
        <ContractSection title="Thông tin hồ sơ"><dl className="contract-summary">
          <Summary label="Mã hồ sơ" value={record.code} />
          <Summary label="Hợp đồng gốc" value={`${record.contractCode} · ${record.contractTitle}`} />
          <Summary label="Khách hàng" value={record.customerName} />
          <Summary label="Trạng thái" value={caseLabel(record)} />
          <Summary label="Bên đề nghị" value={PARTIES.find(party => party.value === record.requestingParty)?.label ?? record.requestingParty} />
          <Summary label="Ngày đề nghị" value={showDate(record.requestedOn)} />
          <Summary label="Ngày dự kiến" value={showDate(record.effectiveOn)} />
          <Summary label="Lý do" value={record.reason} />
        </dl>{!editable && !needsSupplement && <Notice draft={record} required={record.noticeRequiredDays} />}</ContractSection>
        {editable && <><hr className="contract-divider" />{draftForm}
          <p className="side-card__subtitle">Đính kèm văn bản đề nghị của khách hàng (nếu có) ở mục “Tài liệu của hồ sơ”. Sau khi gửi, Pháp chế và Khai thác nhận yêu cầu cùng lúc.</p>
          <div className="page-header__actions"><Button variant="secondary" disabled={working} onClick={() => saveDraft(false)}>Lưu nháp</Button>
            <Button disabled={working} onClick={() => saveDraft(true)}>Gửi yêu cầu xác nhận</Button></div></>}
        {needsSupplement && <><hr className="contract-divider" /><ContractSection title="Bổ sung hồ sơ theo yêu cầu">
          {record.tasks.filter(value => value.status === 'revision-requested').map(value => <Alert key={value.stage} tone="warning" title={`${STAGES[value.stage]} yêu cầu bổ sung`}>{value.note}</Alert>)}
          <p className="side-card__subtitle">Sửa thông tin bên dưới (nếu cần) rồi bấm “Lưu bổ sung”, tải thêm tài liệu ở mục “Tài liệu của hồ sơ”, sau đó trả lời từng yêu cầu ở mục “Yêu cầu bổ sung và đàm phán”. Nếu đổi ngày hoặc lý do, các bộ phận đã xác nhận sẽ phải kiểm tra lại.</p>
        </ContractSection>{draftForm}
          <div className="page-header__actions">
            <Button variant="secondary" className="contract-exit-save-supplement" disabled={working} onClick={() => saveDraft(false)}>Lưu bổ sung</Button>
            {!openSupplements && <Button disabled={working} onClick={() => saveDraft(true)}>Gửi lại yêu cầu xác nhận</Button>}
          </div></>}
        <ConfirmedResults kind={record.kind} rows={record.tasks.filter(value => value.status === 'confirmed')
          .map(value => ({ stage: value.stage, note: value.note, result: value.result, confirmedAt: value.confirmedAt }))} />
        {canSubmitApproval && <><hr className="contract-divider" /><ContractSection title="Trình Giám đốc phê duyệt">
          <p className="side-card__subtitle">Pháp chế, Khai thác và Kế toán đã xác nhận đủ. Hệ thống lập {DOCUMENT_NAME[record.kind].toLowerCase()} gồm thông tin đề nghị và kết quả của các phòng, rồi gửi Ban Giám đốc phê duyệt. Trong lúc chờ duyệt và ký, hồ sơ không sửa được.</p>
          <div className="page-header__actions"><Button disabled={working} onClick={() => void save(() => contractExitApi.submitApproval(code, record.version))}>Trình Giám đốc duyệt</Button></div>
        </ContractSection></>}
        {doc?.status === 'rejected' && <Alert tone="danger" title="Giám đốc từ chối">{boardComment(record)} Hồ sơ đã khép lại, hợp đồng giữ nguyên hiệu lực. Nếu cần, Kinh doanh có thể lập hồ sơ mới.</Alert>}
        {owner && doc?.status === 'approved' && <Alert tone="success" title="Giám đốc đã phê duyệt">Bấm “Gửi ký” để tạo phiên ký {DOCUMENT_NAME[record.kind].toLowerCase()} với khách hàng.</Alert>}
        {(record.negotiations?.length ?? 0) > 0 && <><hr className="contract-divider" /><Negotiations record={record} owner={owner} working={working} pendingChanges={changeSinceSave} save={save} /></>}
        {task && <><hr className="contract-divider" /><StagePanel key={`${record.code}:${task.stage}:${reload}`} record={record} task={task} reload={reload} save={save} onRecordUpdated={setRecord} /></>}
      </div>
      <aside className="contract-layout__side">
        {reviewCard}
        <section className="side-card"><h2 className="side-card__title">Tiến độ xác nhận</h2>
          <div className="side-card__item"><span className="side-card__label">Hồ sơ</span><ExitBadge status={record.status} /></div>
          {(Object.keys(STAGES) as ExitStage[]).map(key => {
            const current = record.tasks.find(value => value.stage === key);
            return <div key={key} className="side-card__item"><span className="side-card__label">{STAGES[key]}</span>{current ? <ExitBadge status={current.status} task={current} /> : <span>Chưa đến bước</span>}</div>;
          })}
          {doc && <div className="side-card__item"><span className="side-card__label">{DOCUMENT_NAME[record.kind]} {doc.code}</span><StatusBadge label={caseLabel(record)} tone={doc.status === 'signed' ? 'success' : doc.status === 'rejected' ? 'warning' : 'info'} /></div>}
        </section>
        <ExitContextPanel code={record.code} version={record.version} onError={setError} />
        <section className="side-card"><h2 className="side-card__title">Tài liệu của hồ sơ</h2>
          {!record.attachments?.length && <p>Chưa có tài liệu.</p>}
          <div className="exit-file-list">{record.attachments?.map(file => <button key={file.id} type="button" title={file.name}
            onClick={() => void contractExitApi.download(code, file).catch(setError)}><span>{file.name}</span></button>)}</div>
          {canUpload && <InputField label="Bổ sung tài liệu" type="file" accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png" disabled={working || changeSinceSave} hint={changeSinceSave ? "Lưu thông tin hồ sơ trước khi tải tài liệu." : undefined} onChange={event => {
            const file = event.target.files?.[0];
            if (file) void save(() => contractExitApi.upload(code, record.version, file));
            event.target.value = '';
          }} />}
        </section>
      </aside>
    </div>
  </>;
  if (!doc || !user) return page({});
  return <ContractApprovalPanel contract={{ id: doc.id, code: doc.code, version: doc.version, rounds: doc.rounds }} user={user}
    onRefresh={async () => { const next = await contractExitApi.get(code); setRecord(next); setDraft(next); }}>{page}</ContractApprovalPanel>;
}
