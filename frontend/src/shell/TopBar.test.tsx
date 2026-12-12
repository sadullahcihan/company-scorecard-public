import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { KARNE_QUARTER, OWNER_ME, VIEWER_ME, json, mockFetch, renderApp } from '../test/helpers';

// Spec 0017, requirement 1: the name and avatar are one "Hesabım" link for every role; Çıkış stays.
describe('TopBar', () => {
  it('AC1_hesabim_link_name_and_current', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const link = await screen.findByRole('link', { name: 'Selim Boreas (Kurum Sahibi) — Hesabım' });
    expect(link).toHaveAttribute('href', '/hesabim');
    expect(link).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('button', { name: 'Çıkış' })).toBeInTheDocument();

    await user.click(link);
    expect(window.location.pathname).toBe('/hesabim');
    const current = await screen.findByRole('link', { name: 'Selim Boreas (Kurum Sahibi) — Hesabım' });
    expect(current).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('banner')).toHaveTextContent('Hesabım');
    expect(
      within(screen.getByRole('navigation', { name: 'Ana menü' })).queryByRole('link', { current: 'page' }),
    ).toBeNull();
  });

  it('AC1_every_role_has_the_link', async () => {
    mockFetch({ 'GET /api/me': () => json(200, VIEWER_ME) });
    renderApp('/hesabim', { signedIn: true });
    expect(await screen.findByRole('link', { name: 'Ayşe Demir (Görüntüleyici) — Hesabım' })).toBeInTheDocument();
  });
});
