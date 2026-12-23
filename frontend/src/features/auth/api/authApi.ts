import { ApiError, acceptAuth, apiAuthState, apiRequest, loginHttp, logoutHttp, updateApiSession, type ApiAuthResult } from '@/lib/http/client';
import { sessionStore } from '@/lib/auth/session';
import { signOutNotice } from '@/lib/auth/signOutNotice';
import { ChangePasswordError, LoginError, type ChangePasswordRequest, type ChangePasswordResult, type LoginRequest, type LoginSuccess, type SessionCheck } from '../types/auth';

type RemoteSession = { status: 'active'; user: ApiAuthResult['user']; signedInAt: string; idleExpiresAt: string; expiresAt: string };
const reasons = ['expired', 'password-changed', 'locked', 'disabled', 'permissions-changed'] as const;
function parseUtc(iso: string): number {
  if (!iso) return 0;
  const s = iso.trim();
  const normalized = s.endsWith('Z') || s.includes('+') ? s : s + 'Z';
  return Date.parse(normalized);
}
function ended(code: string): Exclude<SessionCheck, { status: 'active' }> {
  return { status: reasons.find(reason => reason === code) ?? 'expired' };
}
export const authApi = {
  async login(request: LoginRequest & { remember?: boolean }): Promise<LoginSuccess> {
    try { return await loginHttp(request); }
    catch (error) {
      if (error instanceof ApiError) {
        const code = ['INVALID_CREDENTIALS', 'LOCKED', 'DISABLED'].includes(error.code) ? error.code as 'INVALID_CREDENTIALS' | 'LOCKED' | 'DISABLED' : 'SYSTEM_ERROR';
        const { remainingAttempts, lockedUntil } = error.detail;
        throw new LoginError(code, {
          remainingAttempts: remainingAttempts ?? undefined,
          lockedUntil: lockedUntil ? Date.parse(lockedUntil) : undefined,
        });
      }
      throw error;
    }
  },
  async restore(): Promise<LoginSuccess | null> {
    if (sessionStore.isSignedOut()) return null;
    try {
      const view = await apiRequest<RemoteSession>('/auth/session', {}, false); updateApiSession(view);
      return { user: view.user, signedInAt: view.signedInAt, previousLogin: null };
    } catch (error) {
      if (error instanceof ApiError && (error.status === 401 || error.status === 403 || error.code === 'SESSION_ENDED')) {
        if (sessionStore.load()) signOutNotice.save({ reason: ended(error.code).status, identifier: '' });
        sessionStore.clear(); return null;
      }
      // If there's no valid session or auth request cannot restore, gracefully return null
      return null;
    }
  },
  async checkSession(_userId: string, _signedInAt: string): Promise<SessionCheck> {
    try { const view = await apiRequest<RemoteSession>('/auth/session'); updateApiSession(view); return { status: 'active', user: view.user }; }
    catch (error) { if (error instanceof ApiError && error.status === 401) return ended(error.code); throw error; }
  },
  async activity(): Promise<void> {
    const view = await apiRequest<RemoteSession>('/auth/activity', { method: 'POST', body: '{}' }); updateApiSession(view);
  },
  getDeadlines() {
    const state = apiAuthState();
    return state ? {
      started: parseUtc(state.signedInAt),
      idle: parseUtc(state.idleExpiresAt),
      absolute: parseUtc(state.expiresAt),
    } : null;
  },
  async changePassword(request: ChangePasswordRequest): Promise<ChangePasswordResult> {
    try {
      const result = acceptAuth(await apiRequest<ApiAuthResult>('/auth/password/change', { method: 'POST', body: JSON.stringify({ currentPassword: request.currentPassword, newPassword: request.newPassword }) }));
      return { signedInAt: result.signedInAt, passwordChangedAt: result.user.passwordChangedAt! };
    } catch (error) {
      if (error instanceof ApiError) {
        const code = error.status === 401 ? 'SESSION_ENDED' : ['WRONG_CURRENT', 'LOCKED', 'WEAK_PASSWORD', 'SAME_AS_CURRENT'].includes(error.code) ? error.code as 'WRONG_CURRENT' | 'LOCKED' | 'WEAK_PASSWORD' | 'SAME_AS_CURRENT' : 'SAVE_FAILED';
        throw new ChangePasswordError(code, error.detail.remainingAttempts);
      }
      throw error;
    }
  },
  getPasswordChangedAt(_userId: string): string | null {
    return apiAuthState()?.user.passwordChangedAt ?? null;
  },
  async logout(_userId: string, _reason: 'logout' | 'expired'): Promise<void> {
    sessionStore.markSignedOut();
    await logoutHttp();
  },
};
