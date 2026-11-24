import { useCallback, useEffect, useRef, useState } from 'react';
import { useAutosave } from '@/hooks/useAutosave';
import { customerDraftApi, type SavedCustomerDraft } from '../api/customerDraftApi';
import type { CustomerDraft } from '../types/customer';
import { EMPTY_CUSTOMER_DRAFT } from '../utils/customerValidation';

/** Bản nháp của biểu mẫu tạo khách hàng: là chính hồ sơ ở trạng thái Nháp trên máy chủ. */
export function useCustomerCreateDraft(values: CustomerDraft, dirty: boolean, submitting: boolean, replace: (draft: CustomerDraft) => void) {
  const saved = useRef<SavedCustomerDraft | null>(null);
  const [loaded, setLoaded] = useState(false);
  const [restoredAt, setRestoredAt] = useState<Date | null>(null);
  const autosave = useAutosave({
    value: values,
    enabled: loaded && dirty && !submitting,
    save: async (draft, keepalive) => {
      saved.current = await customerDraftApi.save(
        { code: saved.current?.code ?? null, baseVersion: saved.current?.version ?? null, draft }, keepalive);
    },
  });
  const { markRestored, reset, resume, flush } = autosave;

  const restore = useCallback(async () => {
    const draft = await customerDraftApi.current();
    saved.current = draft && { code: draft.code, version: draft.version };
    if (!draft) return null;
    replace(draft.draft);
    const at = draft.savedAt ? new Date(draft.savedAt) : new Date();
    markRestored(at);
    return at;
  }, [replace, markRestored]);

  useEffect(() => {
    restore().then(setRestoredAt).catch(() => undefined).finally(() => setLoaded(true));
  }, [restore]);

  return {
    status: autosave.status,
    savedAt: autosave.savedAt,
    restoredAt,
    /** Lưu nốt phần đang nhập rồi trả về bản nháp để hoàn tất khi bấm Lưu. */
    flush: async () => { await flush(); return saved.current; },
    discard: async () => {
      reset();
      const code = saved.current?.code;
      saved.current = null;
      setRestoredAt(null);
      replace(EMPTY_CUSTOMER_DRAFT);
      if (code) await customerDraftApi.discard(code).catch(() => undefined);
    },
    useLatest: async () => { reset(); setRestoredAt(await restore()); },
    keepMine: async () => {
      const latest = await customerDraftApi.current();
      saved.current = latest && { code: latest.code, version: latest.version };
      await resume();
    },
  };
}
