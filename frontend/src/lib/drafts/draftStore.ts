import type { DraftStore } from '@/hooks/useFormDraft';
import { apiRequest } from '@/lib/http/client';

type StoredDraft<T> = { version: number; savedAt: string; baseVersion: number | null; stale: boolean; values: T };

export const draftKeys = {
  newContract: 'contract-new',
  editContract: (code: string) => `contract-edit:${code}`,
  newAppendix: (parentCode: string) => `appendix-new:${parentCode}`,
  editAppendix: (code: string) => `appendix-edit:${code}`,
  newArea: 'area-new',
  editArea: (code: string) => `area-edit:${code}`,
  newCustomer: 'customer-new',
  editCustomer: (code: string, form: string) => `customer-edit:${code}/${form}`,
  newPriceList: 'price-list-new',
  editPriceList: (code: string) => `price-list-edit:${code}`,
  revisePriceList: (code: string) => `price-revision:${code}`,
  newOutput: 'output-new',
  editOutput: (lineId: string) => `output-edit:${lineId}`,
  unlockOutput: (periodId: string) => `output-unlock:${periodId}`,
};

/** Bản nháp tự lưu của một biểu mẫu trên máy chủ; baseVersion: phiên bản hiện tại của hồ sơ đang sửa. */
export function draftStore<T>(formKey: string, baseVersion?: () => number): DraftStore<T> {
  const path = `/drafts/${encodeURIComponent(formKey)}`;
  let version: number | null = null;
  return {
    formKey,
    baseVersion,
    load: async () => {
      const { draft } = await apiRequest<{ draft: StoredDraft<T> | null }>(path);
      version = draft?.version ?? null;
      return draft && { values: draft.values, savedAt: draft.savedAt, stale: draft.stale };
    },
    save: async (values, { keepalive, force }) => {
      const result = await apiRequest<{ version: number }>(path, {
        method: 'PUT', keepalive, body: JSON.stringify({ version, force, baseVersion: baseVersion?.() ?? null, values }),
      });
      version = result.version;
    },
    discard: async () => {
      version = null;
      await apiRequest<void>(path, { method: 'DELETE' });
    },
  };
}
