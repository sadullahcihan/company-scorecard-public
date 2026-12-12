import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  EMPTY_JOB_LIST,
  EMPTY_QUOTE_LIST,
  FINANCE_ME,
  KARNE_QUARTER,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  json,
  mockFetch,
  renderApp,
} from '../test/helpers';
import { TARGETS_2026 } from '../test/targetsFixtures';
import { APP_VERSION } from '../version';

// Spec 0010 (plan 0010/S7): "Giderler" left the "Yakında" items. Spec 0016 (plan 0016/S7, R5): "Hedefler" became a live link, so the
// last "Yakında" item and its test are gone (the behavior is replaced, spec 0016 Supersedes); the menu order is unchanged.

describe('Nav', () => {
  it('AC6_menu_lists_karne_teklif_hatti_isler_giderler_hedefler_and_ayarlar_in_order', async () => {
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME) });
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    const names = within(nav)
      .getAllByRole('link')
      .map((link) => link.textContent);
    expect(names).toEqual(['Karne', 'Teklif Hattı', 'İşler ve Gelir', 'Giderler', 'Hedefler', 'Ayarlar']);
    expect(within(nav).getByRole('link', { name: 'Karne' })).toHaveAttribute('aria-current', 'page');
    expect(within(nav).queryByText('YAKINDA')).not.toBeInTheDocument();
  });

  // Owner decision 2026-12-11 (plan 0017 A-8): the rail shows the latest version from one shared constant.
  it('A8_rail_shows_the_latest_version', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    renderApp('/karne', { signedIn: true });

    const rail = (await screen.findByRole('navigation', { name: 'Ana menü' })).closest('aside')!;
    expect(APP_VERSION).toBe('v0.10');
    expect(rail).toHaveTextContent('Şirket Karnesi v0.10');
    expect(rail).not.toHaveTextContent('v0.3');
  });

  it.each([
    ['Owner', OWNER_ME],
    ['Sales', SALES_ME],
    ['Finance', FINANCE_ME],
    ['Viewer', VIEWER_ME],
  ])('AC14_hedefler_is_a_link_for_every_role_%s', async (_role, me) => {
    mockFetch({
      'GET /api/me': () => json(200, me),
      'GET /api/targets?year=current': () => json(200, TARGETS_2026),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    const link = within(nav).getByRole('link', { name: 'Hedefler' });
    expect(link).toHaveAttribute('href', '/hedefler');
    expect(link).not.toHaveAttribute('aria-disabled');
    expect(link).not.toHaveTextContent('YAKINDA');
    expect(within(nav).queryByRole('link', { name: /yakında/ })).not.toBeInTheDocument();
    await user.click(link);

    expect(window.location.pathname).toBe('/hedefler');
    expect(within(nav).getByRole('link', { name: 'Hedefler' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('banner')).toHaveTextContent('Hedefler');
  });

  it('AC6_karne_and_ayarlar_navigate_and_mark_the_current_page', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    await user.click(within(nav).getByRole('link', { name: 'Ayarlar' }));

    expect(window.location.pathname).toBe('/ayarlar');
    expect(within(nav).getByRole('link', { name: 'Ayarlar' })).toHaveAttribute('aria-current', 'page');
    expect(within(nav).getByRole('link', { name: 'Karne' })).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('banner')).toHaveTextContent('Ayarlar');
    expect(await screen.findByRole('heading', { level: 1, name: 'Ayarlar' })).toBeInTheDocument();

    await user.click(within(nav).getByRole('link', { name: 'Karne' }));
    expect(window.location.pathname).toBe('/karne');
    expect(await screen.findByRole('heading', { name: '2026 4. çeyrek' })).toBeInTheDocument();
  });

  it('AC11_teklif_hatti_is_a_link_to_teklifler_marked_current', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/quotes?status=open&pageIndex=0': () => json(200, EMPTY_QUOTE_LIST),
      'GET /api/quotes/responsibles': () => json(200, []),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    const link = within(nav).getByRole('link', { name: 'Teklif Hattı' });
    expect(link).toHaveAttribute('href', '/teklifler');
    expect(link).not.toHaveAttribute('aria-disabled');
    await user.click(link);

    expect(window.location.pathname).toBe('/teklifler');
    expect(within(nav).getByRole('link', { name: 'Teklif Hattı' })).toHaveAttribute('aria-current', 'page');
    expect(within(nav).getByRole('link', { name: 'Karne' })).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('banner')).toHaveTextContent('Teklif Hattı');
  });

  it('AC18_giderler_is_a_live_link_without_yakinda', async () => {
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME) });
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    const link = within(nav).getByRole('link', { name: 'Giderler' });
    expect(link).toHaveAttribute('href', '/giderler');
    expect(link).not.toHaveAttribute('aria-disabled');
    expect(link).not.toHaveTextContent('YAKINDA');
    expect(within(nav).queryByRole('link', { name: /Giderler \(yakında/ })).not.toBeInTheDocument();
  });

  it('AC12_isler_ve_gelir_is_a_link_to_isler_marked_current', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/jobs?status=open&pageIndex=0': () => json(200, EMPTY_JOB_LIST),
      'GET /api/quotes/responsibles': () => json(200, []),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    const link = within(nav).getByRole('link', { name: 'İşler ve Gelir' });
    expect(link).toHaveAttribute('href', '/isler');
    expect(link).not.toHaveAttribute('aria-disabled');
    await user.click(link);

    expect(window.location.pathname).toBe('/isler');
    expect(within(nav).getByRole('link', { name: 'İşler ve Gelir' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('banner')).toHaveTextContent('İşler ve Gelir');
  });
});
