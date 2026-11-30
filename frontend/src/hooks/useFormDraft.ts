import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { clearLocalDraft, localDraftKey, readLocalDraft, writeLocalDraft } from '@/lib/drafts/localDraft';
import { useAutosave, type AutosaveSaveOptions } from './useAutosave';

export type LoadedDraft<T> = {
  values: T;
  savedAt: string | null;
  /** Hồ sơ đã đổi sau khi lưu nháp: không áp bản nháp, chỉ cho xem để sao chép. */
  stale?: boolean;
};

/** Nơi giữ bản nháp của một biểu mẫu trên máy chủ; tự giữ phiên bản bản nháp giữa các lần lưu. */
export type DraftStore<T> = {
  formKey: string;
  /** Phiên bản hiện tại của hồ sơ đang sửa; không có với biểu mẫu tạo mới. */
  baseVersion?: () => number;
  load: () => Promise<LoadedDraft<T> | null>;
  save: (values: T, options: AutosaveSaveOptions) => Promise<void>;
  discard: () => Promise<void>;
};

type Options<T> = {
  /** Đổi store (biểu mẫu khác) thì nạp lại bản nháp; null khi không có biểu mẫu để lưu nháp. */
  store: DraftStore<T> | null;
  value: T;
  /** Biểu mẫu có nội dung cần giữ; trở về trống/giá trị gốc thì bản nháp bị xóa. */
  dirty: boolean;
  /** Tạm dừng tự lưu, ví dụ khi đang gửi hồ sơ. */
  enabled?: boolean;
  onRestore: (values: T) => void;
  /** Trả biểu mẫu về trống (tạo mới) hoặc giá trị hiện có của hồ sơ (chỉnh sửa) khi bỏ bản nháp. */
  onReset?: () => void;
};

const toDate = (value: string | null) => (value ? new Date(value) : new Date());
const time = (value: string | null | undefined) => (value ? Date.parse(value) : Number.NEGATIVE_INFINITY);

/**
 * Tự lưu, khôi phục, bỏ bản nháp và xử lý xung đột theo cùng một cách cho mọi biểu mẫu hồ sơ. Bản nháp chính ở máy
 * chủ; bản tạm trong trình duyệt chỉ đệm phần chưa gửi được và được dùng khi mới hơn bản trên máy chủ.
 */
export function useFormDraft<T>({ store, value, dirty, enabled = true, onRestore, onReset }: Options<T>) {
  const { user } = useAuth();
  const localKey = store && user ? localDraftKey(user.id, store.formKey) : null;
  const [loaded, setLoaded] = useState<DraftStore<T> | null>(null);
  const [restoredAt, setRestoredAt] = useState<Date | null>(null);
  const [stale, setStale] = useState<{ values: T; savedAt: Date } | null>(null);
  const hasDraft = useRef(false);
  const ready = !!store && loaded === store;
  const keeping = ready && dirty && enabled && !stale;
  const autosave = useAutosave({
    value,
    enabled: keeping,
    save: async (values, options) => {
      const sentAt = Date.now();
      await store!.save(values, options);
      hasDraft.current = true;
      if (localKey) clearLocalDraft(localKey, sentAt);
    },
  });
  const { markRestored, reset, settled } = autosave;
  const restoreRef = useRef(onRestore);
  restoreRef.current = onRestore;
  const resetRef = useRef(onReset);
  resetRef.current = onReset;

  const apply = useCallback((draft: LoadedDraft<T>) => {
    hasDraft.current = true;
    const at = toDate(draft.savedAt);
    if (draft.stale) { setStale({ values: draft.values, savedAt: at }); return; }
    restoreRef.current(draft.values);
    markRestored(at);
    setRestoredAt(at);
  }, [markRestored]);

  useEffect(() => {
    let active = true;
    reset(); setRestoredAt(null); setStale(null); setLoaded(null);
    hasDraft.current = false;
    if (!store) return;
    store.load()
      .catch(() => null)
      .then((server) => {
        if (!active) return;
        const local = localKey ? readLocalDraft<T>(localKey) : null;
        if (local && time(local.savedAt) > time(server?.savedAt)) {
          const base = store.baseVersion?.();
          apply({
            values: local.values,
            savedAt: local.savedAt,
            stale: server?.stale || (base !== undefined && local.baseVersion !== undefined && local.baseVersion !== base),
          });
        } else {
          if (localKey) clearLocalDraft(localKey);
          if (server) apply(server);
        }
      })
      .finally(() => { if (active) setLoaded(store); });
    return () => { active = false; };
  }, [store, localKey, reset, apply]);

  // Mỗi thay đổi được giữ ngay trong trình duyệt cho tới khi máy chủ nhận được.
  const valueKey = JSON.stringify(value);
  useEffect(() => {
    if (!keeping || !localKey) return;
    writeLocalDraft(localKey, { savedAt: new Date().toISOString(), values: value, baseVersion: store?.baseVersion?.() });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [keeping, localKey, valueKey]);

  const clear = useCallback(() => {
    reset(); setRestoredAt(null); setStale(null);
    hasDraft.current = false;
    if (localKey) clearLocalDraft(localKey);
  }, [reset, localKey]);

  const discardStored = useCallback(async () => {
    if (!store) return;
    await settled();
    await store.discard().catch(() => undefined);
  }, [store, settled]);

  // Xóa hết những gì đã nhập (hoặc trả mọi trường về giá trị cũ) thì không còn gì để giữ làm nháp.
  useEffect(() => {
    if (!ready || dirty || !enabled || stale || !hasDraft.current) return;
    clear();
    void discardStored();
  }, [ready, dirty, enabled, stale, clear, discardStored]);

  return {
    status: autosave.status,
    savedAt: autosave.savedAt,
    restoredAt,
    stale,
    /** Lưu ngay phần đang nhập và chờ xong. */
    flush: autosave.flush,
    /** Hồ sơ đã lưu: máy chủ đã xóa bản nháp, chỉ cần dừng tự lưu và dọn bản tạm. */
    done: clear,
    /** "Bỏ bản nháp": xóa bản trên máy chủ và trả biểu mẫu về ban đầu. */
    discard: useCallback(async () => {
      // Bản nháp cũ chưa từng được áp vào biểu mẫu thì giữ nguyên những gì đang nhập.
      const applied = !stale;
      clear();
      if (applied) resetRef.current?.();
      await discardStored();
    }, [stale, clear, discardStored]),
    /** Xung đột: lấy bản đã lưu ở nơi khác. */
    useLatest: useCallback(async () => {
      if (!store) return;
      clear();
      const draft = await store.load().catch(() => null);
      if (draft) apply(draft);
    }, [store, clear, apply]),
    /** Xung đột: ghi đè bản trên máy chủ bằng nội dung đang nhập. */
    keepMine: autosave.resume,
  };
}
