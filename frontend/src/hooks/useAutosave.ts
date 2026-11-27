import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '@/lib/http/client';

export type AutosaveStatus = 'idle' | 'saving' | 'saved' | 'retrying' | 'conflict';

const DELAY_MS = 2000;
const RETRY_MS = [5000, 15000, 30000, 60000];

type Options<T> = {
  value: T;
  /** Chỉ lưu khi biểu mẫu đã có nội dung người dùng nhập. */
  enabled: boolean;
  save: (value: T, keepalive: boolean) => Promise<void>;
};

/** Lưu nháp lên máy chủ 2 giây sau lần thay đổi cuối và khi rời tab; lỗi mạng thì tự thử lại. */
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

  const run = useCallback((keepalive = false): Promise<void> => {
    window.clearTimeout(timer.current);
    // Chụp biểu mẫu tại lúc gọi: đóng hộp thoại ngay sau đó vẫn lưu đúng nội dung vừa nhập.
    const snapshot = latest.current;
    const task = async () => {
      if (!snapshot.enabled || !pending.current || conflicted.current) return;
      pending.current = false;
      setStatus('saving');
      try {
        await snapshot.save(snapshot.value, keepalive);
        failures.current = 0;
        setSavedAt(new Date());
        setStatus('saved');
      } catch (error) {
        if (error instanceof ApiError && error.code === 'DRAFT_CHANGED') {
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
    const onHide = () => { if (document.visibilityState === 'hidden') void run(true); };
    document.addEventListener('visibilitychange', onHide);
    return () => {
      document.removeEventListener('visibilitychange', onHide);
      // Rời trang trong lúc chờ 2 giây vẫn gửi nốt phần chưa lưu.
      if (pending.current) void run(true);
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
    flush: () => run(),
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
      return run();
    }, [run]),
    reset,
  };
}
