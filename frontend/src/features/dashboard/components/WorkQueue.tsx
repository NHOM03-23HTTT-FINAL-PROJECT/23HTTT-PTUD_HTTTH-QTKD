import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { ListFilters, SingleChoiceFilter, SearchBox } from '@/components/data-table/ListFilters';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { ApiError } from '@/lib/http/client';
import type { WorkRecordType, WorkTask, WorkTaskAction, WorkWaiting } from '../types/workQueue';
import { CodeLink, LOADING, type LoadState } from './workspaceShared';


export const RECORD_TAB_LABEL: Record<WorkRecordType, string> = {
  Contract: 'Hợp đồng',
  Appendix: 'Phụ lục',
  PriceList: 'Bảng giá',
  CancelRequest: 'Đề nghị hủy hồ sơ',
  WithdrawalRequest: 'Yêu cầu rút hồ sơ',
  Area: 'Khu vực',
  VolumePeriod: 'Kỳ sản lượng',
  PaymentStatement: 'Bảng thanh toán',
  PaymentChangeRequest: 'Yêu cầu chỉnh sửa bảng thanh toán',
  TerminationDocument: 'Thỏa thuận hủy · Biên bản chấm dứt',
};

export const ACTION_LABEL: Record<WorkTaskAction, string> = {
  edit: 'Chỉnh sửa',
  submit: 'Trình duyệt',
  view: 'Xem',
  sign: 'Cập nhật ký kết',
  extend: 'Lập phụ lục gia hạn',
  accept: 'Tiếp nhận',
  review: 'Rà soát',
  'price-approve': 'Phê duyệt',
  'cancel-review': 'Xem xét',
  'confirm-withdraw': 'Xác nhận rút',
  'area-update': 'Cập nhật',
  'volume-handle': 'Xử lý',
  'volume-complete': 'Hoàn thiện',
  'volume-summarize': 'Tổng hợp',
  assign: 'Phân công',
  'volume-lock': 'Khóa kỳ',
  'review-area': 'Xem xét',
  'price-send': 'Gửi khách hàng',
  'price-submit': 'Trình duyệt',
  'price-official': 'Gửi chính thức',
  'price-next': 'Lập bảng giá',
  'price-create': 'Lập bảng giá',
  'price-edit': 'Chỉnh sửa',
  'price-cancel': 'Hủy',
  'pay-create': 'Lập bảng',
  'pay-confirm': 'Xác nhận tính tiền',
  'pay-reconcile': 'Đối soát',
  'pay-submit': 'Trình duyệt',
  'pay-approve': 'Duyệt',
  'pay-sign': 'Gửi ký',
  'pay-issue': 'Phát hành',
  'pay-edit': 'Chỉnh sửa',
  'pay-new': 'Lập bảng mới',
  'pay-adjust': 'Lập bảng điều chỉnh',
  'legal-accept': 'Tiếp nhận',
  'legal-review': 'Rà soát',
  'legal-assign': 'Phân công',
  'legal-self-assign': 'Tự nhận',
  'board-accept': 'Tiếp nhận',
  'board-approve': 'Phê duyệt',
  'board-sign': 'Ký',
  'pay-company-sign': 'Ký',
};

type RecordRef = Pick<WorkTask, 'recordType' | 'code' | 'ref'>;

/** null khi hồ sơ chưa có màn hình. */
export function recordPath({ recordType, code, ref }: RecordRef): string | null {
  switch (recordType) {
    case 'PaymentStatement': return ref ? ROUTES.paymentWorkflow(ref) : ROUTES.paymentLookup;
    case 'PaymentChangeRequest': return ROUTES.payments;
    case 'PriceList': return ROUTES.priceListDetail(code);
    case 'Appendix': return ROUTES.appendixDetail(code);
    case 'TerminationDocument': return ROUTES.contractExit(code);
    case 'Area': return ROUTES.areaDetail(code);
    case 'VolumePeriod': return ROUTES.outputPeriod(ref ?? '');
    default: return ROUTES.contractDetail(code);
  }
}

export function actionPath(action: WorkTaskAction, task: RecordRef): string | null {
  if (action === 'pay-sign' || action === 'pay-company-sign' || (task.recordType === 'PaymentStatement' && action === 'assign'))
    return recordPath(task);
  if (action === 'pay-create' || action === 'pay-new') return ROUTES.paymentCreate;
  if (action === 'pay-adjust') return ROUTES.payments;
  if (action.startsWith('pay-')) return task.ref ? ROUTES.paymentWorkflow(task.ref, action === 'pay-reconcile' ? 'reconcile' : 'record') : ROUTES.payments;
  const appendix = task.recordType === 'Appendix';
  switch (action) {
    case 'edit': return appendix ? ROUTES.appendixEdit(task.code) : ROUTES.contractEdit(task.code);
    case 'sign': return ROUTES.signing(task.code, appendix ? 'appendix' : 'contract');
    case 'extend': return ROUTES.appendixCreate(task.code);
    case 'price-next':
    case 'price-create': return ROUTES.priceListCreate;
    case 'area-update': return ROUTES.areaEdit(task.code);
    case 'assign': return ROUTES.areaAssignStaff;
    case 'legal-assign':
    case 'legal-self-assign': return ROUTES.approvalAssignment(task.ref);
    case 'board-accept':
    case 'board-approve': return approvalReviewPath(task.ref ?? '', 'board');
    case 'board-sign': return ROUTES.signingProgress(task.code, appendix ? 'appendix' : task.recordType === 'TerminationDocument' ? 'exit' : 'contract');
    case 'legal-accept':
    case 'legal-review': return approvalReviewPath(task.ref ?? '', 'legal');
    default: return recordPath(task);
  }
}

