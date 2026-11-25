import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { ApiError } from '@/lib/http/client';
import { areaDraftApi, type AreaDraftValues, type StoredAreaDraft } from '../api/areaDraftApi';

export type AutosaveStatus = 'idle' | 'saving' | 'saved' | 'retrying' | 'conflict';

const DELAY_MS = 2000;
const PERIOD_MS = 30000;
const RETRY_SECONDS = [5, 15, 30, 60];

type Options = {
  /** null: khu vực đang tạo mới; ngược lại là mã khu vực đang sửa. */
  code: string | null;
  values: AreaDraftValues;
  /** Người dùng đã nhập gì đó (tạo mới) hoặc đã có thay đổi (chỉnh sửa). */
  dirty: boolean;
  /** Phiên bản khu vực đang sửa. */
  baseVersion?: number;
  onRestore: (draft: StoredAreaDraft) => void;
  /** Trả biểu mẫu về trống (tạo mới) hoặc giá trị hiện có của khu vực (chỉnh sửa). */
  onDiscard: () => void;
};

type LocalDraft = { savedAt: string; values: AreaDraftValues };

function readLocal(key: string | null): LocalDraft | null {
  if (!key) return null;
  try {
    const raw = localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as LocalDraft) : null;
  } catch {
    return null;
  }
}

function writeLocal(key: string | null, values: AreaDraftValues) {
  if (!key) return;
  try {
    localStorage.setItem(key, JSON.stringify({ savedAt: new Date().toISOString(), values } satisfies LocalDraft));
  } catch {
    // Không ghi được bộ nhớ trình duyệt thì vẫn còn bản trên máy chủ.
  }
}

function clearLocal(key: string | null) {
  if (!key) return;
  try {
    localStorage.removeItem(key);
  } catch {
    // Bỏ qua như trên.
  }
}

/**
 * Tự lưu bản nháp khu vực lên máy chủ (gộp thay đổi trong 2 giây, khi rời tab và mỗi 30 giây), giữ tạm trong trình
 * duyệt khi chưa gửi được và khôi phục bản mới hơn khi mở lại biểu mẫu.
 */
