import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { CurrentUser } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { approvalReviewPath } from '@/features/contracts/api/approvalApi';
import { ApiError } from '@/lib/http/client';
import type { WorkRecordType, WorkTask, WorkTaskAction, WorkWaiting } from '../types/workQueue';
import { TableCard } from './DashboardCards';
import { CodeLink, LOADING, type LoadState } from './workspaceShared';

const QUEUE_LIMIT = 8;

export const PAYMENT_UNAVAILABLE = 'Chức năng Bảng thanh toán chưa sẵn sàng';

const RECORD_TAB_LABEL: Record<WorkRecordType, string> = {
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

const ACTION_LABEL: Record<WorkTaskAction, string> = {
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
  'board-assign': 'Phân công',
  'board-self-assign': 'Tự nhận',
  'price-assign': 'Phân công',
};

type RecordRef = Pick<WorkTask, 'recordType' | 'code' | 'ref'>;

/** null khi hồ sơ chưa có màn hình. */
function recordPath({ recordType, code, ref }: RecordRef): string | null {
  switch (recordType) {
    case 'PaymentStatement': return ref ? ROUTES.paymentWorkflow(ref) : ROUTES.paymentLookup;
    case 'PaymentChangeRequest': return null;
    case 'PriceList': return ROUTES.priceListDetail(code);
    case 'Appendix': return ROUTES.appendixDetail(code);
    case 'Area': return ROUTES.areaDetail(code);
    case 'VolumePeriod': return ROUTES.outputPeriod(ref ?? '');
    default: return ROUTES.contractDetail(code);
  }
}

function actionPath(action: WorkTaskAction, task: RecordRef): string | null {
  if (action === 'pay-sign' || action === 'pay-company-sign' || (task.recordType === 'PaymentStatement' && action === 'assign'))
    return recordPath(task);
  if (action.startsWith('pay-')) return null;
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
    case 'board-assign': return ROUTES.approvalAssignments;
    case 'price-assign': return `${ROUTES.priceListDetail(task.code)}?action=assign`;
    case 'board-accept':
    case 'board-approve': return approvalReviewPath(task.ref ?? '', 'board');
    case 'board-sign': return ROUTES.signingInbox;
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
    : <Button variant={variant} disabled title={PAYMENT_UNAVAILABLE}>{children}</Button>;
}

function RecordCode({ record }: { record: RecordRef }) {
  const to = recordPath(record);
  return to ? <CodeLink code={record.code} to={to} /> : <span className="cell-code">{record.code}</span>;
}

const RECORD_COLUMNS: Column<Pick<WorkWaiting, 'recordType' | 'recordLabel' | 'code' | 'subject' | 'ref'>>[] = [
  { key: 'type', header: 'Loại hồ sơ', width: 92, render: (row) => <span className="queue-type">{row.recordLabel}</span> },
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
];

export type SelfAssign = { busyRef: string | null; run: (task: Pick<WorkTask, 'ref' | 'code'>) => void };

function taskColumns(showAssignment: boolean, selfAssign?: SelfAssign): Column<WorkTask>[] {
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
    {
      key: 'action',
      header: 'Thao tác',
      width: 230,
      render: (row) => (
        <div className="queue-actions">
          {row.primaryAction && <QueueButton to={actionPath(row.primaryAction, row)} variant="secondary">{ACTION_LABEL[row.primaryAction]}</QueueButton>}
          {row.secondaryAction?.endsWith('self-assign')
            ? <Button variant="ghost" disabled={!selfAssign || selfAssign.busyRef !== null} onClick={() => selfAssign?.run(row)}>{selfAssign?.busyRef === row.ref ? 'Đang nhận…' : ACTION_LABEL[row.secondaryAction]}</Button>
            : row.secondaryAction && <QueueButton to={actionPath(row.secondaryAction, row)} variant="ghost">{ACTION_LABEL[row.secondaryAction]}</QueueButton>}
        </div>
      ),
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
  {
    key: 'action',
    header: 'Thao tác',
    width: 230,
    render: (row) => (
      <div className="queue-actions">
        <QueueButton to={recordPath(row)} variant="secondary">
          {row.kind === 'Customer' ? 'Ghi nhận phản hồi' : 'Xem tiến độ'}
        </QueueButton>
        {row.canWithdraw && <QueueButton to={recordPath(row)} variant="ghost">Rút hồ sơ</QueueButton>}
      </div>
    ),
  },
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
  const path = recordPath(task);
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

/** Khối "Hồ sơ chờ tôi xử lý" kèm chip lọc theo loại hồ sơ của vai trò. */
export function TaskQueueCard({ tasks, types, showAssignment = false, selfAssign, viewAllTo }: {
  tasks: WorkTask[];
  types: WorkRecordType[];
  showAssignment?: boolean;
  selfAssign?: SelfAssign;
  viewAllTo?: string;
}) {
  const [filter, setFilter] = useState<WorkRecordType | 'all'>('all');
  const rows = tasks.filter((task) => filter === 'all' || task.recordType === filter);
  const tabs = [{ key: 'all' as const, label: 'Tất cả', count: tasks.length },
    ...types.map((type) => ({ key: type, label: RECORD_TAB_LABEL[type], count: tasks.filter((task) => task.recordType === type).length }))];
  return (
    <TableCard title={`Hồ sơ chờ tôi xử lý (${tasks.length})`} subtitle="Sắp xếp theo mức ưu tiên, cũ nhất trước trong cùng bậc" viewAllTo={viewAllTo}>
      <div className="action-queue__tabs" role="tablist" aria-label="Loại hồ sơ">
        {tabs.map((tab) => (
          <button
            key={tab.key}
            type="button"
            role="tab"
            aria-selected={tab.key === filter}
            className={`action-queue__tab${tab.key === filter ? ' action-queue__tab--active' : ''}`}
            onClick={() => setFilter(tab.key)}
          >
            {tab.label}
            <span className="action-queue__count">{tab.count}</span>
          </button>
        ))}
      </div>
      <p className="queue-group">Cần tôi xử lý <span>Hiển thị tối đa {QUEUE_LIMIT} dòng · {rows.length} hồ sơ</span></p>
      <DataTable columns={taskColumns(showAssignment, selfAssign)} rows={rows.slice(0, QUEUE_LIMIT)} rowKey={queueKey} emptyText="Bạn không có hồ sơ chờ xử lý" />
    </TableCard>
  );
}

export function WaitingCard({ rows }: { rows: WorkWaiting[] }) {
  return (
    <TableCard title={`Đang chờ người khác (${rows.length})`} subtitle="Hồ sơ đang ở bước của người khác, không tính vào số hồ sơ chờ tôi xử lý">
      <DataTable columns={WAITING_COLUMNS} rows={rows.slice(0, QUEUE_LIMIT)} rowKey={queueKey} emptyText="Không có hồ sơ nào đang chờ người khác." />
    </TableCard>
  );
}

/** Tải dữ liệu một trang làm việc; tải lại khi đổi phiên hoặc bấm "Tải lại". */
export function useWorkspaceData<T>(user: CurrentUser, load: (signal: AbortSignal) => Promise<T>) {
  const { endSession } = useSession();
  const [retry, setRetry] = useState(0);
  const [state, setState] = useState<LoadState<T>>(LOADING);

  useEffect(() => {
    const controller = new AbortController();
    setState(LOADING);
    load(controller.signal)
      .then((data) => setState({ kind: 'ready', data }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 401) endSession('expired');
        else setState({ kind: 'error' });
      });
    return () => controller.abort();
  }, [load, endSession, retry, user.id, user.signedInAt]);

  return { state, reload: () => setRetry((value) => value + 1) };
}

export function WorkspaceNotices({ forbidden, state, onRetry }: { forbidden?: string; state: LoadState<unknown>; onRetry: () => void }) {
  return (
    <>
      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}
      {state.kind === 'error' && (
        <Alert tone="danger" title="Không tải được dữ liệu trang làm việc" action={<button type="button" onClick={onRetry}>Tải lại</button>}>
          Thẻ chỉ số, việc cần làm và hồ sơ đang chờ người khác chưa hiển thị được.
        </Alert>
      )}
      {state.kind === 'loading' && <section className="card pending-records__message" aria-busy="true">Đang tải trang làm việc…</section>}
    </>
  );
}

export function workspaceMeta(user: CurrentUser): string {
  const today = new Intl.DateTimeFormat('vi-VN', {
    weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Asia/Ho_Chi_Minh',
  }).format(new Date());
  return `${user.primaryRole.name} · ${user.departmentInfo.name} · ${today}`;
}
