export type WorkRecordType = 'Contract' | 'Appendix' | 'PriceList' | 'CancelRequest' | 'WithdrawalRequest' | 'Area' | 'VolumePeriod';
export type WorkTone = 'neutral' | 'info' | 'accent' | 'success' | 'warning' | 'danger';

export type WorkTaskAction =
  | 'edit' | 'submit' | 'view' | 'sign' | 'extend' | 'accept' | 'review' | 'price-approve' | 'cancel-review' | 'confirm-withdraw'
  | 'area-update' | 'volume-handle' | 'volume-complete' | 'volume-summarize' | 'assign' | 'volume-lock' | 'review-area'
  | 'price-send' | 'price-submit' | 'price-official' | 'price-next' | 'price-create' | 'price-edit' | 'price-cancel';

export type WorkTask = {
  recordType: WorkRecordType;
  recordLabel: string;
  code: string;
  title: string;
  subject: string;
  kind: string;
  statusLabel: string;
  statusTone: WorkTone;
  statusNote: string | null;
  task: string;
  primaryAction: WorkTaskAction | null;
  secondaryAction: WorkTaskAction | null;
  since: string;
  waitDays: number;
  dueInDays: number | null;
  priority: 1 | 2 | 3 | 4 | 5;
  assignment: string | null;
  ref: string | null;
};

export type WorkWaiting = {
  recordType: WorkRecordType;
  recordLabel: string;
  code: string;
  title: string;
  subject: string;
  kind: string;
  statusLabel: string;
  statusTone: WorkTone;
  step: string | null;
  person: string | null;
  unassigned: boolean;
  since: string;
  waitDays: number;
  canWithdraw: boolean;
  ref: string | null;
};
