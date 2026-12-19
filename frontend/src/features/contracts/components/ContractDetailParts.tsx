import { ContractManagementCard } from './ContractManagementCard';
import { Link } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { formatFileSize } from '@/features/contracts/components/ContractFileUpload';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApprovalProgressCard } from '@/components/feedback/ApprovalProgressCard';
import { ApprovalTimeline } from '@/components/feedback/ApprovalTimeline';
import { ROUTES } from '@/constants/routes';
import { roleName } from '@/features/users/utils/userPresentation';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { contractsApi } from '../api/contractsApi';
import type { ApprovalRound, ApprovalStep, Contract } from '../types/contract';
import {
  CONTRACT_STATUS_BADGE,
  DECISION_LABELS,
  approvalRoundBadge,
  STEP_STATE_BADGE,
} from '../utils/contractStatus';
import { ContractSection, ContractStepGroup, CustomerSnapshot, Summary } from './ContractFormParts';
import { useEffect, useState } from 'react';
import { Alert } from '@/components/feedback/Alert';
import { appendicesApi } from '../api/appendicesApi';
import type { EffectiveContract } from '../types/appendix';
import { documentErrorMessage } from '../utils/documentPresentation';
import { stepLabel } from '../utils/approvalReview';

type EffectiveLoad = { key: string; data: EffectiveContract } | { key: string; error: unknown };

