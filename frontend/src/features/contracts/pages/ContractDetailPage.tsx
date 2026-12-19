import { ContractSidebar } from '../components/ContractRelatedRecords';
import { ContractSection } from '../components/ContractFormParts';
import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert, type AlertTone } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { FileUploadField, type UploadedFile } from '@/features/contracts/components/ContractFileUpload';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { contractsApi } from '../api/contractsApi';
import {
  AttachmentList,
  ContractInfoSections,
  ContractUnavailable,
  ManagementInfoCard,
  ProgressSummaryCard,
  RecordNotice,
} from '../components/ContractDetailParts';
import { ContractApprovalPanel } from '../components/ContractApprovalPanel';
import { newId } from '../hooks/useContractDraftForm';
import { ContractActionError, CreateContractError, type Contract, type SubmitCheck } from '../types/contract';
import { CONTRACT_STATUS_BADGE, EDITABLE_STATUSES, RENEWAL_BADGE, STEP_LABELS } from '../utils/contractStatus';
import './Contracts.css';
import { DocumentLifecyclePanel } from '../components/DocumentLifecyclePanel';
import { Icon, type IconName } from '@/components/icon/Icon';
import { formatDate, formatDateTime, formatTime, todayIso } from '@/utils/format';
import { CustomerContactCard } from '../components/ExpiringContractParts';
import { deliveredNotice, NonRenewalDialog, RenewalAlerts, renewalFailure, useContractRenewal } from '../components/ContractRenewalParts';
import { renewalsApi } from '../api/renewalsApi';

export type ContractDetailState = { created?: boolean; replayed?: boolean; updated?: boolean; backTo?: string; attachmentUploadFailed?: boolean; estimateSaveFailed?: boolean };
export type ContractListState = { cancelled?: string };

type Load =
  | { kind: 'loading' }
  | { kind: 'ok'; contract: Contract }
  | { kind: 'forbidden' | 'not-found' | 'error' };
const HISTORY_EVENTS: Record<string, { label: string; icon: IconName }> = {
  CONTRACT_CREATED: { label: 'Tạo hồ sơ', icon: 'file-plus' },
  CONTRACT_UPDATED: { label: 'Cập nhật hồ sơ', icon: 'edit' },
  CONTRACT_AREAS_ASSIGNED: { label: 'Gán khu vực thực hiện', icon: 'map-pin' },
  CONTRACT_SUBMITTED: { label: 'Trình duyệt', icon: 'arrow-right' },
  CONTRACT_APPROVED: { label: 'Phê duyệt', icon: 'check' },
  CONTRACT_REJECTED: { label: 'Từ chối', icon: 'x-circle' },
  CONTRACT_CANCELLED: { label: 'Hủy hồ sơ', icon: 'x-circle' },
  CONTRACT_FILE_ADDED: { label: 'Thêm tệp', icon: 'file-plus' },
  CONTRACT_FILE_REMOVED: { label: 'Bỏ tệp', icon: 'file' },
  CANCELLATION_REQUESTED: { label: 'Gửi đề nghị hủy', icon: 'arrow-right' },
  CANCELLATION_DECIDED: { label: 'Xử lý đề nghị hủy', icon: 'file' },
};

/** SYS-CTR-06 · Xem chi tiết hợp đồng – kèm thao tác theo quyền và trạng thái (03, 04, 05, 07, 08, 09). */
export type PageNotice = { tone: AlertTone; title: string; body: string };

