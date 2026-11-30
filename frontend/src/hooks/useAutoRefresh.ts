import { useEffect, useRef } from 'react';

/** Gọi lại `refresh` khi quay lại tab và theo chu kỳ lúc tab đang hiển thị. */
export function useAutoRefresh(refresh: () => void, intervalMs = 30_000) {
  const latest = useRef(refresh);
  latest.current = refresh;
  useEffect(() => {
    const run = () => { if (document.visibilityState !== 'hidden') latest.current(); };
    window.addEventListener('focus', run);
    document.addEventListener('visibilitychange', run);
    const timer = window.setInterval(run, intervalMs);
    return () => {
      window.removeEventListener('focus', run);
      document.removeEventListener('visibilitychange', run);
      window.clearInterval(timer);
    };
  }, [intervalMs]);
}
