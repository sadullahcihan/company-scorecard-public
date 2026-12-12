import { act, cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { getToken } from './session';
import {
  EXPIRES_AT,
  KARNE_QUARTER,
  OWNER_ME,
  TOKEN,
  deferred,
  json,
  mockFetch,
  problem,
  renderApp,
} from '../test/helpers';
import { FIXED_NOW } from '../test/setup';

const SESSION_ENDED = 'Oturumun sona erdi. Devam etmek için yeniden giriş yap.';

describe('Session', () => {
  it('AC3_the_session_ends_with_session_ended_when_the_token_lifetime_runs_out', () => {
    // The expiry timer is the behavior here, so setTimeout is faked too (setup fakes only Date).
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
    vi.setSystemTime(FIXED_NOW);
    mockFetch({ 'GET /api/me': () => deferred<Response>().promise });
    renderApp('/karne', { signedIn: true }); // token valid until EXPIRES_AT = FIXED_NOW + 15 minutes

    act(() => vi.advanceTimersByTime(15 * 60 * 1000 - 1));
    expect(getToken()).toBe(TOKEN);
    expect(window.location.pathname).toBe('/karne');
    expect(screen.queryByText(SESSION_ENDED)).not.toBeInTheDocument();

    act(() => vi.advanceTimersByTime(1));
    expect(getToken()).toBeNull();
    expect(window.location.pathname).toBe('/giris');
    expect(screen.getByText(SESSION_ENDED)).toHaveAttribute('role', 'status');
    expect(screen.getByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
  });

  it('AC3_a_401_from_the_api_clears_the_token_and_shows_session_ended', async () => {
    mockFetch({ 'GET /api/me': () => problem(401, 'Unauthorized') });
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByText(SESSION_ENDED)).toHaveAttribute('role', 'status');
    expect(window.location.pathname).toBe('/giris');
    expect(getToken()).toBeNull();
    expect(screen.getByLabelText('E-posta')).toHaveFocus();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC3_session_ended_notice_goes_away_on_the_next_sign_in_attempt', async () => {
    mockFetch({
      'GET /api/me': [() => problem(401, 'Unauthorized'), () => json(200, OWNER_ME)],
      'POST /api/auth/login': () => problem(401, 'Unauthorized'),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    await screen.findByText(SESSION_ENDED);
    await user.type(screen.getByLabelText('E-posta'), 'selim@boreas.com.tr');
    await user.type(screen.getByLabelText('Şifre'), 'yanlis-sifre-1');
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('alert')).toHaveTextContent('E-posta veya şifre hatalı.');
    expect(screen.queryByText(SESSION_ENDED)).not.toBeInTheDocument();
  });

  it('AC3_token_never_reaches_localStorage_sessionStorage_or_cookies', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem');
    mockFetch({
      'POST /api/auth/login': () => json(200, { accessToken: TOKEN, expiresAt: EXPIRES_AT }),
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(screen.getByLabelText('E-posta'), 'selim@boreas.com.tr');
    await user.type(screen.getByLabelText('Şifre'), 'dogru-sifre-123');
    await user.keyboard('{Enter}');
    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });

    expect(getToken()).toBe(TOKEN);
    expect(setItem).not.toHaveBeenCalled();
    expect(window.localStorage).toHaveLength(0);
    expect(window.sessionStorage).toHaveLength(0);
    expect(document.cookie).not.toContain(TOKEN);
  });

  it('AC3_sign_out_discards_the_token_and_returns_to_an_empty_sign_in', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    await user.click(screen.getByRole('button', { name: 'Çıkış' }));

    expect(window.location.pathname).toBe('/giris');
    expect(getToken()).toBeNull();
    expect(screen.getByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();

    // Going back to the scorecard without a token lands on sign-in again.
    act(() => {
      window.history.pushState(null, '', '/karne');
      window.dispatchEvent(new PopStateEvent('popstate'));
    });
    expect(window.location.pathname).toBe('/giris');
    expect(screen.getByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
  });

  it('AC3_a_page_reload_lands_on_sign_in_without_a_token', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    renderApp('/karne', { signedIn: true });
    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });

    // A reload starts the modules from scratch: the in-memory token is gone.
    vi.resetModules();
    const fresh = await import('../App');
    const freshSession = await import('./session');
    cleanup();
    window.history.replaceState(null, '', '/karne');
    render(<fresh.App />);

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(window.location.pathname).toBe('/giris');
    expect(freshSession.getToken()).toBeNull();
    expect(window.localStorage).toHaveLength(0);
    expect(window.sessionStorage).toHaveLength(0);
  });

  it('AC3_a_page_reload_of_a_signed_in_page_shows_session_ended', async () => {
    // A reload starts the modules from scratch; the browser reports the navigation as "reload".
    vi.spyOn(performance, 'getEntriesByType').mockReturnValue([{ type: 'reload' } as PerformanceNavigationTiming]);
    vi.resetModules();
    window.history.replaceState(null, '', '/karne');
    const fresh = await import('../App');
    const freshSession = await import('./session');
    cleanup();
    render(<fresh.App />);

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(window.location.pathname).toBe('/giris');
    expect(screen.getByRole('status')).toHaveTextContent('Oturumun sona erdi. Devam etmek için yeniden giriş yap.');
    expect(freshSession.getToken()).toBeNull();
    expect(window.localStorage).toHaveLength(0);
    expect(window.sessionStorage).toHaveLength(0);
  });

  it('AC3_a_first_visit_to_a_signed_in_page_shows_the_empty_sign_in', async () => {
    // Typing /karne into a new tab is a "navigate", not a reload: no session ever existed there.
    vi.spyOn(performance, 'getEntriesByType').mockReturnValue([{ type: 'navigate' } as PerformanceNavigationTiming]);
    vi.resetModules();
    window.history.replaceState(null, '', '/karne');
    const fresh = await import('../App');
    cleanup();
    render(<fresh.App />);

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(window.location.pathname).toBe('/giris');
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('AC3_a_reload_of_the_sign_in_page_shows_no_notice', async () => {
    vi.spyOn(performance, 'getEntriesByType').mockReturnValue([{ type: 'reload' } as PerformanceNavigationTiming]);
    vi.resetModules();
    window.history.replaceState(null, '', '/giris');
    const fresh = await import('../App');
    cleanup();
    render(<fresh.App />);

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });
});
