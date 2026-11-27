import { apiRequest } from '@/lib/http/client';
import type { Customer } from '../types/customer';

export type PersonFields = { name: string; title: string; role: string; email: string; phone: string };
export type ContactPerson = PersonFields & { id: string; isPrimary: boolean };
export type DirectoryResult = { customer: Customer; contacts: ContactPerson[]; unchanged?: boolean };
export type EditContext = DirectoryResult & { canUpdate: boolean; canChangeTax: boolean };
export type DirectoryOperation = 'tax' | 'add-person' | 'edit-person' | 'remove-person' | 'primary';
export type DirectorySubmission = { operation: DirectoryOperation; path: string; method: string; body: object; key: string };
const base = (code: string) => '/customers/' + encodeURIComponent(code);
export const currentContacts = (code: string) => apiRequest<ContactPerson[]>(base(code) + '/contacts');
export const editContext = (code: string, action?: 'tax' | 'contacts') =>
  apiRequest<EditContext>(base(code) + '/edit-context' + (action ? '?' + (action === 'tax' ? 'taxOnly' : 'contactsOnly') + '=true' : ''));
export const submitDirectory = (code: string, action: DirectorySubmission) =>
  apiRequest<DirectoryResult>(base(code) + action.path, { method: action.method,
    headers: { 'Idempotency-Key': action.key }, body: JSON.stringify(action.body) });
export const directoryReceipt = (code: string, action: DirectorySubmission) =>
  apiRequest<{ result: DirectoryResult | null }>(base(code) + '/receipts/' + action.operation, { headers: { 'Idempotency-Key': action.key } });
