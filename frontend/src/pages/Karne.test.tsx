import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { KarneResponse } from '../api/types';
import {
  FINANCE_ME,
  KARNE_EMPTY,
  KARNE_MONTH,
  KARNE_MONTH_URL,
  KARNE_NO_RESULT,
  KARNE_QUARTER,
  KARNE_QUARTER_URL,
  KARNE_YEAR,
  KARNE_V2_NEGATIVE,
  KARNE_V2_NONE_OVERDUE,
  KARNE_V2_NO_EXPENSE,
  KARNE_V2_NO_MOVEMENT,
  KARNE_V2_SALES,
  KARNE_YEAR_URL,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  deferred,
  json,
  mockFetch,
  problem,
  renderApp,
} from '../test/helpers';

function card(label: string): HTMLElement {
  const element = screen.getByText(label, { selector: '.lbl' }).closest('.card, .soonc');
  if (!(element instanceof HTMLElement)) throw new Error(`card ${label} not found`);
  return element;
}

async function pickPeriod(user: ReturnType<typeof userEvent.setup>, label: string) {
  await user.click(screen.getByRole('button', { name: /^Dönem:/ }));
  await user.click(screen.getByRole('option', { name: new RegExp(label) }));
}

const routes = (karne: KarneResponse = KARNE_QUARTER, me = OWNER_ME) => ({
  'GET /api/me': () => json(200, me),
  [KARNE_QUARTER_URL]: () => json(200, karne),
});

