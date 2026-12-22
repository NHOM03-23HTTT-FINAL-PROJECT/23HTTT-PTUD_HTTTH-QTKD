// Access tokens exist in this module's memory only. Refresh credentials remain HttpOnly cookies.
export type ApiAuthResult = {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: import('@/features/auth/types/auth').AuthUser;
  signedInAt: string;
  idleExpiresAt: string;
  expiresAt: string;
  previousLogin: import('@/features/auth/types/auth').LoginTrace | null;
  passwordChangedAt?: string;
};
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly detail: { [key: string]: unknown; remainingAttempts?: number; lockedUntil?: string; detail?: unknown; traceId?: string };

  constructor(status: number, code: string, detail: ApiError['detail'] = {}) {
    super(code);
    this.status = status;
    this.code = code;
    this.detail = detail;
  }
}
let token: string | null = null;
let generation = 0;
let refreshing: Promise<ApiAuthResult> | null = null;
let current: ApiAuthResult | null = null;
let signedOut = false;

async function raw<T>(path: string, init: RequestInit = {}, bearer?: string | null): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('Accept', 'application/json');
  if (init.method && init.method !== 'GET') { headers.set('Content-Type', 'application/json'); headers.set('X-QTKD-CSRF', '1'); }
  if (bearer) headers.set('Authorization', `Bearer ${bearer}`);
  const response = await fetch(`/api/v1${path}`, { ...init, headers, credentials: init.credentials ?? 'include', signal: init.signal ?? AbortSignal.timeout(30000) });
  if (!response.ok) {
    const body = await response.json().catch(() => ({ code: 'SYSTEM_ERROR' }));
    throw new ApiError(response.status, body.code ?? 'SYSTEM_ERROR', body);
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}

export function postAnonymous<T>(path: string, body: unknown) {
  return raw<T>(path, { method: 'POST', body: JSON.stringify(body), credentials: 'omit' });
}
export function acceptAuth(result: ApiAuthResult) {
  // The server contract requires exactly one recognized role; never infer permissions from an absent field.
  if (!result.user || !Array.isArray(result.user.roles) || result.user.roles.length !== 1 || !Array.isArray(result.user.permissions)
    || typeof result.accessToken !== 'string' || !result.accessToken) throw new ApiError(500, 'SYSTEM_ERROR');
  token = result.accessToken; current = result;
  return result;
}
export function clearApiAuth() { generation++; token = null; current = null; refreshing = null; signedOut = true; forgetReads(); }
export function apiAuthState() { return current; }
export function updateApiSession(view: { user: ApiAuthResult['user']; idleExpiresAt: string; expiresAt: string }) {
  if (current) current = { ...current, ...view };
}
export async function loginHttp(request: unknown) {
  clearApiAuth(); signedOut = false; const attempt = generation;
  const result = await raw<ApiAuthResult>('/auth/login', { method: 'POST', body: JSON.stringify(request) });
  if (attempt !== generation) throw new ApiError(401, 'SESSION_ENDED');
  return acceptAuth(result);
}
export function refreshHttp(): Promise<ApiAuthResult> {
  if (signedOut) return Promise.reject(new ApiError(401, 'SESSION_ENDED'));
  if (refreshing) return refreshing;
  const attempt = generation;
  const refresh = async () => {
    const result = await raw<ApiAuthResult>('/auth/refresh', { method: 'POST', body: '{}' });
    if (attempt !== generation) throw new ApiError(401, 'SESSION_ENDED');
    if (current && current.user.id !== result.user.id) throw new ApiError(401, 'permissions-changed');
    return acceptAuth(result);
  };
  // Cookie is shared across tabs: serialize rotations when the browser supports Web Locks.
  refreshing = ('locks' in navigator ? navigator.locks.request('qtkd-refresh', refresh) : refresh())
    .finally(() => { if (attempt === generation) refreshing = null; });
  return refreshing;
}
type SharedRead = { result: Promise<unknown>; controller: AbortController; waiting: number };
// Reads in flight. React StrictMode and several widgets ask for the same URL at once, and the browser
// queues identical requests behind each other, which doubles the wait.
const reads = new Map<string, SharedRead>();

/** Call around every write: whatever is read from then on must not come from an earlier request. */
export function forgetReads() { reads.clear(); }

export function isPlainRead(init: RequestInit) {
  return (init.method === undefined || init.method === 'GET')
    && Object.keys(init).every(key => key === 'signal' || key === 'method');
}

export function sharedRead<T>(key: string, signal: AbortSignal | null | undefined, load: (signal: AbortSignal) => Promise<unknown>): Promise<T> {
  if (signal?.aborted) return Promise.reject(signal.reason);
  let read = reads.get(key);
  if (!read || read.controller.signal.aborted) {
    const controller = new AbortController();
    const created: SharedRead = { controller, waiting: 0, result: load(controller.signal) };
    const forget = () => { if (reads.get(key) === created) reads.delete(key); };
    created.result.then(forget, forget);
    reads.set(key, read = created);
  }
  return wait<T>(read, signal);
}

export function apiRequest<T>(path: string, init: RequestInit = {}, notifyEnd = true): Promise<T> {
  if (!isPlainRead(init)) {
    if (!init.method || init.method === 'GET') return send<T>(path, init, notifyEnd);
    forgetReads();
    return send<T>(path, init, notifyEnd).finally(forgetReads);
  }
  return sharedRead<T>(`${notifyEnd} ${path}`, init.signal, signal =>
    send(path, { signal: AbortSignal.any([signal, AbortSignal.timeout(30000)]) }, notifyEnd));
}

/** One caller's view of a shared read: its own copy of the data, and its own cancellation. */
function wait<T>(read: SharedRead, signal?: AbortSignal | null): Promise<T> {
  read.waiting++;
  const copy = read.result.then(value => structuredClone(value) as T);
  if (!signal) return copy;
  return new Promise<T>((resolve, reject) => {
    const abort = () => {
      reject(signal.reason);
      // Deferred so that an effect which re-runs straight away can still pick the request up.
      setTimeout(() => { if (--read.waiting === 0) read.controller.abort(); });
    };
    signal.addEventListener('abort', abort, { once: true });
    copy.then(resolve, reject).finally(() => signal.removeEventListener('abort', abort));
  });
}

async function send<T>(path: string, init: RequestInit, notifyEnd: boolean): Promise<T> {
  if (signedOut) throw new ApiError(401, 'SESSION_ENDED');
  const attempt = generation;
  try {
    if (!token) await refreshHttp();
    try {
      const result = await raw<T>(path, init, token);
      if (attempt !== generation) throw new ApiError(401, 'SESSION_ENDED');
      return result;
    }
    catch (error) {
      if (!(error instanceof ApiError) || error.status !== 401) throw error;
      if (attempt !== generation) throw error;
      await refreshHttp();
      const result = await raw<T>(path, init, token);
      if (attempt !== generation) throw new ApiError(401, 'SESSION_ENDED');
      return result;
    }
  } catch (error) {
    if (error instanceof ApiError && error.status === 401 && attempt === generation) {
      clearApiAuth();
      if (notifyEnd) window.dispatchEvent(new CustomEvent('qtkd:session-ended', { detail: error.code }));
    }
    throw error; // A 403 never clears the login session.
  }
}
export async function logoutHttp() {
  clearApiAuth();
  await raw<void>('/auth/logout', { method: 'POST', body: '{}' });
}
