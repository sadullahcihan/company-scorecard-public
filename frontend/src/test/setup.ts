import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';
import { resetSession } from '../auth/session';

// Determinism (docs/testing.md): Europe/Istanbul, fixed clock, reduced motion, stubbed network.
process.env.TZ = 'Europe/Istanbul';

export const FIXED_NOW = new Date('2026-12-06T09:00:00+03:00');

Object.defineProperty(window, 'matchMedia', {
  configurable: true,
  value: (query: string) => ({
    matches: query.includes('prefers-reduced-motion: reduce'),
    media: query,
    onchange: null,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
    addListener: () => undefined,
    removeListener: () => undefined,
    dispatchEvent: () => false,
  }),
});

beforeEach(() => {
  // Only Date is faked: Testing Library's async utilities keep real timers.
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(FIXED_NOW);
  window.history.replaceState(null, '', '/');
});

afterEach(() => {
  cleanup();
  resetSession();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  window.localStorage.clear();
  window.sessionStorage.clear();
});
