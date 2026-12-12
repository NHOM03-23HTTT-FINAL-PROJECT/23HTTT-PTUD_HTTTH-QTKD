import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { createPortal } from 'react-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { Button } from '@/components/button/Button';
import { TextAreaField } from '@/components/form/TextAreaField';
import { SelectField } from '@/components/form/SelectField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import { contractsApi } from '../api/contractsApi';
import { ContractActionError, type Contract, type ContractCancellationRequest } from '../types/contract';

const LABELS = {
  'pending-sales': 'Chờ Trưởng phòng Kinh doanh',
  'pending-board': 'Chờ Ban Giám đốc',
  approved: 'Đã chấp thuận',
  rejected: 'Không chấp thuận',
};

export function CancellationPanel({
  contract,
  actionTarget,
  noticeTarget,
  onChange,
}: {
  contract: Contract;
  actionTarget: HTMLDivElement | null;
  noticeTarget?: HTMLDivElement | null;
  onChange: (next: Contract) => void;
}) {
  const { user } = useAuth();
  const { endSession } = useSession();
  const [modal, setModal] = useState<'new' | ContractCancellationRequest | null>(null);
  const [error, setError] = useState('');
  const { hash } = useLocation();
  const historyRef = useRef<HTMLElement>(null);
  const requestCount = contract.cancellationRequests?.length ?? 0;
  useEffect(() => {
    if (hash === '#de-nghi-huy' && requestCount) historyRef.current?.scrollIntoView({ block: 'start' });
  }, [hash, requestCount]);
  if (!user) return null;
  const requests = contract.cancellationRequests ?? [];
  const pending = requests.some((r) => r.status === 'pending-sales' || r.status === 'pending-board');
  const mayRequest =
    user.id === contract.ownerId &&
    user.roles.includes('NV_KD') &&
    user.permissions.has('contracts.create') &&
    !pending &&
    ['submitted', 'under-review', 'revision-requested', 'approved'].includes(contract.status);
  if (!requests.length && !mayRequest) return null;

  function failed(err: unknown) {
    if (err instanceof ContractActionError && err.code === 'SESSION_ENDED') {
      endSession('expired');
      return;
    }
    const messages: Record<string, string> = {
      NO_APPROVER:
        'Chưa xác định được người có thẩm quyền quyết định. Kiểm tra trưởng phòng hoặc đại diện Ban Giám đốc.',
      CONFLICT: 'Hồ sơ hoặc đề nghị vừa thay đổi. Tải lại trang trước khi thao tác tiếp.',
      CANCELLATION_PENDING: 'Hồ sơ đã có một đề nghị hủy đang chờ quyết định.',
      SIGNING_CANCELLATION_REQUIRED:
        'Hồ sơ có phiên ký đang chạy. Cần dừng ký qua chức năng ký điện tử trước khi hoàn tất quyết định hủy.',
      STATUS: 'Trạng thái hồ sơ không còn cho phép thao tác này hoặc đã có chữ ký.',
      NOT_ASSIGNEE: 'Bạn không phải người được giao quyết định tại cấp hiện tại.',
      STEP_DONE: 'Đề nghị đã được xử lý. Tải lại trang để xem kết quả.',
      IDEMPOTENCY_CONFLICT:
        'Yêu cầu trước đã được ghi nhận với nội dung khác. Tải lại hồ sơ để kiểm tra kết quả.',
    };
    setError(
      err instanceof ContractActionError
        ? (messages[err.code] ??
            'Chưa nhận được kết quả. Giữ nguyên nội dung và thử lại hoặc tải lại hồ sơ để kiểm tra.')
        : 'Chưa kết nối được với backend.',
    );
  }

  const history = requests.length > 0 && (
    <section ref={historyRef} id="de-nghi-huy" className="document-lifecycle__history" aria-label="Đề nghị hủy hồ sơ chưa ký">
      <h2>Đề nghị hủy hồ sơ chưa ký</h2>
      {pending && <p className="document-lifecycle__note">Trạng thái hồ sơ chỉ đổi sau quyết định hủy cuối cùng.</p>}
      {requests.map((r) => {
        const assigned =
          user.permissions.has('approvals.approve') &&
          (r.status === 'pending-sales'
            ? r.salesAssigneeId === user.id
            : r.status === 'pending-board' && r.boardAssigneeId === user.id);
        return (
          <article key={r.id} className="document-lifecycle__entry">
            <div><StatusBadge label={LABELS[r.status]} tone={r.status === 'approved' ? 'success' : r.status === 'rejected' ? 'danger' : 'warning'} />
              <time dateTime={r.requestedAt}>{formatDateTime(r.requestedAt)}</time></div>
            <p>Bên đề nghị: {r.party === 'company' ? 'Công ty ABC' : 'Khách hàng'}</p>
            <p>{r.reason}</p>
            <p>
              Người gửi: {r.requestedByName}
            </p>
            <p>
              Trưởng phòng: {r.salesAssigneeName}
              {r.salesDecidedAt
                ? ` · ${r.salesApproved ? 'Chấp thuận' : 'Không chấp thuận'} · ${formatDateTime(r.salesDecidedAt)} · ${r.salesReason || 'Không có ý kiến thêm'}`
                : ''}
            </p>
            {r.boardAssigneeName && (
              <p>
                Ban Giám đốc: {r.boardAssigneeName}
                {r.boardDecidedAt
                  ? ` · ${r.boardApproved ? 'Chấp thuận' : 'Không chấp thuận'} · ${formatDateTime(r.boardDecidedAt)} · ${r.boardReason || 'Không có ý kiến thêm'}`
                  : ''}
              </p>
            )}
            {(r.status === 'approved' || r.status === 'rejected') && (
              <p>
                {r.notificationStatus === 'Sent'
                  ? 'Đã gửi thông báo kết quả cho khách hàng.'
                  : r.notificationStatus === 'Failed'
                    ? 'Chưa gửi được thông báo kết quả cho khách hàng. Liên hệ bộ phận phụ trách.'
                    : 'Thông báo kết quả cho khách hàng đang chờ gửi.'}
              </p>
            )}
            {assigned && (
              <Button
                onClick={() => {
                  setError('');
                  setModal(r);
                }}
              >
                Xem xét đề nghị
              </Button>
            )}
          </article>
        );
      })}
    </section>
  );
  return (
    <>
      {mayRequest && actionTarget && createPortal(
        <Button variant="secondary" onClick={() => {
          setError('');
          setModal('new');
        }}>Đề nghị hủy</Button>, actionTarget
      )}
      {noticeTarget ? createPortal(history, noticeTarget) : history}
      {modal && (
        <CancellationDialog
          key={typeof modal === 'string' ? 'new' : modal.id}
          request={modal}
          contract={contract}
          error={error}
          onError={failed}
          onClose={() => setModal(null)}
          onDone={(next) => {
            setModal(null);
            setError('');
            onChange(next);
          }}
        />
      )}
    </>
  );
}

