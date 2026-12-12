import { act, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it, vi } from 'vitest';
import { KARNE_QUARTER, OWNER_ME, SALES_ME, json, mockFetch, renderApp } from '../test/helpers';
import { APP_VERSION } from '../version';
import { NARROW_QUERY } from './useNarrow';

// Spec 0018, CB-1..CB-3 and PB-1: the phone header. The test setup answers matchMedia as "desktop"; these tests switch the width.
const styles = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8');

function stubWidth(initiallyNarrow: boolean) {
  let narrow = initiallyNarrow;
  const listeners = new Set<() => void>();
  const list = {
    get matches() {
      return narrow;
    },
    media: NARROW_QUERY,
    onchange: null,
    addEventListener: (_type: string, listener: () => void) => listeners.add(listener),
    removeEventListener: (_type: string, listener: () => void) => listeners.delete(listener),
    addListener: () => undefined,
    removeListener: () => undefined,
    dispatchEvent: () => false,
  };
  vi.stubGlobal('matchMedia', (query: string) =>
    query === NARROW_QUERY
      ? list
      : { ...list, matches: query.includes('prefers-reduced-motion: reduce'), media: query },
  );
  return {
    set(value: boolean) {
      narrow = value;
      act(() => listeners.forEach((listener) => listener()));
    },
  };
}

const LINKS = ['Karne', 'Teklif Hattı', 'İşler ve Gelir', 'Giderler', 'Hedefler', 'Ayarlar'];

function karne(me = OWNER_ME) {
  mockFetch({
    'GET /api/me': () => json(200, me),
    'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
  });
}

async function openNarrow(me = OWNER_ME, path = '/karne') {
  stubWidth(true);
  karne(me);
  renderApp(path, { signedIn: true });
  return screen.findByRole('button', { name: 'Menü' });
}

