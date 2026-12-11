export type PaymentStatus =
  | 'Draft' | 'Calculated' | 'Reconciled' | 'Submitted' | 'Approved' | 'Signing' | 'Signed' | 'Issued' | 'Rejected' | 'Revision' | 'Cancelled';

export type PaymentContractOption = {
  contractId: string;
  contractCode: string;
  contractStatus: string;
  customerId: string;
  customerName: string;
  customerSuspended: boolean;
  periods: string[];
};

export type PaymentIssue = { code: string; message: string; items?: string[] | null };

export type PaymentPreviewLine = {
  volumeLineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number | null;
};

export type PaymentCheckResult = {
  canCreate: boolean;
  issues: PaymentIssue[];
  warnings: PaymentIssue[];
  preview: {
    volumeRevision: number;
    lockedBy: string | null;
    lockedAt: string | null;
    priceList: string | null;
    lines: PaymentPreviewLine[];
    sourceToken: string;
  } | null;
  existing: { code: string; status: PaymentStatus } | null;
};

export type PaymentLine = {
  lineId: string;
  volumeLineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  changed: boolean;
};

export type PaymentCheckItem = { code: string; message: string; passed: boolean };

export type PaymentStatementRef = {
  id: string;
  code: string;
  status: PaymentStatus;
  issuedAt: string | null;
};

export type PaymentReconciliationView = {
  volumeConfirmed: boolean;
  volumeConfirmedBy: string | null;
  volumeConfirmedAt: string | null;
  priceConfirmed: boolean;
  priceConfirmedAt: string | null;
  customerResult: 'Agreed' | 'Disagreed' | null;
  customerFeedback: string | null;
  sentToCustomerAt: string | null;
  completedAt: string | null;
  isValid: boolean;
};

export type PaymentPendingRequestView = {
  requestId: string;
  requestType: 'Revision' | 'Cancellation' | 'Withdrawal';
  reason: string;
  requestedBy: string;
  requestedAt: string;
};

export type PaymentStepState =
  | 'WaitingAssignment'
  | 'InProgress'
  | 'Approved'
  | 'RevisionRequested'
  | 'Rejected'
  | 'Skipped'
  | 'NotDue';

export type PaymentApprovalStepView = {
  id: string;
  order: number;
  name: string;
  state: PaymentStepState;
  assigneeId: string | null;
  assigneeName: string | null;
  assignedByName: string | null;
  assignedAt: string | null;
  decision: 'Approve' | 'RequestRevision' | 'Reject' | null;
  comment: string | null;
  revisionDetail: string | null;
  decidedAt: string | null;
};

export type PaymentApprovalRoundView = {
  id: string;
  no: number;
  recordVersion: number;
  result: 'Running' | 'Completed' | 'RevisionRequested' | 'Rejected' | 'Withdrawn';
  submittedById: string;
  submittedByName: string;
  submittedAt: string;
  submissionNote: string | null;
  endedAt: string | null;
  endReason: string | null;
  snapshot: Record<string, unknown> | null;
  steps: PaymentApprovalStepView[];
};

export type PaymentApprovalProgress = {
  canSubmit: boolean;
  canDecide: boolean;
  canApprove: boolean;
  currentRoundId: string | null;
  currentStepId: string | null;
  currentStepOrder: number | null;
  currentStepName: string | null;
  submitBlockers: PaymentIssue[];
  decisionWarnings: PaymentIssue[];
  rounds: PaymentApprovalRoundView[];
};

export type PaymentDeliveryView = {
  outboxId: string | null;
  state: 'Pending' | 'Blocked' | 'Sent' | 'Failed' | 'Cancelled';
  recipient: string;
  attempts: number;
  sentAt: string | null;
};

export type PaymentSignatureCheckView = {
  party: 'company' | 'customer';
  organization: string;
  signerName: string;
  signerEmail: string | null;
  signedAt: string | null;
  valid: boolean;
  detail: string;
};

