import { useEffect } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { APPROVALS_CHANGED } from '@/features/contracts/api/approvalEvents';
import { useResource } from '@/hooks/useResource';
import { canOpenApprovalCenter, loadApprovalCenter } from './approvalCenter';

const loadError = () => 'Không tải được Trung tâm phê duyệt.';

export function useApprovalCenter() {
  const { user, can } = useAuth();
  const viewer = { role: user?.primaryRole.code ?? '', can };
  const enabled = !!user && canOpenApprovalCenter(viewer);
  const scope = enabled ? JSON.stringify([user.id, user.signedInAt, viewer.role, [...user.permissions].sort()]) : '';
  const load = useResource(
    async signal => enabled ? { scope, data: await loadApprovalCenter(viewer, signal) } : undefined, scope, loadError,
  );
  const { pending, error, retry } = load;
  const cached = load.result ?? load.previousResult;
  const result = cached?.scope === scope ? cached.data : undefined;

  useEffect(() => {
    if (!enabled) return;
    const refresh = () => { if (document.visibilityState !== 'hidden') retry(); };
    window.addEventListener(APPROVALS_CHANGED, refresh);
    window.addEventListener('focus', refresh);
    document.addEventListener('visibilitychange', refresh);
    const timer = window.setInterval(refresh, 30_000);
    return () => {
      window.removeEventListener(APPROVALS_CHANGED, refresh);
      window.removeEventListener('focus', refresh);
      document.removeEventListener('visibilitychange', refresh);
      window.clearInterval(timer);
    };
  }, [enabled, retry]);

  const badge = result && !error && !result.failed.length ? result.rows.filter(row => row.view === 'cho-xu-ly').length : undefined;
  return { result, pending, error, retry, enabled, badge };
}