describe('phone header (spec 0018)', () => {
  it('PB1_wide_has_rail_and_no_menu_button', async () => {
    karne();
    renderApp('/karne', { signedIn: true });

    const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
    expect(within(nav).getAllByRole('link')).toHaveLength(6);
    expect(screen.queryByRole('button', { name: 'Menü' })).not.toBeInTheDocument();
    expect(screen.getByRole('banner')).toHaveTextContent('Selim Boreas (Kurum Sahibi)');
    expect(document.querySelector('.rail')).not.toBeNull();
  });

  it('CB1_narrow_shows_menu_button_title_avatar_cikis_and_no_rail', async () => {
    await openNarrow();

    const bar = within(screen.getByRole('banner'));
    expect(document.querySelector('.rail')).toBeNull();
    expect(bar.getByRole('button', { name: 'Menü' })).toBeInTheDocument();
    expect(bar.getByText('Karne', { selector: 'strong' })).toBeInTheDocument();
    expect(bar.getByRole('button', { name: 'Çıkış' })).toBeInTheDocument();
    expect(await bar.findByText('SB')).toBeInTheDocument();
    // The name and the role are not in the bar; they live in the (closed) menu.
    // (the closed panel holds the same text in a hidden element, so look for it outside the panel)
    const outsidePanel = bar
      .queryAllByText(/Selim Boreas \(/)
      .filter((element) => element.closest('#phone-menu') === null);
    expect(outsidePanel).toHaveLength(0);
    expect(screen.queryByRole('navigation', { name: 'Ana menü' })).not.toBeInTheDocument();
  });

  it('A9_narrow_avatar_alone_is_the_Hesabim_link_next_to_the_menu_button', async () => {
    await openNarrow();

    const link = await within(screen.getByRole('banner')).findByRole('link', {
      name: 'SB · Hesabım — Selim Boreas (Kurum Sahibi)',
    });
    expect(link).toHaveAttribute('href', '/hesabim');
    expect(link).toHaveTextContent('SB');
    expect(link).not.toHaveTextContent('Selim Boreas');
  });

  it('CB1_menu_button_is_named_menu_and_collapsed', async () => {
    const button = await openNarrow();

    expect(button).toHaveAccessibleName('Menü');
    expect(button).toHaveAttribute('aria-expanded', 'false');
    expect(button).toHaveAttribute('aria-controls', 'phone-menu');
    expect(button).toHaveTextContent('☰');
    expect(document.getElementById('phone-menu')).toHaveAttribute('hidden');
  });

  it('CB1_phone_button_is_at_least_44px', () => {
    const phone = styles.slice(styles.indexOf('@media (max-width: 760px)'));
    const rule = /\.menu-btn\s*\{([^}]*)\}/.exec(phone)?.[1] ?? '';
    expect(rule).toMatch(/width:\s*44px/);
    expect(rule).toMatch(/height:\s*44px/);
    expect(styles).toMatch(/\.out\s*\{[^}]*min-height:\s*44px/);
  });

  it('CB2_open_lists_six_links_in_rail_order_current_marked_name_role_org', async () => {
    const user = userEvent.setup();
    const button = await openNarrow(OWNER_ME, '/giderler');
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME) });
    await user.click(button);

    expect(button).toHaveAttribute('aria-expanded', 'true');
    expect(button).toHaveAccessibleName('Menü');
    expect(button).toHaveTextContent('✕');
    const nav = screen.getByRole('navigation', { name: 'Ana menü' });
    const links = within(nav).getAllByRole('link');
    expect(links.map((link) => link.textContent)).toEqual(LINKS);
    expect(
      links.filter((link) => link.getAttribute('aria-current') === 'page').map((link) => link.textContent),
    ).toEqual(['Giderler']);
    const panel = document.getElementById('phone-menu')!;
    expect(panel).not.toHaveAttribute('hidden');
    // Two lines as the mockup (0018 #2): "Name (Role)" and "Organization · version" (V1-6).
    expect(within(panel).getByText('Selim Boreas (Kurum Sahibi)')).toBeInTheDocument();
    expect(within(panel).getByText('Boreas Mühendislik A.Ş. · Şirket Karnesi ' + APP_VERSION)).toBeInTheDocument();

    await user.click(button);
    expect(button).toHaveAttribute('aria-expanded', 'false');
    expect(button).toHaveTextContent('☰');
  });

  it('CB2_escape_closes_and_returns_focus', async () => {
    const user = userEvent.setup();
    const button = await openNarrow();
    await user.click(button);
    const first = within(screen.getByRole('navigation', { name: 'Ana menü' })).getAllByRole('link')[0]!;
    first.focus();

    await user.keyboard('{Escape}');

    expect(button).toHaveAttribute('aria-expanded', 'false');
    expect(button).toHaveFocus();
    expect(document.getElementById('phone-menu')).toHaveAttribute('hidden');
  });

  it('CB2_link_closes_and_opens_the_page', async () => {
    const user = userEvent.setup();
    const button = await openNarrow();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    await user.click(button);
    await user.click(screen.getByRole('link', { name: 'Ayarlar' }));

    expect(window.location.pathname).toBe('/ayarlar');
    expect(screen.getByRole('button', { name: 'Menü' })).toHaveAttribute('aria-expanded', 'false');
    expect(screen.getByRole('banner')).toHaveTextContent('Ayarlar');
    expect(document.getElementById('phone-menu')).toHaveAttribute('hidden');
    expect(await screen.findByRole('heading', { level: 1, name: 'Ayarlar' })).toBeInTheDocument();
  });

  it('CB2_sales_sees_six_links_and_hedefler_yetki_yok', async () => {
    const user = userEvent.setup();
    const button = await openNarrow(SALES_ME);
    await user.click(button);
    const nav = screen.getByRole('navigation', { name: 'Ana menü' });
    expect(
      within(nav)
        .getAllByRole('link')
        .map((link) => link.textContent),
    ).toEqual(LINKS);

    await user.click(within(nav).getByRole('link', { name: 'Hedefler' }));

    expect(window.location.pathname).toBe('/hedefler');
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Menü' })).toHaveAttribute('aria-expanded', 'false');
  });

  it('CB2_widening_restores_rail_and_closes', async () => {
    const user = userEvent.setup();
    const width = stubWidth(true);
    karne();
    renderApp('/karne', { signedIn: true });
    const button = await screen.findByRole('button', { name: 'Menü' });
    await user.click(button);
    expect(button).toHaveAttribute('aria-expanded', 'true');

    width.set(false);
    expect(screen.queryByRole('button', { name: 'Menü' })).not.toBeInTheDocument();
    expect(document.querySelector('.rail')).not.toBeNull();
    expect(screen.getAllByRole('navigation', { name: 'Ana menü' })).toHaveLength(1);
    expect(document.getElementById('phone-menu')).toBeNull();

    width.set(true);
    const again = await screen.findByRole('button', { name: 'Menü' });
    expect(again).toHaveAttribute('aria-expanded', 'false');
    expect(document.getElementById('phone-menu')).toHaveAttribute('hidden');
    expect(document.querySelector('.rail')).toBeNull();
  });

  it('CB3_tab_order_button_links_hesabim_cikis_main', async () => {
    const user = userEvent.setup();
    const button = await openNarrow();
    await user.click(button);

    const order: string[] = [];
    button.focus();
    order.push(document.activeElement?.getAttribute('aria-label') ?? '');
    for (let step = 0; step < 8; step += 1) {
      await user.tab();
      order.push(document.activeElement?.textContent ?? '');
    }
    expect(order.slice(0, 9)).toEqual(['Menü', ...LINKS, 'SB', 'Çıkış']);
    await user.tab();
    expect(document.activeElement?.closest('main')).not.toBeNull();
  });

  it('CB3_enter_and_space_toggle', async () => {
    const user = userEvent.setup();
    const button = await openNarrow();
    button.focus();

    await user.keyboard('{Enter}');
    expect(button).toHaveAttribute('aria-expanded', 'true');
    await user.keyboard('{Enter}');
    expect(button).toHaveAttribute('aria-expanded', 'false');
    await user.keyboard(' ');
    expect(button).toHaveAttribute('aria-expanded', 'true');
    await user.keyboard(' ');
    expect(button).toHaveAttribute('aria-expanded', 'false');
  });

  it('CB3_one_ana_menu_landmark_open_and_closed', async () => {
    const user = userEvent.setup();
    const button = await openNarrow();

    // Closed: one nav in the DOM, hidden from the accessibility tree.
    expect(document.querySelectorAll('nav[aria-label="Ana menü"]')).toHaveLength(1);
    expect(screen.queryAllByRole('navigation', { name: 'Ana menü' })).toHaveLength(0);
    await user.click(button);
    expect(document.querySelectorAll('nav[aria-label="Ana menü"]')).toHaveLength(1);
    expect(screen.getAllByRole('navigation', { name: 'Ana menü' })).toHaveLength(1);
  });

  it('CB3_focus_rings_are_1d4ed8_on_the_bar_and_93c5fd_on_the_dark_panel', () => {
    expect(styles).toMatch(/--focus:\s*#1d4ed8/);
    expect(styles).toMatch(/--focus-on-dark:\s*#93c5fd/);
    expect(styles).toMatch(/:focus-visible\s*\{[^}]*outline:\s*3px solid var\(--focus\)/);
    expect(/\.phone-menu :focus-visible\s*\{([^}]*)\}/.exec(styles)?.[1]).toContain(
      'outline: 3px solid var(--focus-on-dark)',
    );
  });

  it('V1_1_open_panel_spans_the_full_bar_width_a_negative_margin_alone_does_not_widen_a_flex_item', () => {
    const rule = /\.phone-menu\s*\{([^}]*)\}/.exec(styles)?.[1] ?? '';
    expect(rule).toContain('flex-basis: calc(100% + 32px)');
    expect(rule).toContain('margin: 4px -16px -8px');
  });
});