export function useAreaAutosave({ code, values, dirty, baseVersion, onRestore, onDiscard }: Options) {
  const { user } = useAuth();
  const localKey = user ? `qtkd.areaDraft.${user.id}.${code ?? 'new'}` : null;
  const [ready, setReady] = useState(false);
  const [status, setStatus] = useState<AutosaveStatus>('idle');
  const [savedAt, setSavedAt] = useState<string | null>(null);
  const [restoredAt, setRestoredAt] = useState<string | null>(null);
  const [stale, setStale] = useState<StoredAreaDraft | null>(null);
  const [conflict, setConflict] = useState<StoredAreaDraft | null>(null);

  const latest = useRef({ values, dirty, baseVersion, ready });
  latest.current = { values, dirty, baseVersion, ready };
  const restore = useRef(onRestore);
  restore.current = onRestore;
  const reset = useRef(onDiscard);
  reset.current = onDiscard;
  const version = useRef<number | null>(null);
  const pending = useRef(false);
  const timer = useRef<number>();
  const retry = useRef(0);
  const chain = useRef<Promise<void>>(Promise.resolve());

  useEffect(() => {
    let active = true;
    (async () => {
      const server = await areaDraftApi.get(code).catch(() => null);
      const local = readLocal(localKey);
      if (!active) return;
      version.current = server?.version ?? null;
      const newerLocal = local && (!server || local.savedAt > server.savedAt);
      const found: StoredAreaDraft | null = newerLocal
        ? { version: server?.version ?? 0, savedAt: local.savedAt, values: local.values, baseVersion: server?.baseVersion, stale: server?.stale }
        : server;
      if (found?.stale) setStale(found);
      else if (found) {
        restore.current(found);
        setRestoredAt(found.savedAt);
        pending.current = Boolean(newerLocal);
      }
      setReady(true);
    })();
    return () => {
      active = false;
    };
  }, [code, localKey]);

  const save = useCallback(
    (keepalive = false, force = false) => {
      window.clearTimeout(timer.current);
      const run = async () => {
        const current = latest.current;
        if (!current.ready || !current.dirty || (!pending.current && !force)) return;
        pending.current = false;
        setStatus('saving');
        try {
          const result = await areaDraftApi.save(
            code,
            { version: version.current, force, baseVersion: current.baseVersion, values: current.values },
            keepalive,
          );
          version.current = result.version || null;
          retry.current = 0;
          clearLocal(localKey);
          if (result.savedAt) setSavedAt(result.savedAt);
          setStatus('saved');
        } catch (error) {
          if (error instanceof ApiError && error.code === 'DRAFT_CONFLICT') {
            setConflict((error.detail.latest as StoredAreaDraft | undefined) ?? null);
            setStatus('conflict');
            return;
          }
          pending.current = true;
          setStatus('retrying');
          const delay = RETRY_SECONDS[Math.min(retry.current, RETRY_SECONDS.length - 1)] * 1000;
          retry.current += 1;
          timer.current = window.setTimeout(() => void save(), delay);
        }
      };
      chain.current = chain.current.then(run);
      return chain.current;
    },
    [code, localKey],
  );

  const key = JSON.stringify([values, dirty]);
  useEffect(() => {
    if (!ready || !dirty || status === 'conflict') return;
    pending.current = true;
    writeLocal(localKey, values);
    timer.current = window.setTimeout(() => void save(), DELAY_MS);
    return () => window.clearTimeout(timer.current);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, ready]);

  // Xóa hết những gì đã nhập (hoặc trả mọi trường về giá trị cũ) thì không còn gì để giữ làm nháp.
  useEffect(() => {
    if (!ready || dirty || stale || version.current === null) return;
    window.clearTimeout(timer.current);
    pending.current = false;
    version.current = null;
    clearLocal(localKey);
    void areaDraftApi.discard(code).catch(() => undefined);
  }, [ready, dirty, stale, code, localKey]);

  useEffect(() => {
    const flush = () => {
      if (pending.current) void save(true);
    };
    const onVisibility = () => {
      if (document.visibilityState === 'hidden') flush();
    };
    const interval = window.setInterval(flush, PERIOD_MS);
    document.addEventListener('visibilitychange', onVisibility);
    window.addEventListener('pagehide', flush);
    return () => {
      window.clearInterval(interval);
      document.removeEventListener('visibilitychange', onVisibility);
      window.removeEventListener('pagehide', flush);
    };
  }, [save]);

  /** "Bỏ bản nháp": xóa cả bản trên máy chủ và bản tạm trong trình duyệt. */
  const discard = useCallback(async () => {
    window.clearTimeout(timer.current);
    pending.current = false;
    version.current = null;
    clearLocal(localKey);
    setRestoredAt(null);
    setSavedAt(null);
    setStale(null);
    setConflict(null);
    setStatus('idle');
    reset.current();
    await areaDraftApi.discard(code).catch(() => undefined);
  }, [code, localKey]);

  /** Sau khi lưu hồ sơ thành công: máy chủ đã xóa bản nháp, chỉ còn dọn bản tạm. */
  const finish = useCallback(() => {
    window.clearTimeout(timer.current);
    pending.current = false;
    clearLocal(localKey);
  }, [localKey]);

  const takeLatest = useCallback(() => {
    if (!conflict) return;
    version.current = conflict.version;
    restore.current(conflict);
    setConflict(null);
    setStatus('saved');
    setSavedAt(conflict.savedAt);
  }, [conflict]);

  const keepMine = useCallback(() => {
    setConflict(null);
    pending.current = true;
    void save(false, true);
  }, [save]);

  return { ready, status, savedAt, restoredAt, stale, conflict, discard, finish, takeLatest, keepMine };
}
