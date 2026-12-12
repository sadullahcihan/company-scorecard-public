import { useSyncExternalStore } from 'react';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';

/**
 * The session lives in module memory only — never localStorage, sessionStorage or a cookie
 * (docs/security.md). A page reload therefore ends the session (spec 0005, accepted until the auth spec).
 */
export type SessionNotice = 'expired' | null;

export interface SessionState {
  readonly token: string | null;
  readonly notice: SessionNotice;
  /** Counts sign-ins: a new sign-in is a new signed-in app; a replaced token (spec 0017, password change) is the same one. */
  readonly signIn: number;
}

let signIns = 0;
const signedOut = (): SessionState => ({ token: null, notice: null, signIn: signIns });

/**
 * A reload of a signed-in page loses the in-memory token: sign-in then says "session ended"
 * (spec 0005, User experience Flow and AC-3). A first visit or a reload of sign-in says nothing.
 */
function initialNotice(): SessionNotice {
  if (typeof performance === 'undefined' || typeof performance.getEntriesByType !== 'function') return null;
  const [navigation] = performance.getEntriesByType('navigation') as PerformanceNavigationTiming[];
  const path = window.location.pathname;
  const signedInPage =
    path === ROUTES.karne ||
    path === ROUTES.quotes ||
    path === ROUTES.settings ||
    path === ROUTES.account ||
    path === ROUTES.setPassword;
  return navigation?.type === 'reload' && signedInPage ? 'expired' : null;
}

let state: SessionState = { token: null, notice: initialNotice(), signIn: 0 };
let expiryTimer: ReturnType<typeof setTimeout> | undefined;
const listeners = new Set<() => void>();

function setState(next: SessionState): void {
  state = next;
  listeners.forEach((listener) => listener());
}

function clearExpiryTimer(): void {
  if (expiryTimer !== undefined) {
    clearTimeout(expiryTimer);
    expiryTimer = undefined;
  }
}

export function getToken(): string | null {
  return state.token;
}

export function getSession(): SessionState {
  return state;
}

export function subscribeSession(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function useSession(): SessionState {
  return useSyncExternalStore(subscribeSession, getSession);
}

/** Stores the token in memory; when its lifetime ends the session ends with the "expired" notice. */
export function startSession(token: string, expiresAt: string): void {
  signIns += 1;
  holdToken(token, expiresAt, signIns);
}

/**
 * Spec 0017 (plan R3): a password change answers a replacement token with a fresh lifetime. The app keeps running
 * (same sign-in, no reload of the shell); only the token and its expiry timer change.
 */
export function replaceSession(token: string, expiresAt: string): void {
  holdToken(token, expiresAt, state.signIn);
}

function holdToken(token: string, expiresAt: string, signIn: number): void {
  clearExpiryTimer();
  setState({ token, notice: null, signIn });
  const remainingMs = Date.parse(expiresAt) - Date.now();
  if (Number.isFinite(remainingMs) && remainingMs > 0) {
    expiryTimer = setTimeout(expireSession, remainingMs);
  }
}

/** Sign-out: discard the token, back to an empty sign-in page. */
export function endSession(): void {
  clearExpiryTimer();
  setState(signedOut());
  navigate(ROUTES.login, { replace: true });
}

/** A 401 or a lifetime past its end: discard the token, sign-in with "Oturumun sona erdi". */
export function expireSession(): void {
  clearExpiryTimer();
  setState({ token: null, notice: 'expired', signIn: signIns });
  navigate(ROUTES.login, { replace: true });
}

export function clearNotice(): void {
  if (state.notice !== null) {
    setState({ ...state, notice: null });
  }
}

/** Test support: forget everything without navigating. */
export function resetSession(): void {
  clearExpiryTimer();
  clearWelcome();
  setState(signedOut());
}

/**
 * The one-shot Karne banner after the forced change (spec 0017, requirement 7): set by "Şifreni belirle", shown once by the
 * Karne and cleared; kept in memory only, like the session.
 */
let welcomeName: string | null = null;

export function setWelcome(name: string): void {
  welcomeName = name;
}

export function peekWelcome(): string | null {
  return welcomeName;
}

export function clearWelcome(): void {
  welcomeName = null;
}
