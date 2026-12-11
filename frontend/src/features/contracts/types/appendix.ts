import type { ApprovalRound } from './contract';
export type DocumentStatus = 'draft' | 'submitted' | 'under-review' | 'revision-requested' | 'rejected' | 'approved' | 'signing' | 'signed' | 'active' | 'expired' | 'cancelled';
export type AdjustmentType = 'extension' | 'services' | 'terms' | 'other';
export type AppendixServiceChange = { serviceCode: string; areaCode: string | null; operation: 'add' | 'remove'; serviceName?: string; areaName?: string };
export type AppendixDraft = {
  title: string; adjustmentTypes: AdjustmentType[]; effectiveFrom: string; applicableUntil: string | null; reason: string;
  extensionBaseEndDate: string | null; newContractEndDate: string | null; serviceChanges: AppendixServiceChange[];
  termsBefore: string | null; termsAfter: string | null; otherName: string | null; otherBefore: string | null; otherAfter: string | null;
};
export type AppendixParent = { id: string; code: string; title: string; customerName: string; contractType: string; status: string; effectiveFrom: string; effectiveTo: string; version: number };
export type AppendixAttachment = { id: string; name: string; size: number };
export type AppendixListItem = {
  id: string; code: string; title: string; documentType: 'appendix'; customerCode: string; customerName: string;
  parentCode: string; status: DocumentStatus; ownerId: string; ownerName: string; effectiveFrom: string;
  applicableUntil: string | null; endDate: string; adjustmentTypes: AdjustmentType[]; version: number; updatedAt: string;
};
export type AppendixDetail = Omit<AppendixListItem, 'endDate' | 'parentCode'> & {
  parent: AppendixParent; createdBy: string; creatorName: string; createdAt: string; resolvedApplicableUntil: string;
  originalEndDate: string | null; newContractEndDate: string | null; reason: string; serviceChanges: AppendixServiceChange[];
  termsBefore: string | null; termsAfter: string | null; otherName: string | null; otherBefore: string | null; otherAfter: string | null;
  attachments: AppendixAttachment[];
  rounds: ApprovalRound[];
  approvalProgress: { no: number; result: string; submittedAt: string; endedAt: string | null; currentStep: { label: string; assigneeName: string | null; assignedAt: string | null } | null }[] | null;
  revisionRequest: { stepLabel: string; byName: string; at: string | null; reason: string | null } | null;
  cancellation: { byName: string | null; at: string; reason: string | null } | null;
  availableActions: { edit: boolean; cancel: boolean; sendSigning: boolean; submit?: boolean; resubmitWithdrawn?: boolean };
};
export type AppendixFormOptions = {
  parent: AppendixParent; currentEffectiveEndDate: string; adjustmentTypes: { code: AdjustmentType; name: string }[];
  services: { serviceCode: string; serviceName: string; requiresArea: boolean; unit: string }[];
  serviceAreas: { serviceCode: string; areaCode: string; areaName: string }[];
  relatedAppendices: AppendixListItem[];
  serviceReservations: { code: string; status: string; effectiveFrom: string; applicableUntil: string | null; serviceChanges: AppendixServiceChange[] }[];
  extensionReservations: { code: string; originalEndDate: string; newContractEndDate: string; status: string }[];
};
export type AppendixQuery = { page?: number; size?: number; keyword?: string; status?: string; parentCode?: string; customerCode?: string; ownerId?: string; effectiveFrom?: string; effectiveTo?: string; areaCode?: string };
export type AppendixPage = { total: number; page: number; size: number; items: AppendixListItem[] };
export type AppendixWriteResult = { appendix: AppendixDetail; replayed: boolean };
export type DocumentListItem = {
  id: string; code: string; title: string; documentType: 'contract' | 'appendix'; parentCode: string | null;
  contractType: string; customerCode: string; customerName: string; effectiveFrom: string; effectiveTo: string;
  status: DocumentStatus; ownerId: string; ownerName: string; updatedAt: string; areaCodes: string[];
};
export type DocumentListQuery = Omit<AppendixQuery, 'parentCode'> & { documentType?: 'all' | 'contract' | 'appendix'; contractType?: string };
export type DocumentPage = { total: number; page: number; size: number; scope: string; items: DocumentListItem[] };
export type EffectiveContract = {
  id: string; code: string; version: number; status: string; originalEnd: string; effectiveEnd: string; isEffective: boolean; originalContent: string;
  services: { serviceCode: string; serviceName: string; unit: string; areaCode: string | null; areaName: string | null }[];
  applicableAppendices: { id: string; code: string; status: string; from: string; until: string | null; termsBefore: string | null; termsAfter: string | null; otherName: string | null; otherBefore: string | null; otherAfter: string | null }[];
};
