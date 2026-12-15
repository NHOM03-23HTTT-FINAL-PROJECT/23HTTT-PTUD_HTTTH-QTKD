export type SigningStatus = 'PendingSend' | 'Signing' | 'Succeeded' | 'Failed' | 'Cancelled' | 'Declined';
export type SigningDelivery = { party: 'customer' | 'company'; state: 'Pending' | 'Blocked' | 'Sent' | 'Failed' | 'Cancelled'; attempts: number; sentAt: string | null };
export type SigningSummary = {
  id: string; status: SigningStatus; companySignerId: string; companySignerName: string; customerSignerName: string;
  customerSignerEmail: string; sentAt: string; customerSignedAt: string | null; companySignedAt: string | null;
  resultAt: string | null; expiresAt: string; reason: string | null; signedFileId: string | null; deliveries: SigningDelivery[];
  requestedByName?: string | null;
};
export type SigningProgress = {
  title: string;
  status: string;
  mayViewDocument: boolean;
  sessions: SigningSummary[];
  attachments?: { id: string; name: string }[];
  parentCode?: string | null;
};
export type SigningCompany = { name: string; taxCode: string; address: string; email: string };
export type SigningFormOptions = {
  code: string; title: string; status: string; version: number; snapshot: string;
  customerSigner: { name: string; title: string; email: string };
  companySigners: { id: string; name: string; email: string }[]; companyIdentity: SigningCompany;
  defaultCompanySignerId?: string | null;
};
export type StartSigningRequest = { baseVersion: number; companySignerId: string; customerSignerName: string; customerSignerTitle: string; customerSignerEmail: string };
export type SigningInboxItem = {
  sessionId: string; code: string; title: string; documentType: 'contract' | 'appendix' | 'exit' | 'payment'; status: string; sessionStatus: SigningStatus; paymentId?: string | null;
  customerName: string; requestedByName: string; sentAt: string; expiresAt: string; customerSignedAt: string | null; canSign: boolean;
};
export type SigningInboxPage = { items: SigningInboxItem[]; total: number; page: number; size: number };
export type SigningInboxQuery = { page?: number; size?: number; keyword?: string; ready?: boolean };
