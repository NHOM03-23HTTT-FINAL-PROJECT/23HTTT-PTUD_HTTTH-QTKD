import type { SigningKind } from '@/constants/routes';
import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import type {
  ApprovalAction,
  ApprovalDecision,
  ApprovalRound,
  ApprovalRoundResult,
  ApprovalStep,
  ApprovalStepKey,
  ApprovalStepState,
  Contract,
  ContractStatus,
  ContractStatusFilter,
  RenewalStatus,
} from '../types/contract';

export const SIGNING_NOUN: Record<SigningKind, string> = { contract: 'hợp đồng', appendix: 'phụ lục', exit: 'văn bản hủy ngang/chấm dứt' };

export const CONTRACT_STATUS_BADGE: Record<ContractStatus, { label: string; tone: BadgeTone }> = {
  draft: { label: 'Nháp', tone: 'neutral' },
  submitted: { label: 'Đã trình', tone: 'info' },
  'under-review': { label: 'Đang rà soát', tone: 'accent' },
  'revision-requested': { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  rejected: { label: 'Bị từ chối', tone: 'danger' },
  approved: { label: 'Đã duyệt', tone: 'success' },
  signing: { label: 'Đang ký', tone: 'info' },
  signed: { label: 'Đã ký', tone: 'info' },
  active: { label: 'Có hiệu lực', tone: 'success' },
  expired: { label: 'Hết hiệu lực', tone: 'neutral' },
  cancelled: { label: 'Đã hủy', tone: 'neutral' },
  terminated: { label: 'Đã chấm dứt', tone: 'neutral' },
};

export const CONTRACT_STATUS_OPTIONS: { value: ContractStatusFilter; label: string }[] = [
  { value: 'needs-action', label: 'Cần tôi xử lý' },
  { value: 'in-progress', label: 'Đang duyệt' },
  { value: 'later-step', label: 'Đang ở Pháp chế / Ban Giám đốc' },
  { value: 'expiring', label: 'Sắp hết hạn (30 ngày)' },
  ...(Object.keys(CONTRACT_STATUS_BADGE) as ContractStatus[]).map((value) => ({
    value,
    label: CONTRACT_STATUS_BADGE[value].label,
  })),
];

export function contractStatusFilterLabel(value: ContractStatusFilter): string {
  if (value === 'needs-action') return 'Cần tôi xử lý';
  if (value === 'later-step') return 'Đang ở Pháp chế / Ban Giám đốc';
  if (value === 'expiring') return 'Sắp hết hạn (30 ngày)';
  return value === 'in-progress' ? 'Đang duyệt' : CONTRACT_STATUS_BADGE[value].label;
}

export const RENEWAL_BADGE: Record<RenewalStatus, { label: string; tone: BadgeTone }> = {
  none: { label: 'Chưa có đề xuất', tone: 'neutral' },
  proposing: { label: 'Đang đề xuất', tone: 'info' },
  approved: { label: 'Được chấp thuận, chưa có phụ lục gia hạn', tone: 'warning' },
  'appendix-in-progress': { label: 'Đang lập phụ lục gia hạn', tone: 'info' },
  renewed: { label: 'Đã gia hạn', tone: 'success' },
  'not-renewed': { label: 'Không gia hạn', tone: 'danger' },
};

export const RENEWAL_FILTER_OPTIONS: { value: RenewalStatus; label: string }[] = [
  { value: 'none', label: 'Chưa có phụ lục gia hạn' },
  { value: 'appendix-in-progress', label: RENEWAL_BADGE['appendix-in-progress'].label },
  { value: 'renewed', label: RENEWAL_BADGE.renewed.label },
  { value: 'not-renewed', label: RENEWAL_BADGE['not-renewed'].label },
];

export const STEP_LABELS: Record<ApprovalStepKey, string> = {
  sales: 'Trưởng phòng Kinh doanh',
  legal: 'Pháp chế',
  board: 'Ban Giám đốc',
};

export const STEP_ORDER: ApprovalStepKey[] = ['sales', 'legal', 'board'];

export const STEP_STATE_BADGE: Record<ApprovalStepState, { label: string; tone: BadgeTone }> = {
  waiting: { label: 'Chưa đến lượt', tone: 'neutral' },
  'pending-accept': { label: 'Chờ tiếp nhận', tone: 'info' },
  reviewing: { label: 'Đang xử lý', tone: 'accent' },
  unassigned: { label: 'Đang chờ phân công', tone: 'warning' },
  done: { label: 'Đã hoàn thành', tone: 'success' },
  stopped: { label: 'Đã dừng lượt', tone: 'danger' },
  skipped: { label: 'Không thực hiện', tone: 'neutral' },
};

export const ROUND_RESULT_BADGE: Record<ApprovalRoundResult, { label: string; tone: BadgeTone }> = {
  'in-progress': { label: 'Đang xử lý', tone: 'accent' },
  completed: { label: 'Hoàn tất', tone: 'success' },
  revision: { label: 'Yêu cầu chỉnh sửa', tone: 'warning' },
  rejected: { label: 'Bị từ chối', tone: 'danger' },
  withdrawn: { label: 'Đã rút', tone: 'neutral' },
};

export function approvalRoundBadge(round: Pick<ApprovalRound, 'result' | 'endReason'>) {
  return round.result === 'withdrawn' && round.endReason === 'DocumentCancelled'
    ? { label: 'Dừng do hồ sơ bị hủy', tone: 'neutral' as const }
    : ROUND_RESULT_BADGE[round.result];
}

export const DECISION_LABELS: Record<ApprovalDecision, string> = {
  approve: 'Chấp thuận',
  revision: 'Yêu cầu chỉnh sửa',
  reject: 'Từ chối',
};

export const ACTION_LABELS: Record<ApprovalAction, string> = {
  submit: 'Trình duyệt',
  accept: 'Tiếp nhận rà soát',
  approve: 'Chấp thuận',
  'handoff-legal': 'Gửi hồ sơ sang Pháp chế',
  'handoff-board': 'Trình Ban Giám đốc',
  assign: 'Phân công người được giao',
  'request-revision': 'Yêu cầu chỉnh sửa',
  reject: 'Từ chối',
  withdraw: 'Rút hồ sơ',
  coordinate: 'Yêu cầu phối hợp phòng ban',
  'coordination-reply': 'Ghi nhận phản hồi phối hợp',
};

export const EDITABLE_STATUSES: ContractStatus[] = ['draft', 'revision-requested'];

export function latestRound(contract: Pick<Contract, 'rounds'>): ApprovalRound | undefined {
  return contract.rounds[contract.rounds.length - 1];
}

export function activeStep(round?: ApprovalRound): ApprovalStep | undefined {
  if (!round || round.result !== 'in-progress') return undefined;
  return round.steps.find(
    (step) => step.state === 'pending-accept' || step.state === 'reviewing' || step.state === 'unassigned',
  );
}

/** Nhãn ngắn hiển thị cạnh trạng thái trong danh sách, ví dụ "Pháp chế". */
export function stepLabelOf(contract: Contract): string | undefined {
  return activeStep(latestRound(contract))?.label;
}

export function contractAreaCodes(contract: Pick<Contract, 'services'>): string[] {
  return [...new Set(contract.services.map((item) => item.areaCode).filter(Boolean))];
}
