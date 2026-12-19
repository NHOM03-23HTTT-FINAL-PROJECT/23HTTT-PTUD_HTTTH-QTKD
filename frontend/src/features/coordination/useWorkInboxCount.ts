import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import type { Permission } from '@/constants/roles';
import { APPROVALS_CHANGED } from '@/features/contracts/api/approvalEvents';
import { loadWorkInbox, type OperationsScope } from './workInbox';

const MIN_GAP_MS = 15_000;
type Viewer = { id: string; role: string; can: (permission: Permission) => boolean };
type Counter<T> = (viewer: Viewer, signal: AbortSignal) => Promise<T | null>;

/** Số việc cho badge sidebar; null khi mọi nguồn đều lỗi để không hiện số sai. */
function usePolledCount<T>(enabled: boolean, counter: Counter<T>) {
  const { user, can } = useAuth();
  const { pathname } = useLocation();
  const scope = user ? `${user.id}:${user.signedInAt}` : '';
  const [result, setResult] = useState<{ scope: string; count: T } | null>(null);
  const refreshRef = useRef<(force: boolean) => void>(() => {});

  useEffect(() => {
    if (!enabled || !user) return;
    let controller: AbortController | undefined;
    let lastAt = 0;
    refreshRef.current = (force) => {
      if (document.visibilityState === 'hidden' || (!force && Date.now() - lastAt < MIN_GAP_MS)) return;
      lastAt = Date.now();
      controller?.abort();
      const current = new AbortController();
      controller = current;
      counter({ id: user.id, role: user.primaryRole.code, can }, current.signal)
        .then((count) => { if (!current.signal.aborted) setResult(count === null ? null : { scope, count }); })
        .catch(() => { if (!current.signal.aborted) setResult(null); });
    };
    const force = () => refreshRef.current(true);
    const update = () => refreshRef.current(false);
    force();
    window.addEventListener(APPROVALS_CHANGED, force);
    window.addEventListener('focus', update);
    document.addEventListener('visibilitychange', update);
    const timer = window.setInterval(update, 60_000);
    return () => {
      controller?.abort();
      refreshRef.current = () => {};
      window.clearInterval(timer);
      window.removeEventListener(APPROVALS_CHANGED, force);
      window.removeEventListener('focus', update);
      document.removeEventListener('visibilitychange', update);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [enabled, scope]);

  useEffect(() => { refreshRef.current(false); }, [pathname]);

  return enabled && result?.scope === scope ? result.count : undefined;
}

/** Số việc ở tab "Cần tôi xử lý" trong inbox của vai trò hiện tại. */
export function useWorkInboxCount(enabled: boolean) {
  return usePolledCount(enabled, async (viewer, signal) => {
    const { items, failed, failedScopes, deniedScopes } = await loadWorkInbox(viewer, signal, false);
    const pending = items.filter((item) => item.group === 'action');
    const count = (scope: OperationsScope) => failedScopes.includes(scope) || deniedScopes.includes(scope) ? undefined
      : pending.filter((item) => item.operationsScope === scope).length;
    const operations = viewer.role === 'NV_KT' || viewer.role === 'TP_KT';
    return {
      total: failed.length && (operations || !items.length) ? undefined : pending.length,
      period: count('ra-soat-ky'),
      volume: count('xac-nhan-san-luong'),
      exit: count('ra-soat-cham-dut'),
    };
  });
}

