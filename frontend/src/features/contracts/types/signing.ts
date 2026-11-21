export type SigningStatus = 'PendingSend' | 'Signing' | 'Succeeded' | 'Failed' | 'Cancelled';
export type SigningDelivery = { party: 'customer' | 'company'; state: 'Pending' | 'Blocked' | 'Sent' | 'Failed' | 'Cancelled'; attempts: number; sentAt: string | null };
export type SigningSummary = {
  id: string; status: SigningStatus; companySignerId: string; companySignerName: string; customerSignerName: string;
  customerSignerEmail: string; sentAt: string; customerSignedAt: string | null; companySignedAt: string | null;
  resultAt: string | null; expiresAt: string; reason: string | null; signedFileId: string | null; deliveries: SigningDelivery[];
};
export type SigningCompany = { name: string; taxCode: string; address: string; email: string };
export type SigningFormOptions = {
  code: string; title: string; status: string; version: number; snapshot: string;
  customerSigner: { name: string; title: string; email: string };
  companySigners: { id: string; name: string; email: string }[]; companyIdentity: SigningCompany;
};
export type StartSigningRequest = { baseVersion: number; companySignerId: string; customerSignerName: string; customerSignerTitle: string; customerSignerEmail: string };
