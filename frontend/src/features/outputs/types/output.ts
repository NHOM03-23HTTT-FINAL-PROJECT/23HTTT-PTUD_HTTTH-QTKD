export type Choice = { id: string; label: string; unit?: string; requiresArea?: boolean };
export type OutputOptions = {
  contracts: { id: string; code: string; customerId: string; customer: string; signedAt?: string | null }[];
  services: Choice[];
  areas: Choice[];
};

export type AreaHandoverProgress = { contractId: string; serviceId: string; expected: number | null; handedOver: number };
export type AreaHandoverOptions = {
  contracts: OutputOptions['contracts'];
  services: (Choice & { contractIds: string[] })[];
  progress?: AreaHandoverProgress[];
};

export type OutputFilters = { customerId: string; contractId: string; serviceId: string; areaId: string; from: string; to: string; status: string; code: string };
export type OutputFilterOptions = OutputOptions & { customers: Choice[]; statuses: string[] };
export type OutputInputOptions = OutputOptions & {
  pairs: { serviceId: string; areaId: string | null }[];
  contractId: string | null; signedAt: string | null; locked: boolean; error: string | null;
};

export type OutputDraft = {
  serviceId: string;
  areaId: string | null;
  quantity: number;
  unit: string;
  performedAt: string;
};

export type Evidence = { id: string; name: string; size: number; uploadedAt: string };
export type AreaSource = OutputDraft & {
  id: string; revision: number; reference: string; contractId: string; contractCode: string;
  customer: string; billingPeriod: string; areaId: string; areaCode: string; areaName: string;
  service: string; confirmedBy: string; confirmedAt: string; evidenceName: string;
  outputId: string | null; outputVersion: number | null; receivedRevision: number | null; locked: boolean;
  expectedQuantity?: number | null; handedOverQuantity?: number | null;
};
export type AreaHandover = Omit<OutputDraft, 'areaId'> & {
  contractId: string; reference: string; areaCode: string; areaName: string;
  confirmed: boolean; revision?: number; reason?: string;
};
export type OutputAdjustment = {
  version: number; reason: string; changedBy: string; changedAt: string; attachmentId: string;
  previousQuantity: number; previousUnit: string; quantity: number; unit: string;
};

export type OutputLine = Omit<OutputDraft, 'unit' | 'performedAt'> & {
  id: string;
  code: string | null;
  periodId: string;
  contractId: string;
  lockedRevision: number | null;
  contractCode: string;
  customer: string;
  billingPeriod: string;
  periodStatus: string;
  inUnlockScope?: boolean;
  service: string;
  unit: string | null;
  performedAt: string | null;
  areaCode: string | null;
  areaName: string | null;
  sourceKind: string | null;
  sourceKey: string | null;
  areaSourceId: string | null;
  areaSourceRevision: number | null;
  status: string | null;
  recordedBy: string | null;
  recordedAt: string | null;
  version: number | null;
  files: Evidence[];
  adjustments: OutputAdjustment[];
};

export type OutputPeriod = {
  id: string;
  contractCode: string;
  customer: string;
  billingPeriod: string;
  revision: number;
  submittedRevision: number | null;
  submittedBy: string | null;
  submittedAt: string | null;
  status: string;
  returnReason: string | null;
  lockedAt: string | null;
  lockedBy: string | null;
  lockedRevision: number | null;
};

export type PreparedPeriod = OutputPeriod & {
  contractId: string;
  customerId: string;
  contractTotalPeriods?: number;
  canSubmit: boolean;
  blockerSummary: Record<string, number>;
};

export type PeriodPage<T = OutputPeriod> = {
  items: T[];
  total: number;
  totalContracts: number;
  page: number;
  pageSize: number;
  contracts: OutputOptions['contracts'];
  customers: Choice[];
};

export type PeriodDetail = {
  snapshotVersionId?: string | null;
  activeUnlockId?: string | null;
  blockerDetails?: import('./unlock').LockBlocker[];
  period: OutputPeriod;
  lines: OutputLine[];
  warnings: string[];
  blockers: string[];
  groups: { serviceId: string; areaId: string | null; service: string; areaName: string | null; unit: string; quantity: number; count: number }[];
};