function dueText(task: WorkTask): { text: string; late: boolean } {
  if (task.kind.endsWith('Expiring')) {
    return { text: task.dueInDays === 0 ? 'Hết hạn hôm nay' : `Còn ${task.dueInDays} ngày`, late: true };
  }
  const text = task.waitDays === 0 ? 'Hôm nay' : `${task.waitDays} ngày`;
  return { text, late: task.priority === 1 || task.waitDays >= 3 };
}

const queueKey = (row: Pick<WorkTask, 'recordType' | 'code' | 'kind' | 'ref'>) => `${row.recordType}:${row.code}:${row.kind}:${row.ref ?? ''}`;

function QueueButton({ to, variant, children }: { to: string | null; variant?: 'primary' | 'secondary' | 'ghost'; children: string }) {
  return to
    ? <ButtonLink to={to} variant={variant}>{children}</ButtonLink>
    : <Button variant={variant} disabled>{children}</Button>;
}

function RecordCode({ record }: { record: RecordRef & { primaryAction?: WorkTaskAction | null } }) {
  const to = record.primaryAction === 'legal-assign' ? actionPath(record.primaryAction, record) : recordPath(record);
  return to ? <CodeLink code={record.code} to={to} /> : <span className="cell-code">{record.code}</span>;
}

const RECORD_COLUMNS: Column<Pick<WorkWaiting, 'recordType' | 'recordLabel' | 'code' | 'subject' | 'ref'>>[] = [
  {
    key: 'code',
    header: 'Mã · tên hồ sơ',
    width: 190,
    render: (row) => (
      <div className="cell-stack">
        <RecordCode record={row} />
        <span className="cell-stack__secondary">{row.subject}</span>
      </div>
    ),
  },
  { key: 'type', header: 'Loại hồ sơ', width: 120, render: (row) => <span className="queue-type">{row.recordLabel}</span> },
];

function taskColumns(showAssignment: boolean): Column<WorkTask>[] {
  return [
    ...RECORD_COLUMNS,
    {
      key: 'status',
      header: 'Trạng thái',
      width: 170,
      render: (row) => (
        <div className="cell-stack">
          <StatusBadge label={row.statusLabel} tone={row.statusTone} />
          {row.statusNote && <span className="cell-stack__secondary">{row.statusNote}</span>}
        </div>
      ),
    },
    ...(showAssignment
      ? [{ key: 'assign', header: 'Phân công', width: 100, render: (row: WorkTask) => (row.assignment ? <StatusBadge label={row.assignment} tone={row.assignment === 'Chờ phân công' ? 'warning' : 'info'} /> : '—') }]
      : []),
    { key: 'task', header: 'Việc cần làm', render: (row) => <span className="queue-task">{row.task}</span> },
    {
      key: 'wait',
      header: 'Chờ từ',
      width: 118,
      render: (row) => {
        const due = dueText(row);
        return (
          <div className="cell-stack">
            <span className={due.late ? 'queue-wait queue-wait--late' : 'queue-wait'}>{due.text}</span>
            <span className="cell-stack__secondary">Ưu tiên {row.priority}</span>
          </div>
        );
      },
    },
  ];
}

const WAITING_COLUMNS: Column<WorkWaiting>[] = [
  ...RECORD_COLUMNS,
  { key: 'status', header: 'Trạng thái', width: 170, render: (row) => <StatusBadge label={row.statusLabel} tone={row.statusTone} /> },
  { key: 'step', header: 'Bước hiện tại', render: (row) => row.step ?? '—' },
  {
    key: 'person',
    header: 'Người đang xử lý',
    render: (row) => (row.unassigned ? <StatusBadge label="Chờ phân công" tone="warning" /> : <strong className="queue-person">{row.person ?? '—'}</strong>),
  },
  { key: 'wait', header: 'Chờ từ', width: 90, render: (row) => <span className="queue-wait">{row.waitDays === 0 ? 'Hôm nay' : `${row.waitDays} ngày`}</span> },
];

