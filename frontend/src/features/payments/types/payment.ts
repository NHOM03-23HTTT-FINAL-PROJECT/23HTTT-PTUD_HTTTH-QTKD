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
  taxRate: number;
  taxAmount: number;
  changed: boolean;
};

export type PaymentCheckItem = { code: string; message: string; passed: boolean };

export type PaymentStatementRef = {
  id: string;
  code: string;
  status: PaymentStatus;
  issuedAt: string | null;
};

export type PaymentApprovalReconciliationSummary = {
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
  department?: 'KTOAN' | 'BGD' | null;
  requiresSignature?: boolean;
  stepType?: string | null;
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
  canAssign: boolean;
  currentRoundId: string | null;
  currentStepId: string | null;
  currentStepOrder: number | null;
  currentStepName: string | null;
  currentStepDepartment?: 'KTOAN' | 'BGD' | null;
  currentStepRequiresSignature?: boolean;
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

export type PaymentSubmitRouteStep = {
  order: number;
  name: string;
  department: 'KTOAN' | 'BGD';
  mode: 'AssignByManager' | 'DirectByValue';
  targetRoleLabel: string;
  recipientName: string | null;
  ready: boolean;
  requiresSignature?: boolean;
  stepType?: string | null;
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
  routeKey?: string;
  routeType?: 'one-step' | 'two-step' | 'three-step';
  contractValue?: number;
  targetBoardRole?: 'BoardChair' | 'BoardMember' | null;
  targetBoardName?: string | null;
  steps?: PaymentSubmitRouteStep[] | null;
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
  stepDepartment?: 'KTOAN' | 'BGD' | null;
  requiresSignature?: boolean;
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
  signatureCanvas?: string;
};

export type PaymentDecisionOutcome = {
  statement: PaymentDetail;
  roundId: string;
  stepId: string;
  result: 'step-approved' | 'step1-approved' | 'approved' | 'revision' | 'rejected';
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
  approvalReconciliation?: PaymentApprovalReconciliationSummary | null;
  pendingChangeRequest?: PaymentPendingRequestView | null;
  approval?: PaymentApprovalProgress | null;
  issueCheck?: PaymentIssuePreview | null;
  issueDelivery?: PaymentDeliveryView | null;
  reconciliation: {
    volume: PaymentVolumeResult | null;
    priceConfirmedAt: string | null;
    priceMismatch: boolean;
    sentToCustomerAt: string | null;
    customerResult: PaymentCustomerResult | null;
  };
  canSendVolume: boolean;
  canReconcile: boolean;
  canEdit: boolean;
};

export type PaymentEditLine = {
  volumeLineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  oldQuantity: number | null;
  newQuantity: number | null;
  oldUnitPrice: number | null;
  newUnitPrice: number | null;
  oldAmount: number | null;
  newAmount: number | null;
  oldTaxRate: number | null;
  newTaxRate: number | null;
  oldTaxAmount: number | null;
  newTaxAmount: number | null;
  changed: boolean;
};

export type PaymentEditView = {
  code: string;
  status: PaymentStatus;
  contractCode: string;
  customerName: string;
  billingPeriod: string;
  reasons: string[];
  volumeRevision: number;
  newVolumeRevision: number | null;
  priceList: string;
  newPriceList: string | null;
  lines: PaymentEditLine[];
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  newSubtotal: number | null;
  newTaxAmount: number | null;
  newTotalAmount: number | null;
  hasChanges: boolean;
  noAmountChange: boolean;
  blocker: string | null;
  token: string;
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

/** Stale: kỳ sản lượng được khóa lại sau khi gửi yêu cầu. */
export type PaymentVolumeStatus = 'Pending' | 'Confirmed' | 'Discrepancy' | 'Stale';

export type PaymentVolumeResult = {
  status: PaymentVolumeStatus;
  requestedBy: string | null;
  requestedAt: string | null;
  actorName: string | null;
  actedAt: string | null;
  revision: number;
  note: string | null;
  discrepancyLineIds: string[];
};

export type PaymentVolumeLine = {
  lineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  chargedQuantity: number;
  lockedQuantity: number | null;
  operationalQuantity: number;
  document: string | null;
  difference: number;
};

export type PaymentVolumeReview = {
  code: string;
  statementStatus: PaymentStatus;
  contractCode: string;
  customerName: string;
  billingPeriod: string;
  volumeRevision: number;
  result: PaymentVolumeResult;
  lines: PaymentVolumeLine[];
  blocker: string | null;
  canAct: boolean;
};

export type PaymentVolumeTab = 'pending' | 'done';

export type PaymentVolumeRow = {
  code: string;
  customerName: string;
  contractCode: string;
  billingPeriod: string;
  requestedBy: string | null;
  requestedAt: string | null;
  status: PaymentVolumeStatus;
  revision: number;
  actorName: string | null;
  actedAt: string | null;
};

export type PaymentVolumePage = { items: PaymentVolumeRow[]; total: number; page: number; pageSize: number; pending: number; done: number };

export type PaymentCustomerResult = 'Agreed' | 'Disagreed';
export type PaymentSendChannel = 'Email' | 'ExportFile';

export type PaymentCustomerHistory = {
  id: string;
  round: number;
  kind: 'Send' | PaymentCustomerResult;
  channel: PaymentSendChannel | null;
  at: string;
  by: string;
  recipient: string | null;
  detail: string | null;
  outdated: boolean;
  documentName: string | null;
};

export type PaymentSendInput = {
  channel: PaymentSendChannel;
  name: string;
  email?: string;
  handoverDate?: string;
  handoverToken?: string;
  contentStamp?: number;
};

export type PaymentResponseInput = { result: PaymentCustomerResult; responseDate: string; feedback: string; file: File | null };

export type PaymentPriceLine = {
  lineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number;
  listPrice: number | null;
  matched: boolean;
};

export type PaymentReconcileView = {
  code: string;
  status: PaymentStatus;
  contractCode: string;
  customerName: string;
  billingPeriod: string;
  priceList: string;
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  volume: PaymentVolumeResult | null;
  price: { status: 'Unchecked' | 'Matched' | 'Mismatched'; actorName: string | null; at: string | null; note: string | null };
  lines: PaymentPriceLine[];
  customer: {
    sentAt: string | null;
    contactName: string | null;
    email: string | null;
    result: PaymentCustomerResult | null;
    feedback: string | null;
    recordedBy: string | null;
    recordedAt: string | null;
    channel: PaymentSendChannel | null;
  };
  contacts: { name: string; email: string; primary: boolean }[];
  missing: string[];
  blocker: string | null;
  note: string | null;
  reconciledBy: string | null;
  reconciledAt: string | null;
  history: PaymentCustomerHistory[];
  contentStamp: number | null;
};

export type PaymentRevisionSource = 'Review' | 'SourceChange' | 'SignedCheck' | 'CustomerFeedback';

export type PaymentRevisionLine = {
  volumeLineId: string; serviceName: string; areaCode: string | null; unit: string; quantity: number; unitPrice: number; amount: number;
  newQuantity: number | null; newAmount: number | null; changed: boolean;
};

export type PaymentRevisionItem = {
  id: string; source: PaymentRevisionSource; statementStatus: PaymentStatus | null; lineIds: string[]; description: string; reason: string;
  status: 'Pending' | 'Approved' | 'Rejected' | 'Withdrawn'; requestedBy: string; requestedAt: string; decidedBy: string | null;
  comment: string | null; decidedAt: string | null; withdrawnReason: string | null; withdrawnAt: string | null; fileName: string | null;
  canWithdraw: boolean;
};

export type PaymentRevisionView = {
  code: string; status: PaymentStatus; contractCode: string; customerName: string; billingPeriod: string; totalAmount: number;
  step: { stepName: string; assignee: string | null } | null;
  signing: { status: 'Signing' | 'PendingSend'; sentAt: string; customerSignerName: string } | null;
  signed: boolean;
  sourceChange: PaymentDetail['sourceChange'];
  lines: PaymentRevisionLine[];
  requests: PaymentRevisionItem[];
  canRequest: boolean;
  blocker: string | null;
  blockerKind: 'Editable' | 'Closed' | 'Pending' | 'Adjustment' | 'Adjust' | null;
  adjustmentCode: string | null;
  canAdjust: boolean;
  adjustments: PaymentAdjustment[];
};

export type PaymentAdjustment = { code: string; status: PaymentStatus; totalAmount: number; volumeRevision: number; createdAt: string };

export type PaymentRevisionForm = {
  source: PaymentRevisionSource; lineIds: string[]; description: string; reason: string; file: File | null;
};

export type PendingPaymentRevision = {
  requestId: string; code: string; contractCode: string; customerName: string; billingPeriod: string; status: PaymentStatus; totalAmount: number;
  source: PaymentRevisionSource; reason: string; requestedBy: string; requestedAt: string;
};