/** Nội dung hồ sơ chỉ xem (06.1): khách hàng, thông tin chung, hạng mục kèm khu vực, nội dung. */
export function ContractInfoSections({ contract }: { contract: Contract }) {
  const customer =
    contract.customerSnapshot ??
    contractsApi.getFormOptions().customers.find((item) => item.code === contract.customerCode);
  const showEffective = ['signed', 'active', 'expired'].includes(contract.status);
  const [effective, setEffective] = useState<EffectiveLoad | null>(null);
  const [effectiveRetry, setEffectiveRetry] = useState(0);
  const effectiveKey = `${contract.code}:${contract.version}:${contract.status}:${effectiveRetry}`;
  useEffect(() => {
    if (!showEffective) return;
    const controller = new AbortController();
    appendicesApi.effective(contract.code, controller.signal)
      .then(data => { if (!controller.signal.aborted) setEffective({ key: effectiveKey, data }); })
      .catch(error => { if (!controller.signal.aborted) setEffective({ key: effectiveKey, error }); });
    return () => controller.abort();
  }, [showEffective, contract.code, effectiveKey]);
  const current = effective?.key === effectiveKey ? effective : null;
  return (
    <ContractStepGroup className="contract-card">
      <ContractSection step={1} title="Khách hàng" summary={`${contract.customerCode} · ${contract.customerName}`}>
        <CustomerSnapshot
          customer={customer}
          fallback={`${contract.customerCode} · ${contract.customerName}`}
        />
      </ContractSection>
      <hr className="contract-divider" />
      <ContractSection step={2} title="Thông tin chung" summary={`${contract.contractType} · ${formatDate(contract.effectiveFrom)} – ${formatDate(contract.effectiveTo)}`}>
        <dl className="contract-summary">
          <Summary label="Loại hợp đồng" value={contract.contractType} />
          <Summary
            label={showEffective ? 'Thời hạn gốc' : 'Hiệu lực'}
            value={`${formatDate(contract.effectiveFrom)} – ${formatDate(contract.effectiveTo)}`}
          />
          <Summary label="Giá trị" value={formatMoney(contract.value)} />
          <Summary label="Điều khoản thanh toán" value={contract.paymentTerm} />
        </dl>
      </ContractSection>
      <hr className="contract-divider" />
      {showEffective && <>
        <ContractSection step={3} title="Nội dung đang áp dụng" description="Theo hợp đồng và các phụ lục có hiệu lực hôm nay.">
          {!current ? <p className="contract-loading" role="status">Đang tải nội dung áp dụng…</p>
            : 'error' in current ? <Alert tone="danger" title="Chưa tải được nội dung áp dụng" action={<Button variant="ghost" onClick={() => setEffectiveRetry(n => n + 1)}>Thử lại</Button>}>{documentErrorMessage(current.error)}</Alert>
            : !current.data.isEffective ? <p className="side-card__subtitle">Hợp đồng hiện không có hiệu lực.</p>
            : <>
              <dl className="contract-summary">
                <Summary label="Thời hạn đang áp dụng" value={`${formatDate(contract.effectiveFrom)} – ${formatDate(current.data.effectiveEnd)}`} />
                <Summary label="Phụ lục đang áp dụng" value={current.data.applicableAppendices.map(appendix => appendix.code).join(', ') || 'Không có'} />
              </dl>
              {current.data.services.length ? <div className="contract-detail-services" role="group" aria-label="Dịch vụ và khu vực đang áp dụng">
                {current.data.services.map(service => (
                  <div key={JSON.stringify([service.serviceCode, service.areaCode])} className="contract-detail-services__row">
                    <span><strong>{service.serviceName}</strong><span>{service.serviceCode} · {service.unit}</span></span>
                    <span className="contract-detail-services__area">
                      {service.areaCode ? <><Icon name="map-pin" size={14} />{service.areaName ? `${service.areaCode} · ${service.areaName}` : service.areaCode}</> : 'Không gắn mặt bằng'}
                    </span>
                  </div>
                ))}
              </div> : <p className="side-card__subtitle">Không có dịch vụ đang áp dụng.</p>}
              {current.data.applicableAppendices.filter(appendix => appendix.termsAfter || appendix.otherAfter).map(appendix => (
                <div key={appendix.id} className="contract-content-readonly">
                  <strong>{appendix.code}</strong>
                  {appendix.termsAfter && <p>Điều khoản theo phụ lục{'\n'}{appendix.termsAfter}</p>}
                  {appendix.otherAfter && <p>{appendix.otherName || 'Nội dung điều chỉnh khác'}{'\n'}{appendix.otherAfter}</p>}
                </div>
              ))}
            </>}
        </ContractSection>
        <hr className="contract-divider" />
      </>}
      <ContractSection step={showEffective ? 4 : 3} title={showEffective ? 'Dịch vụ và khu vực theo hợp đồng gốc' : 'Phạm vi dịch vụ & khu vực thực hiện'}
        summary={`${contract.services.length} hạng mục dịch vụ`}>
        <div className="contract-detail-services">
          {contract.services.map((item) => (
            <div key={item.id} className="contract-detail-services__row">
              <span>
                <strong>{item.serviceName}</strong>
                <span>
                  {item.serviceCode} · {item.unit}
                </span>
                {item.estimatedQuantity != null && <span>Ước tính: {Number(item.estimatedQuantity).toLocaleString('vi-VN')} {item.unit}</span>}
              </span>
              {item.requiresArea ? (
                <span className="contract-detail-services__area">
                  <Icon name="map-pin" size={14} />
                  {item.areaCode || 'Chờ Trưởng phòng Khai thác gán khu vực'}
                  {item.areaCode &&
                    item.areaActive === false && (
                      <StatusBadge label="Tạm ngưng" tone="warning" />
                    )}
                </span>
              ) : (
                <span className="contract-detail-services__area">Không gắn mặt bằng</span>
              )}
            </div>
          ))}
        </div>
      </ContractSection>
      <hr className="contract-divider" />
      <ContractSection step={showEffective ? 5 : 4} title={showEffective ? 'Nội dung hợp đồng gốc' : 'Nội dung hợp đồng'}
        summary={contract.content || 'Chưa có nội dung.'}>
        <div className="contract-content-readonly">{contract.content}</div>
      </ContractSection>
    </ContractStepGroup>
  );
}

export function ManagementInfoCard({ contract }: { contract: Contract }) {
  const badge = CONTRACT_STATUS_BADGE[contract.status];
  return <ContractManagementCard fields={[
    ['Mã hợp đồng', contract.code],
    ['Trạng thái', <StatusBadge {...badge} />],
    ['Người lập · phụ trách', contract.ownerName],
    ['Thời điểm tạo', formatDateTime(contract.createdAt)],
    ['Cập nhật gần nhất', `${formatDateTime(contract.updatedAt)} · phiên bản ${contract.version}`],
  ]} />;
}