function CancellationDialog({
  request,
  contract,
  error,
  onError,
  onClose,
  onDone,
}: {
  request: 'new' | ContractCancellationRequest;
  contract: Contract;
  error: string;
  onError: (error: unknown) => void;
  onClose: () => void;
  onDone: (next: Contract) => void;
}) {
  const [party, setParty] = useState('company');
  const [reason, setReason] = useState('');
  const [approve, setApprove] = useState(true);
  const [invalid, setInvalid] = useState('');
  const [busy, setBusy] = useState(false);
  const requestKey = useRef(crypto.randomUUID());
  async function save() {
    if (busy) return;
    if ((request === 'new' || !approve) && !reason.trim()) {
      setInvalid('Nhập lý do.');
      return;
    }
    setBusy(true);
    try {
      const next =
        request === 'new'
          ? await contractsApi.requestCancellation(
              contract.code,
              { baseVersion: contract.version, party, reason },
              requestKey.current,
            )
          : await contractsApi.decideCancellation(
              contract.code,
              request.id,
              { baseVersion: request.version, approve, reason },
              requestKey.current,
            );
      onDone(next);
    } catch (err) {
      onError(err);
    } finally {
      setBusy(false);
    }
  }
  return (
    <Dialog
      title={request === 'new' ? 'Gửi đề nghị hủy hồ sơ' : 'Quyết định đề nghị hủy'}
      width={620}
      icon="file"
      tone="info"
      initialFocus="first"
      onClose={busy ? () => undefined : onClose}
      actions={
        <>
          <Button variant="secondary" disabled={busy} onClick={onClose}>
            Đóng
          </Button>
          <Button disabled={busy} onClick={() => void save()}>
            {busy ? 'Đang lưu…' : 'Xác nhận'}
          </Button>
        </>
      }
    >
      <div className="contract-dialog-form">
        <dl className="document-lifecycle__summary">
          <div><dt>Mã hồ sơ</dt><dd>{contract.code}</dd></div>
          <div><dt>Tên hồ sơ</dt><dd>{contract.title}</dd></div>
          <div><dt>Khách hàng</dt><dd>{contract.customerName}</dd></div>
          <div><dt>Người phụ trách</dt><dd>{contract.ownerName}</dd></div>
        </dl>
        {request === 'new' ? (
          <>
            <p className="document-lifecycle__note">Nếu được chấp thuận ở cấp cuối, hồ sơ chuyển sang Đã hủy và dừng xử lý.</p>
            <SelectField label="Bên đề nghị" required value={party} disabled={busy} placeholder="Chọn bên đề nghị"
              onChange={value => { if (value) setParty(value); }}
              options={[{ value: 'company', label: 'Công ty ABC' }, { value: 'customer', label: 'Khách hàng' }]} />
          </>
        ) : (
          <>
            <p>Lý do đề nghị: {request.reason}</p>
            <SelectField label="Quyết định" required value={approve ? 'approve' : 'reject'} disabled={busy} placeholder="Chọn quyết định"
              onChange={value => { if (value) { setApprove(value === 'approve'); setInvalid(''); } }}
              options={[{ value: 'approve', label: 'Chấp thuận' }, { value: 'reject', label: 'Không chấp thuận' }]} />
          </>
        )}
        <TextAreaField maxLength={4000}
          label={request === 'new' ? 'Lý do đề nghị hủy' : 'Ý kiến / lý do quyết định'}
          required={request === 'new' || !approve}
          value={reason}
          disabled={busy}
          error={invalid}
          onChange={(e) => {
            setReason(e.target.value);
            setInvalid('');
          }}
        />
        {error && (
          <Alert tone="danger" title="Chưa hoàn tất thao tác">
            {error}
          </Alert>
        )}
      </div>
    </Dialog>
  );
}
