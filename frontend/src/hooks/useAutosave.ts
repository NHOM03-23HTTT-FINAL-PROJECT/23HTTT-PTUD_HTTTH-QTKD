import { useCallback, useEffect, useRef, useState } from 'react';

export type AutosaveStatus = 'idle' | 'saving' | 'saved' | 'retrying' | 'conflict';
export type AutosaveSaveOptions = { keepalive: boolean; force: boolean };

const DELAY_MS = 2000;
const PERIOD_MS = 30000;
const RETRY_MS = [5000, 15000, 30000, 60000];
const CONFLICT_CODES = new Set(['DRAFT_CHANGED', 'DRAFT_CONFLICT']);

/** Có hai lớp ApiError (định danh và hợp đồng) nên đọc mã lỗi theo thuộc tính. */
function errorCode(error: unknown): string | null {
  return error && typeof error === 'object' && 'code' in error ? String((error as { code: unknown }).code) : null;
}

type Options<T> = {
  value: T;
  /** Chỉ lưu khi biểu mẫu đã có nội dung người dùng nhập. */
  enabled: boolean;
  save: (value: T, options: AutosaveSaveOptions) => Promise<void>;
};

/** Lưu nháp lên máy chủ 2 giây sau lần thay đổi cuối, mỗi 30 giây khi còn thay đổi và khi rời tab/trang; lỗi mạng thì tự thử lại. */
export function useAutosave<T>({ value, enabled, save }: Options<T>) {
  const [status, setStatus] = useState<AutosaveStatus>('idle');
  const [savedAt, setSavedAt] = useState<Date | null>(null);
  const latest = useRef({ value, enabled, save });
  latest.current = { value, enabled, save };
  const timer = useRef<number>();
  const failures = useRef(0);
  const pending = useRef(false);
  const conflicted = useRef(false);
  const queue = useRef<Promise<void>>(Promise.resolve());

  const run = useCallback((keepalive = false, force = false): Promise<void> => {
    window.clearTimeout(timer.current);
    // Chụp biểu mẫu tại lúc gọi: đóng hộp thoại ngay sau đó vẫn lưu đúng nội dung vừa nhập.
    const snapshot = latest.current;
    const task = async () => {
      if (!snapshot.enabled || !pending.current || conflicted.current) return;
      pending.current = false;
      setStatus('saving');
      try {
        await snapshot.save(snapshot.value, { keepalive, force });
        failures.current = 0;
        setSavedAt(new Date());
        setStatus('saved');
      } catch (error) {
        if (CONFLICT_CODES.has(errorCode(error) ?? '')) {
          conflicted.current = true;
          setStatus('conflict');
          return;
        }
        pending.current = true;
        setStatus('retrying');
        const wait = RETRY_MS[Math.min(failures.current++, RETRY_MS.length - 1)];
        timer.current = window.setTimeout(() => void run(), wait);
      }
    };
    queue.current = queue.current.then(task);
    return queue.current;
  }, []);

  const key = JSON.stringify(value);
  useEffect(() => {
    if (!enabled) return;
    pending.current = true;
    timer.current = window.setTimeout(() => void run(), DELAY_MS);
    return () => window.clearTimeout(timer.current);
  }, [key, enabled, run]);

  useEffect(() => {
    const flushPending = () => { if (pending.current) void run(true); };
    const onVisibility = () => { if (document.visibilityState === 'hidden') flushPending(); };
    // Gõ liên tục làm lần lưu sau 2 giây bị dời mãi: vẫn lưu ít nhất mỗi 30 giây.
    const interval = window.setInterval(() => { if (pending.current) void run(); }, PERIOD_MS);
    document.addEventListener('visibilitychange', onVisibility);
    window.addEventListener('pagehide', flushPending);
    return () => {
      window.clearInterval(interval);
      document.removeEventListener('visibilitychange', onVisibility);
      window.removeEventListener('pagehide', flushPending);
      // Rời trang trong lúc chờ 2 giây vẫn gửi nốt phần chưa lưu.
      flushPending();
    };
  }, [run]);

  const reset = useCallback(() => {
    window.clearTimeout(timer.current);
    pending.current = false;
    conflicted.current = false;
    failures.current = 0;
    setStatus('idle');
    setSavedAt(null);
  }, []);

  return {
    status,
    savedAt,
    /** Lưu ngay phần chưa lưu và chờ xong. */
    flush: useCallback(() => run(), [run]),
    /** Chờ lần lưu đang chạy (nếu có) kết thúc. */
    settled: useCallback(() => queue.current, []),
    /** Đánh dấu nội dung vừa khôi phục là đã lưu, chưa cần gửi lại. */
    markRestored: useCallback((at: Date | null) => {
      pending.current = false;
      setSavedAt(at);
      setStatus('saved');
    }, []),
    /** Sau khi người dùng chọn giữ bản của mình: ghi đè bản trên máy chủ. */
    resume: useCallback(() => {
      conflicted.current = false;
      pending.current = true;
      return run(false, true);
    }, [run]),
    reset,
  };
}