export function FirstTaskCard({ task }: { task: WorkTask | undefined }) {
  if (!task) {
    return (
      <section className="first-task first-task--empty" aria-label="Việc nên làm đầu tiên">
        <p className="first-task__eyebrow">Việc nên làm đầu tiên</p>
        <p className="first-task__empty">Bạn không có hồ sơ chờ xử lý</p>
      </section>
    );
  }
  const due = dueText(task);
  const path = task.primaryAction === 'legal-assign' ? actionPath(task.primaryAction, task) : recordPath(task);
  return (
    <section className="first-task" aria-label="Việc nên làm đầu tiên">
      <div className="first-task__body">
        <p className="first-task__eyebrow">Việc nên làm đầu tiên</p>
        <div className="first-task__head">
          <span className="queue-type">{task.recordLabel}</span>
          {path
            ? <Link to={path} className="first-task__code">{task.code} · {task.subject}</Link>
            : <span className="first-task__code">{task.code} · {task.subject}</span>}
          <StatusBadge label={task.statusLabel} tone={task.statusTone} />
        </div>
        <p className="first-task__task">{task.task}</p>
        <p className="first-task__meta">
          {task.assignment ? `Phân công: ${task.assignment} · ` : ''}Chờ: {due.text} · Ưu tiên bậc {task.priority}
        </p>
      </div>
      {task.primaryAction && <QueueButton to={actionPath(task.primaryAction, task)}>{ACTION_LABEL[task.primaryAction]}</QueueButton>}
    </section>
  );
}

export function DashboardRecordQueue({ tasks, waiting, showAssignment = false }: {
  tasks: WorkTask[];
  waiting: WorkWaiting[];
  showAssignment?: boolean;
}) {
  const [view, setView] = useState<'tasks' | 'waiting'>('tasks');
  const [type, setType] = useState('all');
  const [search, setSearch] = useState('');
  const query = search.trim().toLocaleLowerCase('vi');
  const matches = (row: WorkTask | WorkWaiting) =>
    (type === 'all' || row.recordType === type) &&
    [row.code, row.subject].some(value => value?.toLocaleLowerCase('vi').includes(query));
  const tableKey = JSON.stringify([view, type, query]);

  return <section className="sales-overview__panel sales-overview__queue">
    <h2>Toàn bộ hồ sơ cần xử lý</h2>
    <div className="sales-overview__queue-tabs" role="group" aria-label="Nhóm hồ sơ">
      <button type="button" aria-pressed={view === 'tasks'} onClick={() => setView('tasks')}>Cần tôi xử lý ({tasks.length})</button>
      <button type="button" aria-pressed={view === 'waiting'} onClick={() => setView('waiting')}>Đang chờ người khác ({waiting.length})</button>
    </div>
    <ListFilters search={<SearchBox aria-label="Tìm hồ sơ" placeholder="Tìm mã hồ sơ hoặc tên khách hàng…" value={search}
      onChange={event => setSearch(event.target.value)} />}>
      <SingleChoiceFilter label="Loại hồ sơ" value={type} onChange={setType} options={[
        { value: 'all', label: 'Tất cả loại hồ sơ' },
        ...Array.from(new Set([...tasks, ...waiting].map(row => row.recordType)), value => ({ value, label: RECORD_TAB_LABEL[value] })),
      ]} />
    </ListFilters>
    {view === 'tasks'
      ? <DataTable openRowLink key={tableKey} columns={taskColumns(showAssignment)} rows={tasks.filter(matches)} rowKey={queueKey} paginationUnit="hồ sơ" emptyText="Không có hồ sơ cần xử lý phù hợp." />
      : <DataTable openRowLink key={tableKey} columns={WAITING_COLUMNS} rows={waiting.filter(matches)} rowKey={queueKey} paginationUnit="hồ sơ" emptyText="Không có hồ sơ đang chờ phù hợp." />}
  </section>;
}

/** Tải dữ liệu một trang làm việc; tải lại khi đổi phiên hoặc bấm "Tải lại". */
export function useWorkspaceData<T>(user: CurrentUser, load: (signal: AbortSignal) => Promise<T>, enabled = true) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [state, setState] = useState<LoadState<T>>(LOADING);

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    setState(LOADING);
    load(controller.signal)
      .then((data) => { if (!controller.signal.aborted) setState({ kind: 'ready', data }); })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 401) endSession('expired');
        else setState({ kind: 'error' });
      });
    return () => controller.abort();
  }, [enabled, load, endSession, retry, user.id, user.signedInAt]);

  return { state, reload: () => setRetry((value) => value + 1) };
}

export function WorkspaceNotices({ forbidden, state, onRetry }: { forbidden?: string; state?: LoadState<unknown>; onRetry: () => void }) {
  return (
    <>
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      {state?.kind === 'error' && (
        <Alert tone="danger" title="Không tải được dữ liệu trang làm việc" action={<button type="button" onClick={onRetry}>Tải lại</button>}>
          Thẻ chỉ số, việc cần làm và hồ sơ đang chờ người khác chưa hiển thị được.
        </Alert>
      )}
      {state?.kind === 'loading' && <section className="card pending-records__message" aria-busy="true">Đang tải trang làm việc…</section>}
    </>
  );
}
