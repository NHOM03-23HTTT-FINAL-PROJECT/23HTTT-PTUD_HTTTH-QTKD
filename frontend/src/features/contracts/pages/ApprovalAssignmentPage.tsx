import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { useAutoRefresh } from '@/hooks/useAutoRefresh';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import { ROUTES } from '@/constants/routes';
import { approvalApi, type AssignmentCandidate, type AssignmentItem, type ReviewDocument, type ReviewStep } from '../api/approvalApi';
import type { ApprovalStepKey } from '../types/contract';
import './Contracts.css';

/** Tên bước theo nghiệp vụ duyệt (khác nhãn vai trò của STEP_LABELS). */
const STEP_NAMES: Record<ApprovalStepKey, string> = { sales: 'Rà soát kinh doanh', legal: 'Rà soát pháp lý', board: 'Phê duyệt' };

type BadgeTone = 'success' | 'neutral' | 'info' | 'warning' | 'danger' | 'accent';
const STEP_STATES: Record<string, { label: string; tone: BadgeTone }> = {
  unassigned: { label: 'Chưa phân công', tone: 'warning' },
  waiting: { label: 'Chưa tới lượt', tone: 'neutral' },
  'pending-accept': { label: 'Chờ tiếp nhận', tone: 'info' },
  reviewing: { label: 'Đang rà soát', tone: 'accent' },
  done: { label: 'Đã xử lý', tone: 'success' },
  stopped: { label: 'Không thực hiện', tone: 'neutral' },
};

/** Khớp AssignmentRules.CanAssign: chỉ giao lần đầu khi đã tới bước, trên cùng phiên bản. */
function canAssign(document: ReviewDocument, step: ReviewStep) {
  return document.roundResult === 'in-progress' && document.status === 'under-review'
    && document.version === document.submittedVersion && !step.assigneeId && step.decision === null && step.state === 'unassigned'
    && document.steps.filter(s => s.order < step.order).every(s => s.state === 'done' && s.decision === 'approve' && s.reviewedVersion === document.submittedVersion);
}

function errorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Chưa nhận được kết quả. Danh sách đã được làm mới; đóng hộp thoại và kiểm tra trước khi thử lại.';
  switch (error.code) {
    case 'FORBIDDEN': return 'Bạn không phải trưởng bộ phận phụ trách bước này hoặc không còn quyền phân công.';
    case 'ASSIGNMENT_IMMUTABLE': return 'Bước chưa đến lượt hoặc đã có người được giao. Không thể phân công trước lượt hoặc đổi người; danh sách đã được làm mới.';
    case 'INVALID_ASSIGNEE': return 'Người được chọn không còn hợp lệ (không hoạt động, sai vai trò, hoặc là người lập hồ sơ).';
    case 'STEP_DONE': case 'VERSION_MISMATCH': return 'Hồ sơ hoặc lượt duyệt vừa thay đổi. Danh sách đã được làm mới; đóng hộp thoại rồi chọn lại hồ sơ.';
    case 'NOT_FOUND': return 'Không tìm thấy hồ sơ hoặc bước duyệt.';
    default: return 'Không thể phân công. Danh sách đã được làm mới; đóng hộp thoại và kiểm tra kết quả.';
  }
}

type Target = { document: ReviewDocument; step: ReviewStep };

/**
 * SYS-CTR-10 · Phân công người duyệt cho từng hồ sơ.
 * Trưởng bộ phận phân công bước của bộ phận mình: TP Kinh doanh → Rà soát kinh doanh, trưởng Pháp chế → Rà soát pháp lý,
 * trưởng BGĐ → Phê duyệt. Chỉ phân công khi đến lượt; người được giao không thay đổi.
 */