export type PaymentIssuePreview = {
  version: number;
  canIssue: boolean;
  fileLoadError: boolean;
  sessionId: string | null;
  sessionStatus: string | null;
  signedFileId: string | null;
  signedFileName: string | null;
  signedFileSize: number | null;
  signedAt: string | null;
  approvedVersion: number | null;
  signedVersion: number | null;
  matchesApprovedVersion: boolean;
  signatures: PaymentSignatureCheckView[];
  blockers: PaymentIssue[];
  signedFileSha256?: string | null;
  hasValidEvidence?: boolean;
};

export type PaymentSubmitPreview = {
  version: number;
  nextRoundNo: number;
  isResubmit: boolean;
  lineCount: number;
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  canSubmit: boolean;
  accountingManagerName: string | null;
  boardManagerName: string | null;
  blockers: PaymentIssue[];
};

export type PaymentSubmitOutcome = {
  statement: PaymentDetail;
  roundId: string;
  roundNo: number;
  replayed: boolean;
};

export type PaymentApprovalInboxItem = {
  statementId: string;
  code: string;
  customerName: string;
  contractCode: string;
  billingPeriod: string;
  totalAmount: number;
  statementStatus: PaymentStatus;
  roundId: string;
  roundNo: number;
  stepId: string;
  stepOrder: number;
  stepName: string;
  stepState: string;
  decision: 'Approve' | 'RequestRevision' | 'Reject' | null;
  assignedAt: string | null;
  decidedAt: string | null;
  submittedByName: string;
  submittedAt: string;
};

export type PaymentApprovalInboxPage = {
  items: PaymentApprovalInboxItem[];
  pendingCount: number;
  processedCount: number;
};

export type PaymentDecisionPayload = {
  roundId: string;
  stepId: string;
  baseVersion: number;
  action: 'approve' | 'revision' | 'reject';
  comment: string;
  revisionDetail?: string | null;
};

export type PaymentDecisionOutcome = {
  statement: PaymentDetail;
  roundId: string;
  stepId: string;
  result: 'step1-approved' | 'approved' | 'revision' | 'rejected';
  replayed: boolean;
};

export type PaymentIssueOutcome = {
  statement: PaymentDetail;
  delivery: PaymentDeliveryView | null;
  replayed: boolean;
};

export type PaymentDetail = {
  id: string;
  code: string;
  status: PaymentStatus;
  contractCode: string;
  customerName: string;
  billingPeriod: string;
  createdBy: string;
  createdAt: string;
  source: {
    volumeRevision: number;
    lockedBy: string | null;
    lockedAt: string | null;
    priceList: string;
    priceListFrom: string;
    customerName: string;
    taxCode: string;
  };
  lines: PaymentLine[];
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  checks: PaymentCheckItem[];
  sourceChange: { message: string; newVolumeRevision: number | null; periodUnlocked: boolean } | null;
  warnings: PaymentIssue[];
  version?: number;
  createdById?: string;
  submissionNote?: string | null;
  isLocked?: boolean;
  issuedAt?: string | null;
  issuedBy?: string | null;
  originalStatement?: PaymentStatementRef | null;
  adjustedByStatements?: PaymentStatementRef[] | null;
  reconciliation?: PaymentReconciliationView | null;
  pendingChangeRequest?: PaymentPendingRequestView | null;
  approval?: PaymentApprovalProgress | null;
  issueCheck?: PaymentIssuePreview | null;
  issueDelivery?: PaymentDeliveryView | null;
};

export type PaymentTab = 'all' | 'processing' | 'approval' | 'issued';

export type PaymentListRow = {
  id: string;
  code: string;
  customerName: string;
  contractCode: string;
  billingPeriod: string;
  totalAmount: number;
  volumeRevision: number;
  latestVolumeRevision: number | null;
  status: PaymentStatus;
  updatedAt: string;
};

export type PaymentPage = {
  items: PaymentListRow[];
  total: number;
  page: number;
  pageSize: number;
  counts: { all: number; processing: number; approval: number; issued: number };
};
