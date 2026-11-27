import { apiRequest } from '@/lib/http/client';
import type { CustomerDraft } from '../types/customer';

export type SavedCustomerDraft = { code: string; version: number };
export type CustomerDraftView = SavedCustomerDraft & { savedAt: string | null; draft: CustomerDraft };
/** Nháp của một biểu mẫu sửa: phiên bản hồ sơ lúc bắt đầu sửa và các giá trị đang nhập. */
export type EditDraft<T> = { baseVersion: number; savedAt: string; values: T };

const base = (code: string) => `/customers/${encodeURIComponent(code)}`;

export const customerDraftApi = {
  current: async () => (await apiRequest<{ draft: CustomerDraftView | null }>('/customers/draft')).draft,
  save: (input: { code: string | null; baseVersion: number | null; draft: CustomerDraft }, keepalive = false) =>
    apiRequest<SavedCustomerDraft>('/customers/draft', { method: 'PUT', keepalive, body: JSON.stringify(input) }),
  discard: (code: string) => apiRequest<void>(`/customers/draft/${encodeURIComponent(code)}`, { method: 'DELETE' }),

  editDrafts: (code: string) => apiRequest<Record<string, EditDraft<unknown>>>(base(code) + '/edit-drafts'),
  saveEdit: (code: string, form: string, baseVersion: number, values: object, keepalive = false) =>
    apiRequest<void>(`${base(code)}/edit-drafts/${encodeURIComponent(form)}`,
      { method: 'PUT', keepalive, body: JSON.stringify({ baseVersion, values }) }),
  discardEdit: (code: string, form: string) =>
    apiRequest<void>(`${base(code)}/edit-drafts/${encodeURIComponent(form)}`, { method: 'DELETE' }),
};
