import { expireSession, getToken } from '../auth/session';
import type { LoginResponse } from './types';

/** What a ProblemDetails body tells the user: a message and/or messages per field (camelCase keys). */
export interface ProblemInfo {
  readonly detail: string | null;
  readonly fieldErrors: Readonly<Record<string, readonly string[]>>;
  /** The stable `code` member of some ProblemDetails (spec 0017: SIGN_IN_LOCKED, RATE_LIMITED, PASSWORD_CHANGE_REQUIRED). */
  readonly code?: string | null;
}

const NO_PROBLEM: ProblemInfo = { detail: null, fieldErrors: {}, code: null };

/** A failed API call; `status` 0 means the network failed or the body was unreadable. */
export class ApiError extends Error {
  readonly status: number;
  readonly detail: string | null;
  readonly fieldErrors: Readonly<Record<string, readonly string[]>>;
  readonly code: string | null;
  constructor(status: number, problem: ProblemInfo = NO_PROBLEM) {
    super(`API request failed (${status})`);
    this.name = 'ApiError';
    this.status = status;
    this.detail = problem.detail;
    this.fieldErrors = problem.fieldErrors;
    this.code = problem.code ?? null;
  }
}

/** The call got 401: the session has already been ended and the app is on its way to sign-in. */
export class SessionExpiredError extends Error {
  constructor() {
    super('Session expired');
    this.name = 'SessionExpiredError';
  }
}

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

/** GET with the in-memory bearer token. A 401 ends the session (spec 0005, requirement 3). */
export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  const token = getToken();
  if (token === null) {
    expireSession();
    throw new SessionExpiredError();
  }
  let response: Response;
  try {
    response = await fetch(path, {
      method: 'GET',
      headers: { Accept: 'application/json', Authorization: `Bearer ${token}` },
      signal,
    });
  } catch (error) {
    if (isAbort(error)) throw error;
    throw new ApiError(0);
  }
  if (response.status === 401) {
    expireSession();
    throw new SessionExpiredError();
  }
  if (!response.ok) throw new ApiError(response.status);
  try {
    return (await response.json()) as T;
  } catch {
    throw new ApiError(0);
  }
}

function camelCase(property: string): string {
  return property.charAt(0).toLowerCase() + property.slice(1);
}

/** Reads `detail` and `errors: [{property, errors: []}]` (PascalCase properties) of a ProblemDetails body. */
async function readProblem(response: Response): Promise<ProblemInfo> {
  try {
    const body = (await response.json()) as {
      detail?: unknown;
      code?: unknown;
      errors?: ReadonlyArray<{ property?: unknown; errors?: unknown }>;
    };
    const fieldErrors: Record<string, string[]> = {};
    if (Array.isArray(body.errors)) {
      for (const entry of body.errors) {
        if (typeof entry.property !== 'string' || !Array.isArray(entry.errors)) continue;
        fieldErrors[camelCase(entry.property)] = entry.errors.filter(
          (m: unknown): m is string => typeof m === 'string',
        );
      }
    }
    return {
      detail: typeof body.detail === 'string' ? body.detail : null,
      fieldErrors,
      code: typeof body.code === 'string' ? body.code : null,
    };
  } catch {
    return NO_PROBLEM;
  }
}

/**
 * POST / PUT / DELETE with the in-memory bearer token. 401 ends the session; 400 field errors,
 * 403, 404 and 409 come back as an `ApiError` carrying the status, the message and the field messages.
 */
export async function apiSend<T>(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown): Promise<T> {
  const token = getToken();
  if (token === null) {
    expireSession();
    throw new SessionExpiredError();
  }
  const headers: Record<string, string> = { Accept: 'application/json', Authorization: `Bearer ${token}` };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  let response: Response;
  try {
    response = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError(0);
  }
  if (response.status === 401) {
    expireSession();
    throw new SessionExpiredError();
  }
  if (!response.ok) throw new ApiError(response.status, await readProblem(response));
  if (response.status === 204) return undefined as T;
  try {
    return (await response.json()) as T;
  } catch {
    throw new ApiError(0);
  }
}

export type LoginResult =
  | { readonly kind: 'ok'; readonly session: LoginResponse }
  | { readonly kind: 'invalid' }
  | { readonly kind: 'locked' }
  | { readonly kind: 'rateLimited' }
  | { readonly kind: 'unavailable' };

/** The ProblemDetails `code` of the lock 429 (spec 0017, plan R2); any other 429 on sign-in is the per-address rate limit. */
export const SIGN_IN_LOCKED = 'SIGN_IN_LOCKED';

/**
 * `POST /api/auth/login`. The e-mail is sent exactly as typed — matching is case-sensitive
 * (spec 0005, requirement 1), so it is never lower-cased here.
 */
export async function login(email: string, password: string): Promise<LoginResult> {
  let response: Response;
  try {
    response = await fetch('/api/auth/login', {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    });
  } catch {
    return { kind: 'unavailable' };
  }
  if (response.status === 400 || response.status === 401) return { kind: 'invalid' };
  if (response.status === 429) {
    const problem = await readProblem(response);
    return { kind: problem.code === SIGN_IN_LOCKED ? 'locked' : 'rateLimited' };
  }
  if (!response.ok) return { kind: 'unavailable' };
  const session = await readSession(response);
  return session === null ? { kind: 'unavailable' } : { kind: 'ok', session };
}

/** A `{ accessToken, expiresAt }` body (sign-in, and the replacement token of a password change), or null when unreadable. */
export async function readSession(response: Response): Promise<LoginResponse | null> {
  try {
    const body = (await response.json()) as Partial<LoginResponse>;
    if (typeof body.accessToken !== 'string' || body.accessToken === '' || typeof body.expiresAt !== 'string') {
      return null;
    }
    return { accessToken: body.accessToken, expiresAt: body.expiresAt };
  } catch {
    return null;
  }
}
