import type { Evidence, OutputLine } from './output';

export type LockedVersion = { id: string; revision: number; lockedAt: string; lockedBy: string; isRelock?: boolean; relockRequestCode?: string };
export type PaymentReference = { id: string; versionId: string | null; revision: number | null; status: string; lineIds: string[] };
export type HistoryPayment = { payment: PaymentReference; currentRevision: number };
export type PaymentImpact = { token: string; payments: PaymentReference[]; hasUnknownVersion: boolean };
export type UnlockFields = { discrepancy: string; reason: string; basis: string; scope: string; impact: string };
export type UnlockForm = UnlockFields & { baseVersionId: string; lineIds: string[]; fileNames: string[]; impactToken?: string };
export type UnlockSummary = {
  id: string; periodId: string; code: string; contract: string; period: string; status: string;
  baseVersionId: string; resultVersionId: string | null; submittedBy: string; submittedAt: string;
  decidedBy: string | null; decidedAt: string | null; decisionNote: string | null; openedBy: string | null; openedAt: string | null;
  queue?: { customer: string; scope: string; lineCount: number; payments: Pick<PaymentReference, 'id' | 'status'>[] } | null;
};
export type UnlockPreview = { baseVersion: LockedVersion; lines: OutputLine[] };
export type UnlockDetail = UnlockPreview & UnlockFields & { request: UnlockSummary; payments: PaymentReference[]; evidence: Evidence[] };
export type LockBlocker = { lineId: string; reason: string };
export type RelockPreview = { revision: number; before: OutputLine[]; after: OutputLine[]; blockers: LockBlocker[] };
export type HistoryIndex = { status: string; latestVersionId: string | null; versions: LockedVersion[] };
export type VersionDetail = {
  version: LockedVersion | null; lines: OutputLine[]; payments: PaymentReference[]; paymentsRestricted: boolean; requests: UnlockSummary[];
  changes: { lineId: string; version: number; before: Record<string, unknown> | null; after: Record<string, unknown>;
    reason: string | null; changedBy: string; changedAt: string; attachmentId: string; unlockId: string | null }[];
};
export type ReconciliationHold = { id: string; reason: string; reportedBy: string; openedAt: string; openedVersion: number };
