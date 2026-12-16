import type { SigningSummary } from '../types/signing';

/** True for the owner or company signer while the customer still has to sign and its invitation email has been tried. */
export function canResendCustomerInvitation(session: SigningSummary, documentStatus: string, actorId: string, isOwner: boolean, now = Date.now()) {
  const mail = session.deliveries.find(delivery => delivery.party === 'customer')?.state;
  return (isOwner || session.companySignerId === actorId) && documentStatus === 'signing' && ['PendingSend', 'Signing'].includes(session.status) && Date.parse(session.expiresAt) > now
    && !!session.companySignedAt && !session.customerSignedAt && (mail === 'Sent' || mail === 'Failed');
}