describe('Karne', () => {
  it('AC1_open_card_shows_api_figures_and_taslaklar_hariç', async () => {
    const user = userEvent.setup();
    mockFetch({
      ...routes(),
      [KARNE_MONTH_URL]: () => json(200, KARNE_MONTH),
      [KARNE_YEAR_URL]: () => json(200, KARNE_YEAR),
    });
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
    const open = card('Açık teklif hattı');
    expect(within(open).getByText('₺2,14M')).toBeInTheDocument();
    expect(within(open).getByText('6 açık teklif · taslaklar hariç')).toBeInTheDocument();

    // The open pipeline is today's state: it reads the same under every period.
    for (const label of ['Bu ay', 'Bu yıl']) {
      await pickPeriod(user, label);
      await screen.findByRole('heading', { level: 1, name: label === 'Bu ay' ? 'Aralık 2026' : '2026 yılı' });
      expect(within(card('Açık teklif hattı')).getByText('₺2,14M')).toBeInTheDocument();
      expect(within(card('Açık teklif hattı')).getByText('6 açık teklif · taslaklar hariç')).toBeInTheDocument();
    }
  });

  it('AC3_cards_per_period', async () => {
    const user = userEvent.setup();
    mockFetch({
      ...routes(),
      [KARNE_MONTH_URL]: () => json(200, KARNE_MONTH),
      [KARNE_YEAR_URL]: () => json(200, KARNE_YEAR),
    });
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    expect(within(card('Kazanılan')).getByText('₺1,27M')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('4 teklif')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('₺872K')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('3 kaybedilen · 1 vazgeçilen ₺120K')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('%57')).toBeInTheDocument();

    await pickPeriod(user, 'Bu ay');
    await screen.findByRole('heading', { level: 1, name: 'Aralık 2026' });
    expect(within(card('Kazanılan')).getByText('₺450K')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('1 teklif')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('₺310K')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('1 kaybedilen · 0 vazgeçilen ₺0')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('%50')).toBeInTheDocument();

    await pickPeriod(user, 'Bu yıl');
    await screen.findByRole('heading', { level: 1, name: '2026 yılı' });
    expect(within(card('Kazanılan')).getByText('₺3,06M')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('11 teklif')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('₺2,64M')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('8 kaybedilen · 3 vazgeçilen ₺410K')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('%58')).toBeInTheDocument();
  });

  it('AC4_win_rate_dash_when_no_quote_concluded', async () => {
    mockFetch(routes({ ...KARNE_NO_RESULT, period: KARNE_QUARTER.period }));
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    const rate = card('Kazanma oranı');
    expect(within(rate).getByText('—')).toBeInTheDocument();
    expect(within(rate).getByText('sonuçlanan teklif yok')).toBeInTheDocument();
    expect(rate).not.toHaveTextContent('%');
    expect(within(card('Kazanılan')).getByText('₺0')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('0 teklif')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('0 kaybedilen · 0 vazgeçilen ₺0')).toBeInTheDocument();
  });

  it('AC5_default_is_quarter_heading_and_range', async () => {
    const fetchMock = mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
    expect(screen.getByText('01.10.2026 – 31.12.2026 · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    const chip = screen.getByRole('button', { name: /^Dönem:/ });
    expect(chip).toHaveTextContent('Dönem: Bu çeyrek');
    const karneCalls = fetchMock.mock.calls
      .map((call) => call[0] as string)
      .filter((url) => url.includes('/api/scorecard'));
    expect(karneCalls).toEqual(['/api/scorecard/karne?period=quarter']);
  });

  it('AC6_chart_shows_twelve_months_of_won_amounts_with_no_target', async () => {
    mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    const chart = await screen.findByRole('img', { name: 'Kazanılan tutar, aylık' });
    expect(chart.querySelectorAll('rect[data-series="actual"]')).toHaveLength(12); // every month has come: a ₺0 month keeps a bar of height 0
    expect(chart.querySelectorAll('rect[data-series="target"]')).toHaveLength(0);
    expect(screen.getByText('Kazanılan tutar — 2026, aylık', { selector: '.ch' })).toBeInTheDocument();
    expect(screen.queryByText('Hedef')).not.toBeInTheDocument();
  });

  it('AC6_chart_empty_message_when_no_won_in_year', async () => {
    mockFetch(routes({ ...KARNE_NO_RESULT, period: KARNE_QUARTER.period }));
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Bu yıl kazanılan teklif yok' })).toBeInTheDocument();
    expect(screen.getByText('Bir teklif kazanıldı olarak kapatıldığında grafik dolar.')).toBeInTheDocument();
    expect(screen.queryByRole('img', { name: 'Kazanılan tutar, aylık' })).not.toBeInTheDocument();
  });

  it('AC9_band_first_row_two_cards_no_yakinda', async () => {
    // Spec 0016 (R5) replaces AC11_hedefe_gore_durum_stays_soon_with_new_line: the "Yakında" card is gone; the band sits first under the
    // Dönem chip and the third row keeps Gelir − gider and Geciken tahsilat.
    mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    const band = screen.getByRole('region', { name: 'Hedefe göre durum' });
    const chip = screen.getByRole('button', { name: /^Dönem:/ });
    expect(chip.compareDocumentPosition(band) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(band.compareDocumentPosition(card('Açık teklif hattı')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(band).toHaveTextContent('Bu çeyrek hedefi → tahsil edilen');
    expect(band).toHaveTextContent('₺900K→₺680K');
    expect(band).toHaveTextContent('%76');
    expect(document.querySelector('.soonrow')?.children).toHaveLength(2);
    expect(screen.queryByText('YAKINDA')).not.toBeInTheDocument();
    expect(screen.queryByText('Yakında')).not.toBeInTheDocument();
    expect(document.querySelector('.soonc')).toBeNull();
  });

  it('AC9_band_follows_the_period_in_the_one_request', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({ ...routes(), [KARNE_MONTH_URL]: () => json(200, KARNE_MONTH) });
    renderApp('/karne', { signedIn: true });
    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });

    await pickPeriod(user, 'Bu ay');

    await screen.findByRole('heading', { level: 1, name: 'Aralık 2026' });
    const band = screen.getByRole('region', { name: 'Hedefe göre durum' });
    expect(band).toHaveTextContent('Aralık hedefi → tahsil edilen');
    expect(band).toHaveTextContent('₺320K→₺30K');
    expect(band).not.toHaveTextContent('hedef dönem içinde değişti');
    expect(fetchMock.mock.calls.map((call) => String(call[0])).filter((url) => url.includes('/api/scorecard'))).toEqual(
      ['/api/scorecard/karne?period=quarter', '/api/scorecard/karne?period=month'],
    );
  });

  it('AC7_renders_inconsistent_response_as_given', async () => {
    const inconsistent: KarneResponse = {
      ...KARNE_QUARTER,
      open: {
        count: 9,
        amount: 1000000,
        expiredCount: 7,
        aging: [
          { bucket: '0-30', count: 1, amount: 111000 },
          { bucket: '31-60', count: 1, amount: 222000 },
          { bucket: '61+', count: 1, amount: 333000 },
        ],
      },
      won: { count: 2, amount: 500000 },
      lost: { count: 5, amount: 100000 },
      winRatePercent: 90,
    };
    mockFetch(routes(inconsistent));
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    expect(within(card('Açık teklif hattı')).getByText('9 açık teklif · taslaklar hariç')).toBeInTheDocument();
    expect(within(card('Açık teklif hattı')).getByText('₺1,00M')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('%90')).toBeInTheDocument();
    const aging = document.querySelector('.age') as HTMLElement;
    expect(within(aging).getByText('₺111.000')).toBeInTheDocument();
    expect(within(aging).getByText('₺222.000')).toBeInTheDocument();
    expect(within(aging).getByText('₺333.000')).toBeInTheDocument();
    expect(aging.textContent).toMatch(/7\s*süresi geçti/);
    // The chart shows the year's months as sent, not re-summed to the won card.
    expect(within(card('Kazanılan')).getByText('₺500K')).toBeInTheDocument();
  });

  it('AC7_one_request_per_period', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      ...routes(),
      [KARNE_MONTH_URL]: () => json(200, KARNE_MONTH),
      [KARNE_YEAR_URL]: () => json(200, KARNE_YEAR),
    });
    renderApp('/karne', { signedIn: true });
    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });

    await pickPeriod(user, 'Bu ay');
    await screen.findByRole('heading', { level: 1, name: 'Aralık 2026' });
    await pickPeriod(user, 'Bu yıl');
    await screen.findByRole('heading', { level: 1, name: '2026 yılı' });

    const urls = fetchMock.mock.calls.map((call) => call[0] as string);
    expect(urls.filter((url) => url.startsWith('/api/scorecard'))).toEqual([
      '/api/scorecard/karne?period=quarter',
      '/api/scorecard/karne?period=month',
      '/api/scorecard/karne?period=year',
    ]);
    expect(urls.filter((url) => !url.startsWith('/api/scorecard'))).toEqual(['/api/me']); // nothing else is asked for
  });

  it('AC9_viewer_sees_owner_figures_and_no_write_action', async () => {
    mockFetch(routes(KARNE_QUARTER, VIEWER_ME));
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    expect(within(card('Açık teklif hattı')).getByText('₺2,14M')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('₺1,27M')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('%57')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: 'Kazanılan tutar, aylık' })).toBeInTheDocument();
    const main = screen.getByRole('main');
    expect(
      within(main)
        .getAllByRole('button')
        .map((button) => button.textContent),
    ).toEqual(['Dönem: Bu çeyrek ▾']);
    expect(screen.queryByRole('button', { name: /Teklif Hattı'na git/ })).not.toBeInTheDocument();
  });

  it('AC10_money_formats_523500_and_2_14M_and_missing_dash', async () => {
    const money: KarneResponse = {
      ...KARNE_QUARTER,
      open: {
        ...KARNE_QUARTER.open,
        aging: [
          { bucket: '0-30', count: 2, amount: 523500.3 },
          { bucket: '31-60', count: 0, amount: 0 },
          { bucket: '61+', count: 1, amount: 999.5 },
        ],
      },
      winRatePercent: null,
      year: {
        ...KARNE_QUARTER.year,
        months: KARNE_QUARTER.year.months.map((m) => (m.month === 12 ? { ...m, wonAmount: null } : m)),
      },
    };
    const user = userEvent.setup();
    mockFetch(routes(money));
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' });
    expect(within(card('Açık teklif hattı')).getByText('₺2,14M')).toBeInTheDocument();
    const aging = within(document.querySelector('.age') as HTMLElement);
    expect(aging.getByText('₺523.500')).toBeInTheDocument();
    expect(aging.getByText('₺0')).toBeInTheDocument();
    expect(aging.getByText('₺1.000')).toBeInTheDocument(); // 999,50 → halves away from zero
    expect(within(card('Kazanma oranı')).getByText('—')).toBeInTheDocument();

    // A month that has not come yet is a dash in the chart's table.
    await user.click(screen.getByText('Tablo olarak göster'));
    const table = screen.getByRole('table', { name: 'Kazanılan tutar — 2026, aylık' });
    const december = within(table).getByText('Aralık').closest('tr') as HTMLElement;
    expect(within(december).getByText('—')).toBeInTheDocument();
  });

  // Spec 0016 (R5): the "soon cards" part of AC12_loading_shows_the_skeleton_chip_and_soon_cards_until_the_api_answers is replaced by the
  // dark band skeleton.
  it('AC12_loading_shows_the_skeleton_chip_and_the_band_skeleton_until_the_api_answers', async () => {
    const pending = deferred<Response>();
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME), [KARNE_QUARTER_URL]: () => pending.promise });
    renderApp('/karne', { signedIn: true });

    // Plan 0017 A-7: the page mounts once /api/me has answered (review R-6); the Karne API is still pending here.
    expect(await screen.findByRole('status')).toHaveTextContent('Karne yükleniyor');
    expect(screen.getByRole('navigation', { name: 'Ana menü' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Dönem:/ })).toBeInTheDocument();
    expect(document.querySelectorAll('.sk').length).toBeGreaterThan(0);
    expect(document.querySelectorAll('[aria-busy="true"]').length).toBeGreaterThan(0);
    const band = screen.getByRole('region', { name: 'Hedefe göre durum' });
    expect(band).toHaveAttribute('aria-busy', 'true');
    expect(band.querySelectorAll('.sk').length).toBeGreaterThan(0);
    expect(screen.queryByText('₺2,14M')).not.toBeInTheDocument();

    pending.resolve(json(200, KARNE_QUARTER));
    expect(await screen.findByText('₺2,14M')).toBeInTheDocument();
    expect(document.querySelectorAll('.sk')).toHaveLength(0);
  });

  it('AC12_loading_returns_while_the_period_changes', async () => {
    const user = userEvent.setup();
    const pending = deferred<Response>();
    mockFetch({ ...routes(), [KARNE_MONTH_URL]: () => pending.promise });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');

    await pickPeriod(user, 'Bu ay');

    expect(screen.getByRole('status')).toHaveTextContent('Karne yükleniyor');
    expect(screen.queryByText('₺2,14M')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Dönem:/ })).toHaveTextContent('Dönem: Bu ay');
    expect(document.querySelectorAll('.sk').length).toBeGreaterThan(0);

    pending.resolve(json(200, KARNE_MONTH));
    expect(await screen.findByRole('heading', { level: 1, name: 'Aralık 2026' })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  // Spec 0016 (R5): the "soon cards" part of AC12_empty_state_has_heroes_without_figures_the_message_and_soon_cards is replaced by the band,
  // which shows on Karne Boş (targets and collections exist without quotes).
  it('AC12_empty_state_has_heroes_without_figures_the_message_and_the_band', async () => {
    mockFetch(routes(KARNE_EMPTY));
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Karne henüz boş' })).toBeInTheDocument();
    expect(screen.getByText('İlk teklifi açtığında kartlar dolmaya başlar.')).toBeInTheDocument();
    expect(screen.getAllByText('henüz teklif yok')).toHaveLength(4);
    expect(screen.getAllByText('—')).toHaveLength(4);
    expect(screen.getByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Hedefe göre durum' })).toHaveTextContent('₺900K→₺0');
    expect(screen.queryByRole('img', { name: /aylık/ })).not.toBeInTheDocument();
  });

  it.each([
    ['Owner', OWNER_ME, true],
    ['Sales', SALES_ME, true],
    ['Finance', FINANCE_ME, false],
    ['Viewer', VIEWER_ME, false],
  ])('AC12_empty_state_action_only_for_owner_and_sales_%s', async (_role, me, hasAction) => {
    mockFetch({
      ...routes(KARNE_EMPTY, me),
      'GET /api/quotes?status=open&pageIndex=0': () =>
        json(200, {
          items: [],
          index: 0,
          size: 50,
          count: 0,
          pages: 0,
          hasPrevious: false,
          hasNext: false,
          totalAmount: 0,
        }),
      'GET /api/quotes/responsibles': () => json(200, []),
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    await screen.findByRole('heading', { name: 'Karne henüz boş' });
    await screen.findByText(me.userName, { exact: false });
    const action = screen.queryByRole('button', { name: "Teklif Hattı'na git" });
    if (!hasAction) {
      expect(action).not.toBeInTheDocument();
      return;
    }
    await user.click(action as HTMLElement);
    expect(window.location.pathname).toBe('/teklifler');
  });

  it('AC12_no_result_in_period_keeps_every_card_with_zero_figures', async () => {
    const user = userEvent.setup();
    mockFetch({ ...routes(), [KARNE_MONTH_URL]: () => json(200, KARNE_NO_RESULT) });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');

    await pickPeriod(user, 'Bu ay');

    expect(await screen.findByRole('heading', { level: 1, name: 'Ocak 2027' })).toBeInTheDocument();
    expect(screen.getByText('01.01.2027 – 31.01.2027 · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(within(card('Kazanılan')).getByText('₺0')).toBeInTheDocument();
    expect(within(card('Kaybedilen / Vazgeçilen')).getByText('₺0')).toBeInTheDocument();
    expect(within(card('Kazanma oranı')).getByText('—')).toBeInTheDocument();
    expect(within(card('Açık teklif hattı')).getByText('₺2,14M')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Karne henüz boş' })).not.toBeInTheDocument();
  });

  it.each([
    ['a 5xx response', () => problem(500, 'NpgsqlException: connection refused')],
    ['a network failure', () => Promise.reject(new TypeError('Failed to fetch'))],
  ])('AC12_error_on_%s_shows_plain_message_chip_and_retry', async (_case, failure) => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [KARNE_QUARTER_URL]: [failure, () => json(200, KARNE_QUARTER)],
    });
    const user = userEvent.setup();
    renderApp('/karne', { signedIn: true });

    const alert = await screen.findByRole('alert');
    expect(within(alert).getByRole('heading', { name: 'Karne şu an yüklenemedi' })).toBeInTheDocument();
    expect(alert).toHaveTextContent('Biraz sonra yeniden dene.');
    expect(screen.queryByText(/500|Npgsql|Failed to fetch|Exception/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Dönem:/ })).toBeInTheDocument(); // the chip keeps working
    expect(screen.getByRole('heading', { level: 1, name: 'Bu çeyrek' })).toBeInTheDocument();

    await user.click(within(alert).getByRole('button', { name: 'Yeniden dene' }));

    expect(await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.filter((call) => String(call[0]).includes('/api/scorecard'))).toHaveLength(2);
  });

  it('AC12_error_after_a_period_change_keeps_the_new_chip_value', async () => {
    const user = userEvent.setup();
    mockFetch({ ...routes(), [KARNE_YEAR_URL]: () => problem(500, 'boom') });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');

    await pickPeriod(user, 'Bu yıl');

    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Dönem:/ })).toHaveTextContent('Dönem: Bu yıl');
  });

  it('AC12_period_chip_keyboard_path_arrows_move_enter_selects_escape_closes', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      ...routes(),
      [KARNE_YEAR_URL]: () => json(200, KARNE_YEAR),
      [KARNE_MONTH_URL]: () => json(200, KARNE_MONTH),
    });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');

    const chip = screen.getByRole('button', { name: /^Dönem:/ });
    expect(chip).toHaveAttribute('aria-haspopup', 'listbox');
    chip.focus();
    await user.keyboard('{ArrowDown}');
    const list = screen.getByRole('listbox', { name: 'Dönem' });
    expect(list).toHaveFocus();
    expect(
      within(list)
        .getAllByRole('option')
        .map((option) => option.textContent?.replace('✓ ', '')),
    ).toEqual(['Bu ay', 'Bu çeyrek', 'Bu yıl']);

    // Escape closes without a change and without a request.
    await user.keyboard('{ArrowDown}{Escape}');
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    expect(chip).toHaveFocus();
    expect(chip).toHaveTextContent('Dönem: Bu çeyrek');
    expect(fetchMock.mock.calls.filter((call) => String(call[0]).includes('/api/scorecard'))).toHaveLength(1);

    // Arrow to "Bu yıl", Enter selects it.
    await user.keyboard('{ArrowDown}{ArrowDown}{Enter}');
    await screen.findByRole('heading', { level: 1, name: '2026 yılı' });
    expect(screen.getByRole('button', { name: /^Dönem:/ })).toHaveTextContent('Dönem: Bu yıl');
    await waitFor(() => expect(screen.getByRole('button', { name: /^Dönem:/ })).toHaveFocus());
  });

  it('AC12_phone_layout_is_one_column', () => {
    const css = readFileSync(resolve(process.cwd(), 'src/pages/karne/karne.css'), 'utf8');
    const phone = css.match(/@media \(max-width: 760px\)\s*\{([\s\S]*?)\n\}/)?.[1] ?? '';
    expect(phone).toMatch(/\.row2[^{]*\{[^}]*grid-template-columns:\s*minmax\(0,\s*1fr\)/);
    expect(phone).toMatch(/\.soonrow[^{]*\{[^}]*grid-template-columns:\s*minmax\(0,\s*1fr\)/);
  });

  it('PB3_karne_empty_keeps_the_centred_card_with_plus', async () => {
    mockFetch(routes(KARNE_EMPTY));
    renderApp('/karne', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'Karne henüz boş' })).closest('.state') as HTMLElement;
    expect(card).not.toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toHaveTextContent('+');
  });
  it('AC6_period_change_keeps_overdue_card', async () => {
    const user = userEvent.setup();
    mockFetch({
      ...routes(),
      [KARNE_MONTH_URL]: () => json(200, { ...KARNE_V2_NEGATIVE }),
      [KARNE_YEAR_URL]: () => json(200, KARNE_YEAR),
    });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');
    expect(within(card('Gelir − gider')).getByText('₺319K')).toBeInTheDocument();

    await pickPeriod(user, 'Bu ay');

    await screen.findByRole('heading', { level: 1, name: 'Aralık 2026' });
    expect(within(card('Gelir − gider')).getByText('Gider, tahsilatı aştı')).toBeInTheDocument();
    expect(within(card('Geciken tahsilat')).getByText('₺342K')).toBeInTheDocument();
  });

  it('AC9_viewer_sees_owner_figures', async () => {
    mockFetch(routes(KARNE_QUARTER, VIEWER_ME));
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    expect(within(card('Gelir − gider')).getByText('₺319K')).toBeInTheDocument();
    expect(within(card('Geciken tahsilat')).getByText('₺342K')).toBeInTheDocument();
    expect(screen.queryByText('Senin işlerin')).not.toBeInTheDocument();
  });

  it('AC9_sales_sees_scoped_overdue_and_no_cash_flow_card', async () => {
    mockFetch(routes(KARNE_V2_SALES, SALES_ME));
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    expect(screen.queryByText('Gelir − gider', { selector: '.lbl' })).not.toBeInTheDocument();
    const overdue = card('Geciken tahsilat');
    expect(within(overdue).getByText('Senin işlerin')).toBeInTheDocument();
    expect(within(overdue).getByText('₺180K')).toBeInTheDocument();
    // Spec 0016: the row no longer carries the "Yakında" card (was 2 children with it); Sales gets no band either.
    expect(document.querySelectorAll('.soonrow > *')).toHaveLength(1);
    expect(screen.queryByRole('region', { name: 'Hedefe göre durum' })).not.toBeInTheDocument();
  });

  it('AC11_renders_inconsistent_cash_flow_as_given', async () => {
    mockFetch(routes({ ...KARNE_QUARTER, cashFlow: { collected: 100, paidExpenses: 40, result: 999, note: null } }));
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    const cash = card('Gelir − gider');
    expect(within(cash).getByText('₺999')).toBeInTheDocument();
    expect(cash).toHaveTextContent('Tahsil edilen₺100');
    expect(cash).toHaveTextContent('Ödenen gider₺40');
  });

  it('AC11_both_cards_from_one_request', async () => {
    const fetchMock = mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    expect(card('Gelir − gider')).toBeInTheDocument();
    expect(card('Geciken tahsilat')).toBeInTheDocument();
    expect(fetchMock.mock.calls.filter((call) => String(call[0]).includes('/api/scorecard'))).toHaveLength(1);
  });

  // Spec 0016 (R5) replaces AC12_row_order_and_soon_card: the row has exactly the two cards.
  it('AC12_row_order_two_cards', async () => {
    mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    const labels = Array.from(document.querySelectorAll('.soonrow > * .lbl')).map((label) =>
      label.firstChild?.textContent?.trim(),
    );
    expect(labels).toEqual(['Gelir − gider', 'Geciken tahsilat']);
    expect(document.querySelector('.soonrow')?.children).toHaveLength(2);
  });

  it('AC13_states_none_overdue_no_expense_no_movement', async () => {
    for (const [karne, text] of [
      [KARNE_V2_NONE_OVERDUE, 'Geciken fatura yok'],
      [KARNE_V2_NO_EXPENSE, 'Henüz gider girilmedi — sonuç yalnız tahsilattır'],
      [KARNE_V2_NO_MOVEMENT, 'Bu dönemde tahsilat ve ödeme yok'],
    ] as const) {
      mockFetch(routes(karne));
      const view = renderApp('/karne', { signedIn: true });
      await screen.findByText('₺2,14M');
      expect(screen.getByText(text)).toBeInTheDocument();
      view.unmount();
    }
  });

  it('AC13_negative_result_is_read_as_eksi', async () => {
    mockFetch(routes(KARNE_V2_NEGATIVE));
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    const cash = card('Gelir − gider');
    expect(cash.querySelector('.fig')).not.toHaveClass('red');
    expect(cash.querySelector('.sr-only')).toHaveTextContent('eksi');
    expect(cash.querySelector('.fig')).toHaveTextContent('−eksi ₺120K');
  });

  it('AC13_loading_shows_two_skeleton_cards_also_on_period_change', async () => {
    const user = userEvent.setup();
    const pending = deferred<Response>();
    mockFetch({ ...routes(), [KARNE_YEAR_URL]: () => pending.promise });
    renderApp('/karne', { signedIn: true });
    await screen.findByText('₺2,14M');

    await pickPeriod(user, 'Bu yıl');

    expect(await screen.findByText('Karne yükleniyor')).toBeInTheDocument();
    const skeletons = document.querySelectorAll('.soonrow .card[aria-busy="true"]');
    expect(skeletons).toHaveLength(2);
    // V1-11: three bars per card, as in the mockup.
    skeletons.forEach((skeleton) => expect(skeleton.querySelectorAll('.sk')).toHaveLength(3));
    // Spec 0016: no "Yakında" card beside them any more (was 1).
    expect(document.querySelectorAll('.soonrow .soonc')).toHaveLength(0);
    pending.resolve(json(200, KARNE_YEAR));
    await screen.findByRole('heading', { level: 1, name: '2026 yılı' });
  });

  // Spec 0016 (R5) replaces AC13_error_keeps_only_the_hedefe_card_without_figures: on the error state there is no band and no card.
  it('AC10_error_no_band', async () => {
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME), [KARNE_QUARTER_URL]: () => problem(500, 'boom') });
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(screen.queryByText('Gelir − gider', { selector: '.lbl' })).not.toBeInTheDocument();
    expect(screen.queryByText('Geciken tahsilat', { selector: '.lbl' })).not.toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Hedefe göre durum' })).not.toBeInTheDocument();
    expect(document.querySelector('.soonrow')).toBeNull();
    expect(document.querySelector('.soonc')).toBeNull();
  });

  it('AC13_empty_karne_still_shows_both_cards_with_their_figures', async () => {
    mockFetch(
      routes({ ...KARNE_EMPTY, cashFlow: { collected: 0, paidExpenses: 4200, result: -4200, note: 'NEGATIVE' } }),
    );
    renderApp('/karne', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Karne henüz boş' })).toBeInTheDocument();
    expect(within(card('Gelir − gider')).getByText('Gider, tahsilatı aştı')).toBeInTheDocument();
    expect(card('Geciken tahsilat')).toBeInTheDocument();
  });

  it('AC13_cards_have_no_links_or_buttons', async () => {
    mockFetch(routes());
    renderApp('/karne', { signedIn: true });

    await screen.findByText('₺2,14M');
    expect(card('Gelir − gider').querySelector('a, button')).toBeNull();
    expect(card('Geciken tahsilat').querySelector('a, button')).toBeNull();
  });
});
