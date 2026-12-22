/**
 * HTTP client for the API. The access token lives only in memory; the refresh token is an httpOnly
 * cookie the browser sends to /api/auth (spec 0001, Req. 3). A 401 triggers one silent refresh —
 * shared by all requests that hit it at the same time — and one retry.
 */

/** RFC 9457 problem; `errors` holds field messages (validation) or a hint such as the existing customer's title. */
export type Problem = { status: number; code: string; title: string; errors?: Record<string, string[]> };

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly fields: Record<string, string[]>;

  constructor(problem: Problem) {
    super(problem.title);
    this.status = problem.status;
    this.code = problem.code;
    this.fields = problem.errors ?? {};
  }
}

type AccessTokenResponse = { accessToken: string; expiresAt: string };

let accessToken: string | null = null;
let refreshing: Promise<boolean> | null = null;
let onSessionExpired: () => void = () => {};

const url = (path: string) => new URL(path, window.location.origin).toString();

export function setSessionExpiredHandler(handler: () => void) {
  onSessionExpired = handler;
}

export function hasAccessToken() {
  return accessToken !== null;
}

export function clearSession() {
  accessToken = null;
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const body = (await response.json()) as Partial<Problem>;
    return new ApiError({
      status: response.status,
      code: body.code ?? 'unknown',
      title: body.title ?? 'Bir sorun oluştu.',
      errors: body.errors,
    });
  } catch {
    return new ApiError({ status: response.status, code: 'unknown', title: 'Bir sorun oluştu.' });
  }
}

export async function login(email: string, password: string): Promise<void> {
  const response = await fetch(url('/api/auth/login'), {
    method: 'POST',
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  });
  if (!response.ok) throw await toApiError(response);
  accessToken = ((await response.json()) as AccessTokenResponse).accessToken;
}

/** Silent refresh; concurrent callers share one request (a second call would replay a rotated token). */
export function refresh(): Promise<boolean> {
  refreshing ??= (async () => {
    try {
      const response = await fetch(url('/api/auth/refresh'), { method: 'POST', credentials: 'same-origin' });
      if (!response.ok) {
        accessToken = null;
        return false;
      }
      accessToken = ((await response.json()) as AccessTokenResponse).accessToken;
      return true;
    } catch {
      accessToken = null;
      return false;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

export async function logout(): Promise<void> {
  try {
    await apiFetch('/api/auth/logout', { method: 'POST' });
  } finally {
    accessToken = null;
  }
}

function send(path: string, init: RequestInit) {
  const headers = new Headers(init.headers);
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`);
  return fetch(url(path), { ...init, headers, credentials: 'same-origin' });
}

export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  let response = await send(path, init);
  if (response.status === 401) {
    if (!(await refresh())) {
      onSessionExpired();
      throw await toApiError(response);
    }
    response = await send(path, init);
  }
  if (!response.ok) throw await toApiError(response);
  return response;
}

export async function getJson<T>(path: string): Promise<T> {
  return (await (await apiFetch(path)).json()) as T;
}

export async function sendJson<T>(method: 'POST' | 'PUT', path: string, body: unknown): Promise<T> {
  const response = await apiFetch(path, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  return (await response.json()) as T;
}