/** Danh sách tệp chỉ xem; trạng thái chưa có tài liệu theo SYS-CTR-06 A1. */
export function AttachmentList({ contract }: { contract: Contract }) {
  const [failed, setFailed] = useState(false);
  return (
    <section className="side-card">
      <h2 className="side-card__title">Tệp đính kèm ({contract.attachments.length})</h2>
      {contract.attachments.length === 0 ? (
        <p className="side-card__subtitle">Chưa có tệp đính kèm.</p>
      ) : (
        <ul className="file-list">
          {contract.attachments.map((file) => (
            <li key={file.name} className="file-list__item">
              <Icon name="file" className="file-list__icon" />
              {file.id ? (
                <button
                  type="button"
                  className="file-list__name"
                  title={file.name}
                  onClick={() => {
                    setFailed(false);
                    void contractsApi
                      .download(contract.code, file.id!, file.name)
                      .catch(() => setFailed(true));
                  }}
                >
                  {file.name}
                </button>
              ) : (
                <span className="file-list__name" title={file.name}>{file.name}</span>
              )}
              <span className="file-list__size">{formatFileSize(file.size)}</span>
            </li>
          ))}
        </ul>
      )}
      {failed && (
        <p role="alert">
          Chưa tải được tệp. Tệp demo có thể chỉ có metadata; thử lại hoặc liên hệ người phụ trách.
        </p>
      )}
    </section>
  );
}

/** Tóm tắt tiến độ trên chi tiết (06 bước 7); chưa trình thì không hiển thị tuyến duyệt (A2). */
export function ProgressSummaryCard({ contract, refresh }: { contract: Contract; refresh?: () => void }) {
  return <>
    <ContractApprovalProgress rounds={contract.rounds} refresh={refresh} />
    <Link className="contract-link" to={ROUTES.contractProgress(contract.code)}>
      Tiến độ và lịch sử phê duyệt <Icon name="arrow-right" size={14} />
    </Link>
  </>;
}

export function ContractApprovalProgress({ rounds, refresh }: { rounds: ApprovalRound[]; refresh?: () => void }) {
  return <ApprovalProgressCard refresh={refresh} rounds={[...rounds].sort((a, b) => b.no - a.no).map(round => ({
    id: round.id ?? String(round.no), label: 'Lượt duyệt ' + round.no, version: round.contractVersion,
    by: round.submittedByName, at: round.submittedAt, badge: approvalRoundBadge(round), steps: contractTimelineSteps(round),
    snapshot: round.submittedContent && <div className="price-progress__snapshot">
      <dl className="price-progress__facts">
        <div><dt>Mã hồ sơ</dt><dd>{round.submittedContent.code || '—'}</dd></div>
        <div><dt>Tên hồ sơ</dt><dd>{round.submittedContent.title || '—'}</dd></div>
        <div><dt>Bắt đầu</dt><dd>{round.submittedContent.startDate ? formatDate(round.submittedContent.startDate) : '—'}</dd></div>
        <div><dt>Kết thúc</dt><dd>{round.submittedContent.endDate ? formatDate(round.submittedContent.endDate) : '—'}</dd></div>
      </dl>
      {round.submittedContent.paymentTerms && <div><strong>Điều khoản thanh toán</strong><p>{round.submittedContent.paymentTerms}</p></div>}
      {round.submittedContent.content && <details className="price-progress__disclosure">
        <summary>Nội dung hợp đồng</summary><p className="approval-progress__document">{round.submittedContent.content}</p>
      </details>}
    </div>,
  }))} />;
}

function stepMeta(step: ApprovalStep): { meta?: string; role?: string; time?: { value: string; label: string } } {
  const decided = step.state === 'done' || step.state === 'stopped';
  const date = decided ? step.decidedAt : step.state === 'reviewing' ? step.acceptedAt
    : step.state === 'pending-accept' ? step.assignedAt : undefined;
  const named = decided ? step.decidedByName : step.state === 'reviewing' || step.state === 'pending-accept' ? step.assigneeName : undefined;
  const meta = decided ? step.decidedByName
    : step.state === 'unassigned' ? 'Chưa có người được giao'
    : step.state === 'reviewing' || step.state === 'pending-accept' ? step.assigneeName
    : step.state === 'skipped' ? 'Không thực hiện' : 'Chưa đến lượt';
  return { meta: meta ?? undefined, role: named && step.assigneeRole ? roleName(step.assigneeRole) : undefined, time: date ? { value: date, label: formatDateTime(date) } : undefined };
}

/** Tuyến duyệt theo cấu hình của lượt (SYS-CTR-11 bước 5–7). */
export function StepTimeline({
  round,
  compact,
  showComments = true,
}: {
  round: ApprovalRound;
  compact?: boolean;
  showComments?: boolean;
}) {
  const steps = contractTimelineSteps(round);
  return <ApprovalTimeline compact={compact} steps={compact || !showComments ? steps.map(step => ({ ...step, comment: undefined })) : steps} />;
}

