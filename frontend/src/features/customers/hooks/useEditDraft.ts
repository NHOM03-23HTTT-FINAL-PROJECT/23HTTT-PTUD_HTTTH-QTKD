import { useCallback, useEffect, useRef, useState } from 'react';
import { useAutosave } from '@/hooks/useAutosave';
import { customerDraftApi } from '../api/customerDraftApi';

type Options<T> = {
  code: string;
  /** Biểu mẫu đang mở (edit, tax, add-person, edit-person:<id>); null khi không mở. */
  form: string | null;
  /** Phiên bản hồ sơ đang sửa. */
  baseVersion: number;
  value: T;
  dirty: boolean;
  onRestore: (values: T) => void;
};

/** Nháp của một biểu mẫu sửa khách hàng: thay đổi chưa lưu, giữ trên hồ sơ cho riêng người dùng. */
export function useEditDraft<T extends object>({ code, form, baseVersion, value, dirty, onRestore }: Options<T>) {
  const [loadedForm, setLoadedForm] = useState<string | null>(null);
  const [restoredAt, setRestoredAt] = useState<Date | null>(null);
  // Hồ sơ đã đổi sau khi lưu nháp: không áp bản nháp, chỉ cho xem để sao chép.
  const [stale, setStale] = useState<{ values: T; savedAt: Date } | null>(null);
  const autosave = useAutosave({
    value,
    enabled: !!form && loadedForm === form && dirty && !stale,
    save: (values, keepalive) => customerDraftApi.saveEdit(code, form!, baseVersion, values, keepalive),
  });
  const { markRestored, reset, flush } = autosave;
  const restoreRef = useRef(onRestore);
  restoreRef.current = onRestore;
  const versionRef = useRef(baseVersion);
  versionRef.current = baseVersion;

  useEffect(() => {
    let active = true;
    reset(); setRestoredAt(null); setStale(null); setLoadedForm(null);
    if (!form) return;
    customerDraftApi.editDrafts(code).then((all) => {
      const entry = active ? all[form] : undefined;
      if (!entry) return;
      const savedAt = new Date(entry.savedAt);
      if (entry.baseVersion !== versionRef.current) { setStale({ values: entry.values as T, savedAt }); return; }
      restoreRef.current(entry.values as T);
      markRestored(savedAt);
      setRestoredAt(savedAt);
    }).catch(() => undefined).finally(() => { if (active) setLoadedForm(form); });
    return () => { active = false; };
  }, [code, form, reset, markRestored]);

  const done = useCallback(() => { reset(); setRestoredAt(null); setStale(null); }, [reset]);
  return {
    status: autosave.status,
    savedAt: autosave.savedAt,
    restoredAt,
    stale,
    flush,
    /** Hồ sơ đã lưu: máy chủ đã xóa bản nháp, chỉ cần dừng tự lưu. */
    done,
    discard: async () => {
      done();
      if (form) await customerDraftApi.discardEdit(code, form).catch(() => undefined);
    },
  };
}