export function ContractDetailPage() {
  const { code = '' } = useParams();
  const { user } = useAuth();
  const { endSession } = useSession();
  const location = useLocation();
  const navigate = useNavigate();
  const arrival = location.state as ContractDetailState | null;
  const [load, setLoad] = useState<Load>({ kind: 'loading' });
  const [retry, setRetry] = useState(0);
  const [notice, setNotice] = useState<PageNotice | null>(null);
  const [submitCheck, setSubmitCheck] = useState<SubmitCheck | null>(null);
  const [checking, setChecking] = useState(false);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [lifecycleActions, setLifecycleActions] = useState<HTMLDivElement | null>(null);
  const [lifecycleNotices, setLifecycleNotices] = useState<HTMLDivElement | null>(null);
  const detailTarget = useRef(''); detailTarget.current = `${code}|${user?.id}`;
  const renewalEnabled = load.kind === 'ok' && ['active', 'expired'].includes(load.contract.status);
  const { renewal, setRenewal, reload: reloadRenewal } = useContractRenewal(code, renewalEnabled);
  const [nonRenewalOpen, setNonRenewalOpen] = useState(false);
  const [resending, setResending] = useState(false);

  useEffect(() => {
    if (!user) return;
    let active = true;
    setLoad({ kind: 'loading' });
    contractsApi
      .getDetail({ code })
      .then((contract) => active && setLoad({ kind: 'ok', contract }))
      .catch((error) => {
        if (!active) return;
        if (error instanceof ContractActionError && error.code === 'SESSION_ENDED')
          endSession(error.sessionStatus ?? 'expired');
        else if (error instanceof ContractActionError && error.code === 'FORBIDDEN')
          setLoad({ kind: 'forbidden' });
        else if (error instanceof ContractActionError && error.code === 'NOT_FOUND')
          setLoad({ kind: 'not-found' });
        else setLoad({ kind: 'error' });
      });
    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [code, retry, user?.id]);

  if (!user) return null;
  const breadcrumb = (
    <nav className="breadcrumb" aria-label="Đường dẫn">
      <Link to={ROUTES.contracts}>Hợp đồng</Link>
      <span className="breadcrumb__separator">/</span>
      {arrival?.backTo && <>
        <Link to={arrival.backTo}>Hợp đồng sắp hết hạn</Link>
        <span className="breadcrumb__separator">/</span>
      </>}
      <span className="breadcrumb__current" aria-current="page">
        {code}
      </span>
    </nav>
  );
  if (load.kind === 'loading')
    return (
      <>
        {breadcrumb}
        <p className="contract-loading">Đang tải hồ sơ…</p>
      </>
    );
  if (load.kind !== 'ok')
    return (
      <>
        {breadcrumb}
        <ContractUnavailable
          kind={load.kind}
          code={code}
          onRetry={load.kind === 'error' ? () => setRetry((n) => n + 1) : undefined}
        />
      </>
    );

  const contract = load.contract;
  const actor = { userId: user.id, signedInAt: user.signedInAt };
  const isOwner = contract.ownerId === user.id;
  const pendingCancellation = contract.cancellationRequests?.some(
    (r) => r.status === 'pending-sales' || r.status === 'pending-board',
  );
  const editable =
    isOwner &&
    !pendingCancellation &&
    user.permissions.has('contracts.create') &&
    EDITABLE_STATUSES.includes(contract.status);
  const badge = CONTRACT_STATUS_BADGE[contract.status];
  const inForce = ['signed', 'active', 'expired'].includes(contract.status);
  const mayCreateRelated = isOwner && user.permissions.has('contracts.create');
  const relatedRecords = {
    code: contract.code,
    contractId: contract.id,
    showLockedVolume: true,
    showAppendices: true,
    canAddAppendix: mayCreateRelated && ['approved', 'signing', 'signed', 'active'].includes(contract.status),
    active: contract.status === 'active',
    canAddPrice: mayCreateRelated && ['draft', 'revision-requested', 'approved', 'signed', 'active'].includes(contract.status),
  };
  const canCancelSigned = mayCreateRelated && contract.status === 'signed' && contract.effectiveFrom > todayIso();
  const canTerminate = mayCreateRelated && contract.status === 'active';
  const hasLifecycleActions = relatedRecords.canAddAppendix || canCancelSigned || canTerminate || renewal?.canPropose || renewal?.canRecordNonRenewal;
  const suspendedItems = contract.services.filter((item) => item.requiresArea && item.areaCode && item.areaActive === false);

  function apply(next: Contract | null, nextNotice: PageNotice | null) {
    if (next) setLoad({ kind: 'ok', contract: next });
    setNotice(nextNotice);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  async function refreshApprovalDetail() {
    const requestedTarget = `${code}|${user!.id}`;
    const next = await contractsApi.getDetail({ code });
    if (detailTarget.current !== requestedTarget) return;
    setLoad({ kind: 'ok', contract: next });
    setNotice(null);
  }

  function actionError(error: unknown, action: 'submit' | 'cancel'): PageNotice | null {
    if (error instanceof ContractActionError && error.code === 'SESSION_ENDED') {
      endSession(error.sessionStatus ?? 'expired');
      return null;
    }
    if (!(error instanceof ContractActionError))
      return {
        tone: 'danger',
        title: 'Chưa nhận được kết quả',
        body: 'Mất kết nối. Hồ sơ giữ nguyên trạng thái; hãy thử lại.',
      };
    const latest = CONTRACT_STATUS_BADGE[error.status ?? contract.status].label;
    const verb = action === 'submit' ? 'trình duyệt' : 'hủy';
    switch (error.code) {
      case 'NOT_OWNER':
      case 'FORBIDDEN':
        return {
          tone: 'danger',
          title: 'Không đủ quyền',
          body: `Chỉ người phụ trách hồ sơ mới được ${verb}. Hồ sơ giữ nguyên trạng thái.`,
        };
      case 'STATUS':
        return {
          tone: 'warning',
          title:
            action === 'submit' ? 'Hồ sơ không ở trạng thái được trình' : 'Hồ sơ không còn ở trạng thái Nháp',
          body: `Trạng thái mới nhất: ${latest}. Hệ thống từ chối ${verb}${action === 'submit' && error.status === 'submitted' ? ' và không tạo thêm lượt duyệt cho cùng lần trình' : ''}.`,
        };
      case 'MISSING':
        return {
          tone: 'danger',
          title: 'Hồ sơ thiếu thông tin bắt buộc',
          body: `Bổ sung rồi trình lại: ${error.items?.join('; ')}.`,
        };
      case 'AREA_INACTIVE':
        return {
          tone: 'danger',
          title: 'Có hạng mục dùng khu vực đã Tạm ngưng',
          body: `Chờ Trưởng phòng Khai thác gán khu vực khác cho: ${error.items?.join('; ')}. Hồ sơ chưa được trình.`,
        };
      case 'NO_APPROVER':
        return {
          tone: 'warning',
          title: 'Chưa xác định được người duyệt',
          body: 'Quy trình phê duyệt chưa được cấu hình hoặc chưa có Trưởng phòng Kinh doanh được giao cho phạm vi hồ sơ. Liên hệ Quản trị hệ thống; hồ sơ giữ nguyên trạng thái.',
        };
      case 'SAVE_FAILED':
        return {
          tone: 'danger',
          title: action === 'submit' ? 'Gửi trình duyệt thất bại' : 'Hủy không thành công',
          body: 'Hệ thống chưa ghi nhận thao tác; không tạo lượt duyệt dở dang hoặc trùng. Thử lại khi sự cố được khắc phục.',
        };
      default:
        return { tone: 'danger', title: 'Không thể thực hiện thao tác', body: 'Đã xảy ra lỗi. Hãy thử lại.' };
    }
  }

  async function openSubmit() {
    setChecking(true);
    setNotice(null);
    try {
      setSubmitCheck(await contractsApi.checkSubmit({ ...actor, code }));
    } catch (error) {
      apply(null, actionError(error, 'submit'));
    } finally {
      setChecking(false);
    }
  }

  async function setAttachments(attachments: UploadedFile[]) {
    setUploading(true);
    try {
      const next = await contractsApi.setAttachments({ ...actor, code, attachments });
      setLoad({ kind: 'ok', contract: { ...contract, ...next } });
    } catch (error) {
      if (error instanceof CreateContractError && error.code === 'SESSION_ENDED')
        endSession(error.sessionStatus ?? 'disabled');
      else
        setNotice({
          tone: 'danger',
          title: 'Chưa thể cập nhật tệp đính kèm',
          body: 'Dữ liệu tệp trên màn hình chưa được ghi nhận. Hãy thử lại.',
        });
    } finally {
      setUploading(false);
    }
  }

  async function resendNotice() {
    setResending(true);
    try {
      const next = await renewalsApi.resendNotice(code);
      setRenewal(next);
      const last = next.notices[0];
      apply(null, last?.delivered
        ? { tone: 'success', title: 'Đã gửi lại thông báo kết thúc', body: `Đã gửi ${last.recipients.length} người nhận lúc ${formatDateTime(last.sentAt)}.` }
        : { tone: 'warning', title: 'Thông báo chưa gửi được', body: 'Chưa có người nhận ở Phòng Khai thác và Phòng Kế toán. Thử lại sau.' });
    } catch (error) {
      apply(null, renewalFailure(error, renewal));
    } finally {
      setResending(false);
    }
  }

  return (
    <>
      {breadcrumb}
      {nonRenewalOpen && renewal && (
        <NonRenewalDialog contractCode={contract.code} customerName={contract.customerName} renewal={renewal}
          onClose={() => setNonRenewalOpen(false)}
          onBlocked={(blocked) => { setNonRenewalOpen(false); reloadRenewal(); apply(null, blocked); }}
          onDone={(next) => { setNonRenewalOpen(false); setRenewal(next); apply(null, deliveredNotice(next)); }} />
      )}
      <ContractApprovalPanel key={contract.id ?? contract.code} user={user} contract={contract} onRefresh={refreshApprovalDetail}>
        {({ reviewAction, reviewNotice, reviewCard }) => <>
          <div className="page-header">
            <div className="page-header__title contract-detail-title">
              <div>
                <h1>{contract.title}</h1>
                <StatusBadge label={badge.label} tone={badge.tone} />
                {contract.status === 'active' && renewal?.renewalStatus && <StatusBadge {...RENEWAL_BADGE[renewal.renewalStatus]} />}
              </div>
              <p>
                {contract.code} · {contract.customerName} · {contract.contractType}
              </p>
            </div>
            <div className="page-header__actions">
              {isOwner && user.permissions.has('contracts.create') && contract.status === 'approved' && (
                <ButtonLink to={ROUTES.signing(code)}>Gửi ký</ButtonLink>
              )}
              <ButtonLink to={ROUTES.signingProgress(code)} variant="secondary">Theo dõi ký kết</ButtonLink>
              {editable && (
                <ButtonLink to={ROUTES.contractEdit(code)} variant="secondary">
                  Chỉnh sửa
                </ButtonLink>
              )}
              {contract.id && user?.permissions.has('audit.view') && (
                // A1: mở nhật ký đã lọc theo hồ sơ này; không giới hạn thời gian mặc định.
                <ButtonLink to={`${ROUTES.auditLogs}?entityId=${encodeURIComponent(contract.id)}`} variant="secondary">
                  Xem nhật ký
                </ButtonLink>
              )}
              {editable && contract.status === 'draft' && (
                <Button
                  variant="secondary"
                  onClick={() => {
                    setNotice(null);
                    setCancelOpen(true);
                  }}
                >
                  Hủy hồ sơ
                </Button>
              )}
              {editable && (
                <Button disabled={checking} onClick={() => void openSubmit()}>
                  {checking
                    ? 'Đang kiểm tra…'
                    : contract.status === 'revision-requested'
                      ? 'Trình lại'
                      : 'Gửi trình duyệt'}
                </Button>
              )}
              {renewal?.canResendNotice && (
                <Button variant="secondary" disabled={resending} onClick={() => void resendNotice()}>Gửi lại thông báo</Button>
              )}
              {hasLifecycleActions && (
                <details className="contract-lifecycle-menu"
                  onBlur={(event) => {
                    if (!event.currentTarget.contains(event.relatedTarget)) event.currentTarget.open = false;
                  }}
                  onKeyDown={(event) => {
                    if (event.key !== 'Escape' || !event.currentTarget.open) return;
                    event.stopPropagation();
                    event.currentTarget.open = false;
                    event.currentTarget.querySelector('summary')?.focus();
                  }}>
                  <summary className="btn btn--secondary">
                    Thao tác hợp đồng <Icon name="chevron" size={14} />
                  </summary>
                  <div className="contract-lifecycle-menu__items" onClick={(event) => {
                    if ((event.target as HTMLElement).closest('a, button')) {
                      const menu = event.currentTarget.parentElement as HTMLDetailsElement;
                      menu.open = false;
                      menu.querySelector('summary')?.focus();
                    }
                  }}>
                    {relatedRecords.canAddAppendix && <Link to={ROUTES.appendixCreate(code)}>Tạo phụ lục</Link>}
                    {renewal?.canPropose && <Link to={ROUTES.renewalCreate(code)}>Đề xuất gia hạn</Link>}
                    {renewal?.canRecordNonRenewal && <button type="button" onClick={() => {
                      setNotice(null);
                      setNonRenewalOpen(true);
                    }}>Ghi nhận không gia hạn</button>}
                    {canCancelSigned && <Link to={ROUTES.contractExitCreate(code, 'cancellation')}>Hủy hợp đồng</Link>}
                    {canTerminate && <Link to={ROUTES.contractExitCreate(code, 'termination')}>Chấm dứt hợp đồng</Link>}
                  </div>
                </details>
              )}
              {renewal?.contractStatus === 'Expired' && renewal.appendix && !['Signed', 'Active', 'Expired'].includes(renewal.appendix.status) && (
                <ButtonLink to={ROUTES.appendixDetail(renewal.appendix.code)} variant="secondary">Mở {renewal.appendix.code} (chờ ký)</ButtonLink>
              )}
              {isOwner && contract.status === 'expired' && user.permissions.has('contracts.create') && (
                <ButtonLink to={ROUTES.contractCreate}>Lập hợp đồng mới</ButtonLink>
              )}
              {reviewAction}
              <div ref={setLifecycleActions} className="document-lifecycle__action-slot" />
            </div>
          </div>

          {arrival?.created && !notice && (
            <Alert tone="success" title="Tạo hợp đồng thành công">
              Đã tạo hồ sơ {contract.code} ở trạng thái Nháp và ghi nhận bạn là người phụ trách. Có thể bổ sung
              tệp đính kèm ngay; hồ sơ chưa gửi phê duyệt.
              {arrival.replayed ? ' Đây là kết quả của yêu cầu đã được xử lý trước đó.' : ''}
            </Alert>
          )}
          {arrival?.attachmentUploadFailed && !notice && (
            <Alert tone="warning" title="Một số tệp chưa tải lên">
              Hợp đồng đã lưu. Kiểm tra danh sách tệp và thêm lại các tệp còn thiếu.
            </Alert>
          )}
          {arrival?.estimateSaveFailed && !notice && (
            <Alert tone="warning" title="Chưa xác nhận được số lượng ước tính">
              Hợp đồng đã lưu. Kiểm tra số lượng từng hạng mục trước khi tiếp tục.
            </Alert>
          )}
          {arrival?.updated && !notice && (
            <Alert tone="success" title="Cập nhật hợp đồng thành công">
              Thông tin vừa thay đổi đã được lưu và ghi nhật ký; trạng thái hồ sơ giữ nguyên ({badge.label}).
            </Alert>
          )}
          {notice && (
            <Alert tone={notice.tone} title={notice.title}>
              {notice.body}
            </Alert>
          )}
          {suspendedItems.length > 0 && (
            <Alert tone="warning" title="Khu vực thực hiện đang tạm ngưng">
              <ul className="contract-suspended-areas">
                {suspendedItems.map((item) => (
                  <li key={item.id}>
                    {item.serviceName} · {item.areaCode}
                    {item.areaName ? ` – ${item.areaName}` : ''}
                    {item.areaSuspendedAt ? ` · tạm ngưng từ ${formatDateTime(item.areaSuspendedAt)}` : ''}
                  </li>
                ))}
              </ul>
              Trạng thái và hiệu lực hợp đồng giữ nguyên. Vui lòng trao đổi với khách hàng và lập phụ lục chuyển địa điểm
              nếu cần.
            </Alert>
          )}
          {!editable && isOwner && contract.status === 'submitted' && (
            <Alert tone="info" title="Hồ sơ đã trình – không chỉnh sửa trực tiếp">
              Hồ sơ đang chờ Trưởng phòng Kinh doanh tiếp nhận. Nội dung bị khóa trong suốt quy trình phê duyệt.
            </Alert>
          )}

          {renewal && <RenewalAlerts renewal={renewal} busy={resending} onResend={() => void resendNotice()} />}
          <RecordNotice contract={contract} />
          {reviewNotice}
          <div ref={setLifecycleNotices} className="document-lifecycle__notices" />

          <div className={`contract-layout contract-detail-layout${reviewCard ? ' contract-detail-layout--review' : ''}`}>
            <div className="contract-detail-main">
              <ContractInfoSections contract={contract} />
              {!!contract.history?.length && (
                <ContractSection title="Lịch sử thay đổi" summary={`${contract.history.length} thay đổi`}>
                  <div className="contract-history__head" aria-hidden="true"><span>Thời gian</span><span>Hoạt động</span><span>Người thực hiện</span></div>
                  <ol className="contract-history">
                    {[...contract.history].sort((a, b) => Date.parse(b.at) - Date.parse(a.at)).map((entry, index) => {
                      const automated = entry.note === 'Scheduled lifecycle transition';
                      const event = HISTORY_EVENTS[entry.action] ?? { label: 'Cập nhật hồ sơ', icon: 'edit' as const };
                      const note = automated ? 'Chuyển trạng thái tự động'
                        : entry.note?.replace(/^Lượt (\d+)$/u, 'Lượt duyệt $1');
                      return (
                        <li key={`${entry.at}-${index}`}>
                          <span className="contract-history__node"><Icon name={automated ? 'clock' : event.icon} size={14} /></span>
                          <time className="contract-history__time" dateTime={entry.at}>
                            <strong>{formatTime(entry.at)}</strong><span>{formatDate(entry.at)}</span>
                          </time>
                          <div className="contract-history__content">
                            <strong>{event.label}</strong>
                            {note && <p>{note}</p>}
                          </div>
                          <div className="contract-history__meta">
                            <Icon name={automated ? 'workflow' : 'user'} size={14} />
                            <span>{automated ? 'Hệ thống' : entry.byName?.trim() || '—'}</span>

                          </div>
                        </li>
                      );
                    })}
                  </ol>
                </ContractSection>
              )}
            </div>
            <ContractSidebar records={relatedRecords} progress={<ProgressSummaryCard contract={contract} refresh={() => setRetry(value => value + 1)} />}>
              {reviewCard}
              <ManagementInfoCard contract={contract} />
              {inForce && user.permissions.has('customers.view') && <CustomerContactCard key={contract.customerCode} customerCode={contract.customerCode} />}
              {editable ? (
                <section className="side-card">
                  <FileUploadField
                    headerTitle={`Tệp đính kèm (${contract.attachments.length})`}
                    multiple={false}
                    onDownload={(file) => contractsApi.download(contract.code, file.id!, file.name)}
                    label="Tệp hợp đồng"
                    files={contract.attachments}
                    disabled={uploading}
                    buttonLabel={uploading ? 'Đang tải…' : 'Thêm tệp'}
                    onChange={(files) => void setAttachments(files)}
                  />
                </section>
              ) : (
                <AttachmentList contract={contract} />
              )}
            </ContractSidebar>
          </div>
        </>}
      </ContractApprovalPanel>

      <DocumentLifecyclePanel key={contract.code} code={contract.code} actionTarget={lifecycleActions}
        noticeTarget={lifecycleNotices} onChanged={() => setRetry(n => n + 1)} />

      {submitCheck && (
        <SubmitDialog
          contract={contract}
          check={submitCheck}
          actor={actor}
          onClose={() => setSubmitCheck(null)}
          onDone={(next, replayed) => {
            setSubmitCheck(null);
            apply(next, {
              tone: 'success',
              title: 'Gửi trình duyệt thành công',
              body: `${next.code} chuyển sang Đã trình và được giao cho ${submitCheck.salesReviewer} (${STEP_LABELS.sales}). Hồ sơ bị khóa chỉnh sửa trực tiếp.${submitCheck.resubmit ? ' Lượt mới bắt đầu lại từ bước Trưởng phòng; kết quả các lượt trước được giữ trong lịch sử.' : ''}${replayed ? ' Đây là kết quả của yêu cầu đã gửi trước đó.' : ''}`,
            });
          }}
          onError={(error) => {
            setSubmitCheck(null);
            apply(null, actionError(error, 'submit'));
          }}
        />
      )}
      {cancelOpen && (
        <CancelDialog
          contract={contract}
          actor={actor}
          onClose={() => setCancelOpen(false)}
          onDone={() => {
            const state: ContractListState = { cancelled: code };
            navigate(ROUTES.contracts, { state });
          }}
          onError={(error) => {
            setCancelOpen(false);
            apply(null, actionError(error, 'cancel'));
          }}
        />
      )}
    </>
  );
}

type Actor = { userId: string; signedInAt: string };

/** 04.1 / 04.8: xác nhận mã hồ sơ, khách hàng, tuyến duyệt; một Idempotency-Key cho mỗi lần mở hộp thoại. */
function SubmitDialog({
  contract,
  check,
  actor,
  onClose,
  onDone,
  onError,
}: {
  contract: Contract;
  check: SubmitCheck;
  actor: Actor;
  onClose: () => void;
  onDone: (contract: Contract, replayed: boolean) => void;
  onError: (error: unknown) => void;
}) {
  const requestId = useRef(newId());
  const [busy, setBusy] = useState(false);

  async function confirm() {
    if (busy) return;
    setBusy(true);
    try {
      const result = await contractsApi.submit({
        ...actor,
        code: contract.code,
        idempotencyKey: requestId.current,
      });
      onDone(result.contract, result.replayed);
    } catch (error) {
      onError(error);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      title={check.resubmit ? 'Trình lại hồ sơ sau chỉnh sửa?' : 'Gửi trình duyệt hợp đồng?'}
      icon="workflow"
      tone="info"
      width={560}
      initialFocus="first"
      onClose={busy ? () => undefined : onClose}
      actions={
        <>
          <Button variant="secondary" disabled={busy} onClick={onClose}>
            Hủy
          </Button>
          <Button disabled={busy} onClick={() => void confirm()}>
            {busy ? 'Đang gửi…' : 'Xác nhận trình'}
          </Button>
        </>
      }
    >
      <div className="dialog__body contract-dialog-summary">
        <dl>
          <div>
            <dt>Mã hợp đồng</dt>
            <dd>{contract.code}</dd>
          </div>
          <div>
            <dt>Khách hàng</dt>
            <dd>{contract.customerName}</dd>
          </div>
          <div>
            <dt>Tuyến duyệt</dt>
            <dd>Trưởng phòng Kinh doanh → Pháp chế → Ban Giám đốc</dd>
          </div>
          <div>
            <dt>Bước đầu giao cho</dt>
            <dd>{check.salesReviewer}</dd>
          </div>
        </dl>
        <p>
          {check.resubmit
            ? 'Hệ thống tạo lượt duyệt mới bắt đầu lại từ Trưởng phòng Kinh doanh; kết quả các lượt trước được giữ trong lịch sử.'
            : 'Sau khi trình, hồ sơ chuyển sang Đã trình và không được chỉnh sửa trực tiếp.'}
        </p>
      </div>
    </Dialog>
  );
}

/** 05.1 / 05.2: xác nhận hủy, lý do bắt buộc; lỗi lưu (05.3) giữ hộp thoại để thử lại. */
function CancelDialog({
  contract,
  actor,
  onClose,
  onDone,
  onError,
}: {
  contract: Contract;
  actor: Actor;
  onClose: () => void;
  onDone: () => void;
  onError: (error: unknown) => void;
}) {
  const requestId = useRef(newId());
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  async function confirm() {
    if (!reason.trim()) {
      setError('Nhập lý do hủy hồ sơ.');
      return;
    }
    setBusy(true);
    setFailed(false);
    try {
      await contractsApi.cancel({
        ...actor,
        code: contract.code,
        reason,
        baseVersion: contract.version,
        idempotencyKey: requestId.current,
      });
      onDone();
    } catch (err) {
      if (err instanceof ContractActionError && err.code === 'SAVE_FAILED') setFailed(true);
      else if (err instanceof ContractActionError && err.code === 'VALIDATION')
        setError('Nhập lý do hủy hồ sơ.');
      else onError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      title="Hủy hồ sơ dự thảo?"
      icon="alert"
      tone="danger"
      width={540}
      initialFocus="first"
      onClose={busy ? () => undefined : onClose}
      actions={
        <>
          <Button variant="secondary" disabled={busy} onClick={onClose}>
            Không
          </Button>
          <Button variant="danger" disabled={busy} onClick={() => void confirm()}>
            {busy ? 'Đang hủy…' : 'Xác nhận hủy'}
          </Button>
        </>
      }
    >
      <div className="dialog__body contract-dialog-form">
        <dl className="contract-dialog-summary">
          <div>
            <dt>Mã hồ sơ</dt>
            <dd>{contract.code}</dd>
          </div>
          <div>
            <dt>Tên hợp đồng</dt>
            <dd>{contract.title}</dd>
          </div>
        </dl>
        <Alert tone="warning" title="Hồ sơ bị hủy sẽ không thể tiếp tục chỉnh sửa hoặc trình duyệt">
          Hồ sơ chuyển sang Đã hủy; lý do, người hủy và thời điểm hủy được lưu lại.
        </Alert>
        {failed && (
          <Alert tone="danger" title="Hủy không thành công">
            Hệ thống chưa cập nhật trạng thái; hồ sơ vẫn ở Nháp. Hãy thử lại.
          </Alert>
        )}
        <TextAreaField
          label="Lý do hủy"
          required
          maxLength={4000}
          value={reason}
          error={error}
          hint="Lý do được lưu cùng người hủy và thời điểm hủy."
          disabled={busy}
          onChange={(event) => {
            setReason(event.target.value);
            setError('');
          }}
        />
      </div>
    </Dialog>
  );
}