export function ApprovalAssignmentPage() {
  const [items, setItems] = useState<AssignmentItem[] | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [retry, setRetry] = useState(0);
  const [target, setTarget] = useState<Target | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const refresh = () => setRetry(n => n + 1);
  useAutoRefresh(refresh);

  useEffect(() => {
    let active = true;
    setLoadError(null);
    approvalApi.assignments()
      .then((result) => active && setItems(result))
      .catch((error) => active && setLoadError(error instanceof ApiError && error.status === 403
        ? 'Tài khoản không có quyền phân công người duyệt.'
        : 'Không thể tải danh sách hồ sơ cần phân công.'));
    return () => { active = false; };
  }, [retry]);

  const rows = (items ?? []).filter(item => item.document.steps.some(step => item.managedSteps.includes(step.key) && canAssign(item.document, step)));

  function replaceDocument(document: ReviewDocument) {
    setItems((current) => current?.map((item) => (item.document.id === document.id ? { ...item, document } : item)) ?? null);
  }

  const [params] = useSearchParams();
  const selectedId = params.get('ho-so');
  const selected = items?.find(item => item.document.id === selectedId);
  const columns: Column<AssignmentItem>[] = [
    { key: 'code', header: 'Mã hồ sơ', width: 144, render: ({ document }) =>
      <Link className="contract-list__code" to={{ search: new URLSearchParams({ 'ho-so': document.id }).toString() }}>{document.code || document.id}</Link> },
    {
      key: 'contract', header: 'Hồ sơ',
      render: ({ document }) => document.title,
    },
    { key: 'customer', header: 'Khách hàng', render: ({ document }) => document.customerName },
    { key: 'submitted', header: 'Trình lúc', width: 160, render: ({ document }) => formatDateTime(document.submittedAt) },
    { key: 'round', header: 'Lượt duyệt', width: 90, render: ({ document }) => document.roundNo },
    {
      key: 'steps', header: 'Bước bạn phụ trách',
      render: ({ document, managedSteps }) => (
        <ul className="assignment-steps">
          {document.steps.filter((step) => managedSteps.includes(step.key)).map((step) => {
            const state = STEP_STATES[step.state] ?? { label: step.state, tone: 'neutral' as const };
            return (
              <li key={step.id}>
                <span className="contract-list__stack"><strong>{STEP_NAMES[step.key]}</strong><small>{step.assigneeName ?? 'Chưa có người duyệt'}</small></span>
                <StatusBadge label={state.label} tone={state.tone} />
              </li>
            );
          })}
        </ul>
      ),
    },
  ];

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span>Phê duyệt</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Phân công người duyệt</span></nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Phân công người duyệt</h1>
          <p>Hồ sơ đang chờ bộ phận bạn phân công người duyệt.</p>
        </div>
      </div>
      {notice && <Alert tone="success" title="Đã phân công">{notice}</Alert>}

      {selectedId && !loadError ? <section className="contract-results" aria-busy={!items}>
        <div className="contract-results__header contract-results__header--row">
          <h2>{selected?.document.title ?? (items ? 'Hồ sơ không còn trong hàng đợi' : 'Đang tải…')}</h2>
          <Link to={ROUTES.approvalAssignments}>Quay lại</Link>
        </div>
        {selected && <div className="contract-results__message">
          <dl className="contract-summary">
            <div><dt>Mã hồ sơ</dt><dd>{selected.document.code || selected.document.id}</dd></div>
            <div><dt>Khách hàng</dt><dd>{selected.document.customerName}</dd></div>
            <div><dt>Người lập</dt><dd>{selected.document.ownerName}</dd></div>
            <div><dt>Lượt duyệt</dt><dd>{selected.document.roundNo}</dd></div>
          </dl>
          <ul className="assignment-steps">{selected.document.steps.filter(step => selected.managedSteps.includes(step.key)).map(step => <li key={step.id}>
            <span>{STEP_NAMES[step.key]}</span>
            {canAssign(selected.document, step) && <Button onClick={() => { setNotice(null); setTarget({ document: selected.document, step }); }}>Phân công</Button>}
          </li>)}</ul>
        </div>}
      </section> : <section className="contract-results">
        <div className="contract-results__header">
          <h2>{items ? `${rows.length} hồ sơ` : 'Đang tải…'}</h2>
        </div>
        {loadError && <div className="contract-results__message"><Alert tone="danger" title={loadError} action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>Chỉ trưởng bộ phận phụ trách bước duyệt mới thấy hồ sơ tại đây.</Alert></div>}
        {items && !loadError && rows.length === 0 && (
          <div className="contract-results__message"><Alert tone="info" title="Không có hồ sơ cần phân công">Hồ sơ chưa đến lượt, đã có người được giao hoặc lượt duyệt đã kết thúc.</Alert></div>
        )}
        {items && !loadError && rows.length > 0 && <DataTable openRowLink columns={columns} rows={rows} rowKey={(item) => item.document.id} />}
      </section>}

      {target && (
        <AssignDialog
          target={target}
          onClose={() => setTarget(null)}
          onFailed={refresh}
          onAssigned={(document, name) => {
            replaceDocument(document);
            setTarget(null);
            setNotice(`${name} được phân công ${STEP_NAMES[target.step.key]} cho hồ sơ ${document.title}.`);
          }}
        />
      )}
    </>
  );
}