function contractTimelineSteps(round: ApprovalRound) {
  return round.steps.map(step => {
      const badge =
        step.state === 'stopped' && step.decision
          ? {
              label: DECISION_LABELS[step.decision],
              tone: step.decision === 'reject' ? ('danger' as const) : ('warning' as const),
            }
          : STEP_STATE_BADGE[step.state];
      const comment = step.comment && (step.state === 'done' || step.state === 'stopped')
        ? `“${step.comment}”${step.reviewedVersion ? ` · phiên bản ${step.reviewedVersion}` : ''}` : undefined;
      return { id: step.id ?? step.key, label: stepLabel(step, round.steps), state: step.state, badge, ...stepMeta(step), comment };
    });
}

/** Thông tin yêu cầu chỉnh sửa / từ chối / hủy hồ sơ hiển thị trên chi tiết (03 A3, 05.5). */
export function RecordNotice({ contract }: { contract: Contract }) {
  if (contract.status === 'revision-requested' && contract.revisionRequest) {
    const r = contract.revisionRequest;
    return (
      <NoticeCard
        icon="edit"
        tone="warning"
        title={`Yêu cầu chỉnh sửa từ ${r.stepLabel}`}
        meta={`${r.byName} · ${formatDateTime(r.at)}`}
        body={r.content}
      />
    );
  }
  if (contract.status === 'rejected' && contract.rejection) {
    const r = contract.rejection;
    return (
      <NoticeCard
        icon="x-circle"
        tone="danger"
        title={`Bị từ chối tại bước ${r.stepLabel}`}
        meta={`${r.byName} · ${formatDateTime(r.at)}`}
        body={r.reason}
      />
    );
  }
  if (contract.status === 'cancelled' && contract.cancellation) {
    const c = contract.cancellation;
    return (
      <NoticeCard
        icon="x-circle"
        tone="neutral"
        title="Thông tin hủy hồ sơ"
        meta={`${c.byName} · ${formatDateTime(c.at)}`}
        body={c.reason}
      />
    );
  }
  return null;
}

function NoticeCard({
  icon,
  tone,
  title,
  meta,
  body,
}: {
  icon: IconName;
  tone: 'warning' | 'danger' | 'neutral';
  title: string;
  meta: string;
  body: string;
}) {
  return (
    <section className={`contract-notice contract-notice--${tone}`}>
      <Icon name={icon} />
      <div>
        <h2>{title}</h2>
        <span>{meta}</span>
        <p>{body}</p>
      </div>
    </section>
  );
}

/** Trạng thái không xem được hồ sơ: không có quyền, không tồn tại hoặc lỗi tải (02.6, 02.7, 06.4–06.6, 11.12–11.14). */
export function ContractUnavailable({
  kind,
  code,
  onRetry,
  backTo,
  backLabel = 'Quay lại danh sách hợp đồng',
}: {
  kind: 'forbidden' | 'not-found' | 'error';
  code: string;
  onRetry?: () => void;
  backTo?: string;
  backLabel?: string;
}) {
  const content = {
    forbidden: {
      icon: 'lock' as IconName,
      title: 'Bạn không được phép xem hồ sơ này',
      body: `Hồ sơ ${code} nằm ngoài phạm vi được phân quyền. Hệ thống không hiển thị nội dung hợp đồng.`,
    },
    'not-found': {
      icon: 'file' as IconName,
      title: 'Không tìm thấy hồ sơ có thể truy cập',
      body: `Hồ sơ ${code} không tồn tại hoặc không còn khả dụng.`,
    },
    error: {
      icon: 'alert' as IconName,
      title: 'Không thể tải thông tin',
      body: 'Đã xảy ra lỗi khi truy xuất dữ liệu. Hệ thống không hiển thị thông tin chưa được xác thực.',
    },
  }[kind];
  return (
    <div className="contract-card contract-not-found">
      <span className="contract-not-found__icon">
        <Icon name={content.icon} size={28} />
      </span>
      <h1>{content.title}</h1>
      <p>{content.body}</p>
      <div className="contract-not-found__actions">
        {onRetry && <Button onClick={onRetry}>Tải lại</Button>}
        {backTo && <ButtonLink to={backTo} variant="secondary">
          {backLabel}
        </ButtonLink>}
      </div>
    </div>
  );
}