function AssignDialog({ target, onClose, onFailed, onAssigned }: { target: Target; onClose: () => void; onFailed: () => void; onAssigned: (document: ReviewDocument, name: string) => void }) {
  const { user } = useAuth();
  const { document, step } = target;
  const [candidates, setCandidates] = useState<AssignmentCandidate[] | null>(null);
  const [assigneeId, setAssigneeId] = useState(step.assigneeId ?? '');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);

  useEffect(() => {
    let active = true;
    approvalApi.candidates(document.id, step.key)
      .then((result) => active && setCandidates(result))
      .catch((err) => active && setError(errorMessage(err)));
    return () => { active = false; };
  }, [document.id, step.key]);

  async function confirm() {
    const selected = assigneeId;
    if (!selected || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setError(null);
    try {
      const updated = await approvalApi.assign(document.id, { roundId: document.roundId, stepId: step.id, viewedVersion: document.version, assigneeId: selected });
      onAssigned(updated, candidates?.find((person) => person.id === selected)?.name ?? 'Người được chọn');
    } catch (err) {
      setError(errorMessage(err));
      onFailed();
    } finally {
      setBusy(false);
      inFlight.current = false;
    }
  }

  return (
    <Dialog
      title={`Phân công · ${STEP_NAMES[step.key]}`}
      icon="users" tone="info" width={520} initialFocus="first"
      onClose={busy ? () => undefined : onClose}
      actions={<><Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button disabled={busy || !assigneeId} onClick={() => void confirm()}>{busy ? 'Đang lưu…' : 'Phân công'}</Button></>}
    >
      <div className="dialog__body contract-dialog-summary">
        <dl>
          <div><dt>Hồ sơ</dt><dd>{document.title}</dd></div>
          <div><dt>Người lập</dt><dd>{document.ownerName}</dd></div>
          {step.assigneeName && <div><dt>Người duyệt hiện tại</dt><dd>{step.assigneeName}</dd></div>}
        </dl>
        {error && <Alert tone="danger" title="Không thể phân công">{error}</Alert>}
        {!candidates && !error && <p>Đang tải danh sách người duyệt…</p>}
        {candidates && candidates.length === 0 && <Alert tone="warning" title="Không có người phù hợp">Không có người còn hoạt động, đúng vai trò và có quyền duyệt cho bước này.</Alert>}
        {candidates && candidates.length > 0 && (
          <fieldset className="approval-assignees" disabled={busy}>
            <legend>Người duyệt <span className="field__required">*</span></legend>
            <div className="approval-assignees__options">
              {candidates.map(person => <label key={person.id} className={person.id === user?.id ? 'approval-assignees__self' : undefined}>
                <input type="radio" name="approval-assignee" value={person.id} checked={assigneeId === person.id}
                  onChange={() => setAssigneeId(person.id)} required />
                <span><strong>{person.name} {person.id === user?.id && <small className="approval-assignee-me">Me</small>}</strong>
                  <span>{person.title}</span>
                </span>
              </label>)}
            </div>
          </fieldset>
        )}
        <p>Người được chọn sẽ nhận thông báo để tiếp nhận hồ sơ.</p>
      </div>
    </Dialog>
  );
}
