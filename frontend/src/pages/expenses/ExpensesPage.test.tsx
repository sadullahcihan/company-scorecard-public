import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { EXPENSE_CATEGORIES_PATH, EXPENSE_JOBS_PATH, expenseListPath } from '../../api/expenses';
import {
  FINANCE_ME,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  deferred,
  json,
  mockFetch,
  renderApp,
  useFakeDebounceClock,
  type Handler,
} from '../../test/helpers';
import {
  E_PLC,
  EXPENSE_CATEGORIES,
  EXPENSE_JOBS,
  EXPENSE_LIST_EMPTY,
  EXPENSE_LIST_MONTH,
  EXPENSE_LIST_OVERDUE_YEAR,
  EXPENSE_LIST_SALES,
  EXPENSE_MONTH_URL,
  EXPENSE_YEAR_OVERDUE_URL,
  MONTH_ITEMS,
  MONTH_TOTALS,
  expenseList,
} from '../../test/expenseFixtures';

const baseRoutes = (me: unknown = OWNER_ME, extra: Record<string, Handler | Handler[]> = {}) => ({
  'GET /api/me': () => json(200, me),
  [`GET ${EXPENSE_CATEGORIES_PATH}`]: () => json(200, EXPENSE_CATEGORIES),
  [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS),
  ...extra,
});

const listUrl = (overrides: Partial<Parameters<typeof expenseListPath>[0]> = {}) =>
  `GET ${expenseListPath({ period: 'month', categoryId: '', payment: 'all', jobId: '', search: '', pageIndex: 0, ...overrides })}`;

describe('ExpensesPage', () => {
  it('AC18_route_renders_page', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: 'Giderler — Aralık 2026' })).toBeInTheDocument();
    expect(screen.getByRole('banner')).toHaveTextContent('Giderler');
    expect(window.location.pathname).toBe('/giderler');
  });

  it('AC8_loading_skeleton', async () => {
    const list = deferred<Response>();
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => list.promise });
    renderApp('/giderler', { signedIn: true });

    // The shell and the filter bar are drawn at once; heading, strip, table and panels are placeholders.
    expect(await screen.findByRole('button', { name: /Dönem:/ })).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toBeInTheDocument();
    expect(screen.getByText('Giderler yükleniyor')).toBeInTheDocument();
    expect(screen.getByText('Tablo yükleniyor')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Özet' })).not.toBeInTheDocument();
    expect(screen.queryByText(/₺/)).not.toBeInTheDocument();
    expect(screen.queryByText(/KDV hariç/)).not.toBeInTheDocument();

    list.resolve(json(200, EXPENSE_LIST_EMPTY));
  });

  it('AC6_heading_names_period_and_range', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: 'Giderler — Aralık 2026' })).toBeInTheDocument();
    expect(screen.getByText('01.12.2026 – 31.12.2026 · 6 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
  });

  it('AC6_tumu_has_no_date_range_and_shows_the_year_in_rows', async () => {
    const all = expenseList(MONTH_ITEMS.slice(0, 1), { ...MONTH_TOTALS, count: 1 }, 'all');
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ period: 'all' })]: () => json(200, all),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /Dönem:/ }));
    await user.click(screen.getByRole('option', { name: 'Tümü' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Giderler — Tüm zamanlar' })).toBeInTheDocument();
    expect(screen.getByText('1 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(within(screen.getByRole('table', { name: 'Giderler' })).getByText('06.12.2026')).toBeInTheDocument();
  });

  it('AC1_filled_list_shows_rows_with_genel_job_amount_and_payment_pills', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    const table = await screen.findByRole('table', { name: 'Giderler' });
    const rows = within(table).getAllByRole('row').slice(1);
    expect(rows).toHaveLength(6);
    expect(rows[0]).toHaveTextContent('06.12');
    expect(rows[0]).toHaveTextContent('Muhasebe ve ofis giderleri');
    expect(rows[0]).toHaveTextContent('Ekin Mali Müşavirlik · Genel gider');
    expect(rows[0]).toHaveTextContent('Genel');
    expect(rows[0]).toHaveTextContent('₺12.500');
    expect(rows[0]).toHaveTextContent('ÖDENECEK');
    expect(rows[0]).toHaveTextContent('vade 15.12.2026');
    expect(rows[3]).toHaveTextContent('İŞ-014');
    expect(rows[3]).toHaveTextContent('Kontrol Paneli Yenileme');
    expect(rows[3]).toHaveTextContent('₺148.250,50');
    expect(rows[3]).toHaveTextContent('GECİKTİ');
    expect(rows[3]).toHaveTextContent('vade 05.12.2026 · 2 gün geçti');
    expect(rows[2]).toHaveTextContent('ÖDENDİ');
    expect(rows[2]).toHaveTextContent('ödeme 04.12.2026');
    expect(rows[5]).toHaveTextContent('Aralık maaş ve SGK');
    expect(rows[5]).toHaveTextContent('Personel');
  });

  it('AC7_renders_inconsistent_totals_as_given', async () => {
    // The API's figures do not add up on purpose: the screen shows them as sent and computes nothing.
    const odd = expenseList(MONTH_ITEMS, {
      ...MONTH_TOTALS,
      count: 41,
      total: 1000,
      paid: 111,
      toPay: 222,
      overdueAmount: 333.5,
      overdueCount: 7,
      byCategory: [{ categoryId: 'c-personel', name: 'Personel', count: 41, amount: 999 }],
    });
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, odd) });
    renderApp('/giderler', { signedIn: true });

    const strip = await screen.findByRole('region', { name: 'Özet' });
    expect(within(strip).getByText('Toplam gider').nextSibling).toHaveTextContent('₺1.000');
    expect(within(strip).getByText('Ödendi').nextSibling).toHaveTextContent('₺111');
    expect(within(strip).getByText('Ödenecek').nextSibling).toHaveTextContent('₺222');
    expect(within(strip).getByText('Geciken').nextSibling).toHaveTextContent('₺333,50');
    expect(within(strip).getByText('7 gider')).toBeInTheDocument();
    expect(screen.getByText('01.12.2026 – 31.12.2026 · 41 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    const categories = screen.getByRole('region', { name: 'Kategoriye göre' });
    expect(within(categories).getByText('₺999')).toBeInTheDocument();
  });

  it('AC7_strip_and_category_card_show_the_api_totals_of_the_mockup', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    const strip = await screen.findByRole('region', { name: 'Özet' });
    expect(strip).toHaveTextContent('₺631.470,50');
    expect(strip).toHaveTextContent('₺384.220');
    expect(strip).toHaveTextContent('₺247.250,50');
    expect(strip).toHaveTextContent('₺148.250,50');
    expect(strip).toHaveTextContent('1 gider');
    const categories = screen.getByRole('region', { name: 'Kategoriye göre' });
    expect(
      within(categories)
        .getAllByRole('listitem')
        .map((li) => li.textContent),
    ).toEqual([
      'Personel₺312.400',
      'Malzeme₺148.250,50',
      'Taşeron₺86.500',
      'Kira₺64.000',
      'Ulaşım₺7.820',
      'Genel gider₺12.500',
    ]);
  });

  it('AC16_no_client_side_sum', async () => {
    // Rows that would add up to something else than the totals: the page shows the totals, never a sum of rows.
    const list = expenseList(MONTH_ITEMS.slice(0, 2), { ...MONTH_TOTALS, count: 2, total: 5, paid: 2, toPay: 3 });
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, list) });
    renderApp('/giderler', { signedIn: true });

    const strip = await screen.findByRole('region', { name: 'Özet' });
    expect(within(strip).getByText('Toplam gider').nextSibling).toHaveTextContent('₺5');
    expect(screen.queryByText('₺20.320')).not.toBeInTheDocument(); // 12.500 + 7.820, the sum of the two rows
  });

  it('AC6_first_row_is_selected_and_its_panel_shows_job_and_due_date_and_selection_follows_the_row', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });

    const table = await screen.findByRole('table', { name: 'Giderler' });
    const rows = within(table).getAllByRole('row').slice(1);
    expect(rows[0]).toHaveAttribute('aria-selected', 'true');
    const panel = screen.getByRole('complementary', { name: 'Gider ayrıntısı' });
    expect(within(panel).getByText('Muhasebe ve ofis giderleri')).toBeInTheDocument();
    expect(within(panel).getAllByText('Genel gider')).toHaveLength(2); // the category and the job line

    await user.click(rows[3]!);

    expect(rows[3]).toHaveAttribute('aria-selected', 'true');
    expect(within(panel).getByText('PLC ve sürücü seti')).toBeInTheDocument();
    expect(within(panel).getByText('İŞ-014 · Kontrol Paneli Yenileme')).toBeInTheDocument();
    expect(within(panel).getByText('Vade')).toBeInTheDocument();
    expect(within(panel).getByText('05.12.2026')).toBeInTheDocument();
    expect(within(panel).getByText('Anka Otomasyon Ltd.')).toBeInTheDocument();
  });

  it('AC6_selecting_a_paid_expense_shows_the_payment_date', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });

    await user.click(within(table).getAllByRole('row')[3]!); // Aralık ofis kirası (PAID)

    const panel = screen.getByRole('complementary', { name: 'Gider ayrıntısı' });
    expect(within(panel).getByText('Ödeme')).toBeInTheDocument();
    expect(within(panel).getByText('04.12.2026')).toBeInTheDocument();
  });

  it('AC6_period_list_opens_with_four_choices_and_a_choice_reloads', async () => {
    const quarter = expenseList(MONTH_ITEMS, MONTH_TOTALS, 'quarter');
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ period: 'quarter' })]: () => json(200, quarter),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /Dönem:/ }));
    const list = screen.getByRole('listbox', { name: 'Dönem' });
    expect(
      within(list)
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual(['✓ Bu ay', 'Bu çeyrek', 'Bu yıl', 'Tümü']);
    await user.keyboard('{ArrowDown}{Enter}');

    expect(await screen.findByRole('heading', { name: 'Giderler — 2026 4. çeyrek' })).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledWith(listUrl({ period: 'quarter' }).slice(4), expect.anything());
  });

  it('AC6_FiltersCategoryPaymentJob_send_the_filters_and_overdue_year_shows_two_rows', async () => {
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [`GET ${expenseListPath({ period: 'month', categoryId: '', payment: 'overdue', jobId: '', search: '', pageIndex: 0 })}`]:
        () => json(200, expenseList(MONTH_ITEMS.slice(3, 4), { ...MONTH_TOTALS, count: 1 })),
      [`GET ${EXPENSE_YEAR_OVERDUE_URL}`]: () => json(200, EXPENSE_LIST_OVERDUE_YEAR),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /Ödeme:/ }));
    await user.click(screen.getByRole('option', { name: 'Geciken' }));
    await screen.findByRole('button', { name: /Ödeme: Geciken/ });
    await user.click(screen.getByRole('button', { name: /Dönem:/ }));
    await user.click(screen.getByRole('option', { name: 'Bu yıl' }));

    expect(await screen.findByRole('heading', { name: 'Giderler — 2026 yılı' })).toBeInTheDocument();
    expect(screen.getByText('01.01.2026 – 31.12.2026 · 2 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    const rows = within(screen.getByRole('table', { name: 'Giderler' }))
      .getAllByRole('row')
      .slice(1);
    expect(rows).toHaveLength(2);
    expect(rows[1]).toHaveTextContent('vade 30.10.2026 · 38 gün geçti');
    const strip = screen.getByRole('region', { name: 'Özet' });
    expect(strip).toHaveTextContent('₺190.250,50');
    expect(within(strip).getByText('2 gider')).toBeInTheDocument();
  });

  it('AC6_category_and_job_chips_list_what_the_api_sent_and_overhead_is_a_choice_for_owner', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /Kategori:/ }));
    const categories = screen.getByRole('listbox', { name: 'Kategori' });
    expect(
      within(categories)
        .getAllByRole('option')
        .map((o) => o.textContent?.replace('✓ ', '')),
    ).toEqual(['Tümü', 'Danışmanlık', 'Genel gider', 'Kira', 'Malzeme', 'Personel', 'Taşeron', 'Ulaşım']);
    await user.keyboard('{Escape}');
    await user.click(screen.getByRole('button', { name: /İş:/ }));
    const jobs = screen.getByRole('listbox', { name: 'İş' });
    expect(
      within(jobs)
        .getAllByRole('option')
        .map((o) => o.textContent?.replace('✓ ', '')),
    ).toEqual([
      'Tümü',
      'Genel',
      'İŞ-014 · Kontrol Paneli Yenileme',
      'İŞ-016 · Pano Retrofit',
      'İŞ-017 · Saha Veri Toplama',
    ]);
  });

  it('AC6_job_filter_general_and_a_job_are_sent_as_query_values', async () => {
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ jobId: 'general' })]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ jobId: 'j-016' })]: () => json(200, EXPENSE_LIST_MONTH),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /İş:/ }));
    await user.click(screen.getByRole('option', { name: 'Genel' }));
    await screen.findByRole('button', { name: /İş: Genel/ });
    await user.click(screen.getByRole('button', { name: /İş:/ }));
    await user.click(screen.getByRole('option', { name: 'İŞ-016 · Pano Retrofit' }));

    await waitFor(() =>
      expect(fetchMock).toHaveBeenCalledWith(listUrl({ jobId: 'j-016' }).slice(4), expect.anything()),
    );
    expect(fetchMock).toHaveBeenCalledWith(listUrl({ jobId: 'general' }).slice(4), expect.anything());
  });

  it('AC6_search_is_sent_after_a_pause_and_goes_back_to_page_one', async () => {
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ search: 'ışık' })]: () => json(200, EXPENSE_LIST_MONTH),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'ışık');

    await waitFor(() =>
      expect(fetchMock).toHaveBeenCalledWith(listUrl({ search: 'ışık' }).slice(4), expect.anything()),
    );
  });

  it('AC6_PagesOf50_pager_shows_range_and_asks_the_next_page', async () => {
    const page0 = expenseList(MONTH_ITEMS, MONTH_TOTALS, 'month', { count: 120, pages: 3, hasNext: true });
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, page0),
      [listUrl({ pageIndex: 1 })]: () => json(200, { ...page0, index: 1, hasPrevious: true }),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });

    const pager = await screen.findByRole('navigation', { name: 'Sayfalama' });
    expect(pager).toHaveTextContent('1–6 / 120');
    expect(within(pager).getByRole('button', { name: 'Önceki' })).toBeDisabled();
    await user.click(within(pager).getByRole('button', { name: 'Sonraki' }));

    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(listUrl({ pageIndex: 1 }).slice(4), expect.anything()));
  });

  it('R05_paging_inside_the_mount_search_debounce_window_is_not_undone_by_it', async () => {
    const advance = useFakeDebounceClock();
    const page0 = expenseList(MONTH_ITEMS, MONTH_TOTALS, 'month', { count: 120, pages: 3, hasNext: true });
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, page0),
      [listUrl({ pageIndex: 1 })]: () => json(200, { ...page0, index: 1, hasPrevious: true }),
    });
    renderApp('/giderler', { signedIn: true });
    await advance(50);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–56 / 120');

    await advance(600); // the mount debounce fires; the search text never changed
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–56 / 120');
  });

  it('R05_typing_a_new_search_still_returns_to_page_one_after_the_debounce', async () => {
    const advance = useFakeDebounceClock();
    const page0 = expenseList(MONTH_ITEMS, MONTH_TOTALS, 'month', { count: 120, pages: 3, hasNext: true });
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, page0),
      [listUrl({ pageIndex: 1 })]: () => json(200, { ...page0, index: 1, hasPrevious: true }),
      [listUrl({ search: 'ışık' })]: () => json(200, page0),
    });
    renderApp('/giderler', { signedIn: true });
    await advance(400);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–56 / 120');

    fireEvent.change(screen.getByRole('searchbox', { name: 'Ara' }), { target: { value: 'ışık' } });
    await advance(299);
    expect(fetchMock).not.toHaveBeenCalledWith(listUrl({ search: 'ışık' }).slice(4), expect.anything());
    await advance(1);
    await advance(50);
    expect(fetchMock).toHaveBeenCalledWith(listUrl({ search: 'ışık' }).slice(4), expect.anything());
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('1–6 / 120');
  });

  it('AC8_empty_with_add_only_for_owner_finance', async () => {
    mockFetch({ ...baseRoutes(FINANCE_ME), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_EMPTY) });
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Henüz gider yok' })).toBeInTheDocument();
    expect(screen.getByText(/İlk giderini ekle/)).toBeInTheDocument();
    // The mockup's empty card has no "+" icon above the title.
    expect(
      (screen.getByRole('heading', { name: 'Henüz gider yok' }).closest('.state') as HTMLElement).querySelector('.ico'),
    ).toBeNull();
    // No figures where the mockup shows none: no strip, no count, no category card.
    expect(screen.getByText('01.12.2026 – 31.12.2026 · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Özet' })).not.toBeInTheDocument();
    expect(screen.queryByRole('table', { name: 'Giderler' })).not.toBeInTheDocument();
    expect(screen.queryByText(/₺/)).not.toBeInTheDocument();
  });

  it('AC8_empty_read_only', async () => {
    mockFetch({ ...baseRoutes(VIEWER_ME), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_EMPTY) });
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Henüz gider kaydı yok' })).toBeInTheDocument();
    expect(screen.getByText('Gider kayıtlarını Sahip ve Finans rolleri ekler.')).toBeInTheDocument();
    expect(
      (screen.getByRole('heading', { name: 'Henüz gider kaydı yok' }).closest('.state') as HTMLElement).querySelector(
        '.ico',
      ),
    ).toBeNull();
    expect(screen.queryByRole('button', { name: /Yeni Gider/ })).not.toBeInTheDocument();
  });

  it('AC8_no_result_clears_filters', async () => {
    const none = expenseList([], {
      ...MONTH_TOTALS,
      count: 0,
      total: 0,
      paid: 0,
      toPay: 0,
      overdueAmount: 0,
      overdueCount: 0,
      byCategory: [],
    });
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ categoryId: 'c-kira' })]: () => json(200, none),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });

    await user.click(screen.getByRole('button', { name: /Kategori:/ }));
    await user.click(screen.getByRole('option', { name: 'Kira' }));

    expect(await screen.findByRole('heading', { name: 'Bu filtreyle gider bulunamadı' })).toBeInTheDocument();
    expect(screen.getByText('01.12.2026 – 31.12.2026 · 0 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Özet' })).not.toBeInTheDocument();

    const clear = screen.getByRole('button', { name: 'Filtreleri temizle' });
    expect(clear).toHaveClass('btn-ghost'); // secondary, not the primary button
    expect((clear.closest('.state') as HTMLElement).querySelector('.ico')).toBeNull();
    await user.click(clear);

    expect(await screen.findByRole('table', { name: 'Giderler' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Kategori: Tümü/ })).toBeInTheDocument();
  });

  it('AC8_error_retry', async () => {
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: [() => json(500, { title: 'x' }), () => json(200, EXPENSE_LIST_MONTH)],
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Giderler şu an yüklenemedi' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Giderler' })).toBeInTheDocument();
    expect(screen.getByText('Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Özet' })).not.toBeInTheDocument();
    expect(screen.queryByText(/₺/)).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));

    expect(await screen.findByRole('table', { name: 'Giderler' })).toBeInTheDocument();
  });

  it('AC8_no_figure_where_mockup_shows_none', async () => {
    // Loading, empty, no result and error show no money and no count.
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(500, { title: 'x' }) });
    renderApp('/giderler', { signedIn: true });

    await screen.findByRole('heading', { name: 'Giderler şu an yüklenemedi' });
    expect(document.body.textContent).not.toMatch(/\d+ gider/);
    expect(document.body.textContent).not.toMatch(/₺/);
  });

  it('AC13_viewer_has_no_write_action', async () => {
    mockFetch({ ...baseRoutes(VIEWER_ME), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByRole('table', { name: 'Giderler' })).toBeInTheDocument();
    const panel = screen.getByRole('complementary', { name: 'Gider ayrıntısı' });
    expect(within(panel).getByText('Muhasebe ve ofis giderleri')).toBeInTheDocument();
    for (const name of [/Yeni Gider/, 'Düzenle', 'Ödendi işaretle', 'Sil', 'Kategorileri yönet']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
    }
    // Viewer sees overhead too: the job filter offers Genel.
    await userEvent.setup().click(screen.getByRole('button', { name: /İş:/ }));
    expect(screen.getByRole('option', { name: 'Genel' })).toBeInTheDocument();
  });

  it('AC14_sales_job_filter_has_no_genel', async () => {
    mockFetch({
      ...baseRoutes(SALES_ME),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_SALES),
      [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS.slice(0, 2)),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });

    expect(await screen.findByText('01.12.2026 – 31.12.2026 · 3 gider · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    const chip = screen.getByRole('button', { name: /İş:/ });
    expect(chip).toHaveTextContent('Tümü (işlerim)');
    await user.click(chip);
    expect(
      within(screen.getByRole('listbox', { name: 'İş' }))
        .getAllByRole('option')
        .map((o) => o.textContent?.replace('✓ ', '')),
    ).toEqual(['Tümü (işlerim)', 'İŞ-014 · Kontrol Paneli Yenileme', 'İŞ-016 · Pano Retrofit']);
    // Scope note, totals as sent, no write action.
    expect(screen.getByRole('note')).toHaveTextContent('Yalnızca sorumlu olduğun işlere bağlı giderleri görürsün.');
    expect(screen.getByRole('region', { name: 'Özet' })).toHaveTextContent('₺242.570,50');
    expect(screen.queryByRole('button', { name: /Yeni Gider/ })).not.toBeInTheDocument();
  });
});

describe('ExpensesPage write actions and delete', () => {
  it.each([
    ['Owner', OWNER_ME],
    ['Finance', FINANCE_ME],
  ])('AC13_%s_has_the_write_actions', async (_role, me) => {
    mockFetch({ ...baseRoutes(me), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    await screen.findByRole('table', { name: 'Giderler' });
    expect(screen.getByRole('button', { name: '+ Yeni Gider' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Kategorileri yönet' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Düzenle' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ödendi işaretle' })).toBeInTheDocument();
  });

  it('AC14_sales_has_no_write_action_and_no_category_management', async () => {
    mockFetch({ ...baseRoutes(SALES_ME), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_SALES) });
    renderApp('/giderler', { signedIn: true });

    await screen.findByRole('table', { name: 'Giderler' });
    for (const name of [/Yeni Gider/, 'Düzenle', 'Ödendi işaretle', 'Kategorileri yönet']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
    }
  });

  it('AC8_empty_offers_the_add_action_to_finance', async () => {
    mockFetch({ ...baseRoutes(FINANCE_ME), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_EMPTY) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });

    const panel = (await screen.findByRole('heading', { name: 'Henüz gider yok' })).closest('.state') as HTMLElement;
    await user.click(within(panel).getByRole('button', { name: '+ Yeni Gider' }));
    expect(await screen.findByRole('dialog', { name: 'Yeni gider' })).toBeInTheDocument();
  });

  it('AC9_confirm_starts_on_vazgec', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    await user.click(within(table).getAllByRole('row')[4]!); // PLC ve sürücü seti
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Gideri düzenle' })).getByRole('button', { name: 'Sil' }),
    );

    const dialog = await screen.findByRole('alertdialog', { name: 'Bu gider silinsin mi?' });
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toHaveFocus();
    // The expense sits in a bordered card above the text, as in the mockup: bold title, muted details.
    const card = within(dialog).getByText('PLC ve sürücü seti').closest('.card') as HTMLElement;
    expect(card).toBeInTheDocument();
    expect(within(card).getByText('PLC ve sürücü seti').tagName).toBe('B');
    expect(card).toHaveTextContent('03.12.2026 · Malzeme · İŞ-014 · ₺148.250,50 · Ödenecek');
    // Each detail is its own nowrap unit with its separator attached, so a line can only break between items.
    const items = Array.from(card.querySelectorAll('.x-meta-item')).map((el) => el.textContent);
    expect(items).toEqual(['03.12.2026 ·', 'Malzeme ·', 'İŞ-014 ·', '₺148.250,50 ·', 'Ödenecek']);
    const text = within(dialog).getByText(
      'Silinen gider geri getirilemez ve toplamlardan çıkar. Silme olay kaydına yazılır.',
    );
    expect(card.compareDocumentPosition(text) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('AC9_delete_card_names_genel_for_an_expense_without_a_job', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('table', { name: 'Giderler' }); // the first row (no job) is selected
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Gideri düzenle' })).getByRole('button', { name: 'Sil' }),
    );

    const dialog = await screen.findByRole('alertdialog', { name: 'Bu gider silinsin mi?' });
    const card = within(dialog).getByText('Muhasebe ve ofis giderleri').closest('.card') as HTMLElement;
    expect(card).toHaveTextContent('· Genel ·');
    expect(card).toHaveTextContent('₺12.500');
  });

  it('M2_summary_strip_comes_before_the_filter_row_and_the_table', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    const heading = await screen.findByRole('heading', { level: 1, name: 'Giderler — Aralık 2026' });
    const strip = await screen.findByRole('region', { name: 'Özet' });
    const filter = screen.getByRole('searchbox', { name: 'Ara' });
    const table = screen.getByRole('table', { name: 'Giderler' });
    const follows = (a: Node, b: Node) => Boolean(a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING);
    expect(follows(heading, strip)).toBe(true);
    expect(follows(strip, filter)).toBe(true);
    expect(follows(filter, table)).toBe(true);
  });

  it('M2_loading_skeleton_has_a_strip_placeholder_before_the_filter_row', async () => {
    const list = deferred<Response>();
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => list.promise });
    const { container } = renderApp('/giderler', { signedIn: true });

    const filter = await screen.findByRole('searchbox', { name: 'Ara' });
    const placeholder = container.querySelector('.x-strip[aria-hidden="true"]') as HTMLElement;
    expect(placeholder).not.toBeNull();
    expect(placeholder.compareDocumentPosition(filter) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    list.resolve(json(200, EXPENSE_LIST_EMPTY));
  });

  it('CB5_loading_strip_is_one_bar_and_the_table_has_no_column_headers', async () => {
    const list = deferred<Response>();
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => list.promise });
    const { container } = renderApp('/giderler', { signedIn: true });

    await screen.findByRole('searchbox', { name: 'Ara' });
    const strip = container.querySelector('.x-strip[aria-hidden="true"]') as HTMLElement;
    expect(strip.querySelectorAll('.sk')).toHaveLength(1);
    expect(strip.children).toHaveLength(1);
    expect(screen.queryByRole('columnheader')).not.toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    const skeleton = container.querySelector('.x-table-sk') as HTMLElement;
    expect(skeleton.querySelectorAll('.sk').length).toBeGreaterThanOrEqual(4);
    expect(skeleton).toHaveClass('card', 'table-card');
    expect(screen.getByText('Tablo yükleniyor')).toBeInTheDocument();
    expect(screen.getByText('Giderler yükleniyor')).toBeInTheDocument();
    list.resolve(json(200, EXPENSE_LIST_EMPTY));
  });

  it('CB5_column_headers_return_once_loaded', async () => {
    const list = deferred<Response>();
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => list.promise });
    const { container } = renderApp('/giderler', { signedIn: true });
    await screen.findByRole('searchbox', { name: 'Ara' });
    expect(screen.queryByRole('columnheader')).not.toBeInTheDocument();

    list.resolve(json(200, EXPENSE_LIST_MONTH));
    const table = await screen.findByRole('table', { name: 'Giderler' });
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((header) => header.textContent),
    ).toEqual(['Tarih', 'Gider', 'İş', 'Tutar', 'Ödeme']);
    expect(container.querySelector('.x-table-sk')).toBeNull();
    expect(container.querySelector('.x-strip[aria-hidden="true"]')).toBeNull();
  });

  it('L1_payment_cell_stays_on_one_line', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    renderApp('/giderler', { signedIn: true });

    const table = await screen.findByRole('table', { name: 'Giderler' });
    const detail = within(table).getByText('ödeme 04.12.2026');
    expect(detail.closest('.x-pay')).not.toBeNull();
  });

  it('AC9_CancelChangesNothing', async () => {
    const fetchMock = mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    await user.click(within(table).getAllByRole('row')[4]!);
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Gideri düzenle' })).getByRole('button', { name: 'Sil' }),
    );
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Vazgeç' }));

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([, init]) => (init as RequestInit | undefined)?.method === 'DELETE')).toBe(false);
    expect(within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')).toHaveLength(7);
  });

  it('AC9_DeleteRemovesFromListAndTotals', async () => {
    const without = expenseList(
      MONTH_ITEMS.filter((e) => e.id !== 'e-plc'),
      { ...MONTH_TOTALS, count: 5, total: 483220, toPay: 98500, overdueAmount: 0, overdueCount: 0 },
    );
    const fetchMock = mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: [() => json(200, EXPENSE_LIST_MONTH), () => json(200, without)],
      'DELETE /api/expenses/e-plc?version=3': () => new Response(null, { status: 204 }),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    await user.click(within(table).getAllByRole('row')[4]!);
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Gideri düzenle' })).getByRole('button', { name: 'Sil' }),
    );
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Gideri sil' }));

    await waitFor(() =>
      expect(within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')).toHaveLength(6),
    );
    expect(screen.queryByText('PLC ve sürücü seti')).not.toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Özet' })).toHaveTextContent('₺483.220');
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/expenses/e-plc?version=3',
      expect.objectContaining({ method: 'DELETE' }),
    );
  });
});

describe('ExpensesPage new expense', () => {
  it('AC1_new_expense_form_posts_and_row_shows_genel', async () => {
    const created = {
      ...E_PLC,
      id: 'e-new',
      job: null,
      categoryName: 'Kira',
      amount: 4500.25,
      dueOn: '2026-12-20',
      isOverdue: false,
      overdueDays: null,
      note: 'Depo kirası',
      version: 1,
    };
    const after = { ...EXPENSE_LIST_MONTH, items: [created, ...MONTH_ITEMS] };
    mockFetch(
      baseRoutes(OWNER_ME, {
        'POST /api/expenses': () => json(201, created),
        [`GET ${EXPENSE_MONTH_URL}`]: [() => json(200, EXPENSE_LIST_MONTH), () => json(200, after)],
      }),
    );
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('table', { name: 'Giderler' });
    await user.click(screen.getByRole('button', { name: '+ Yeni Gider' }));
    const dialog = await screen.findByRole('dialog', { name: 'Yeni gider' });
    await user.type(within(dialog).getByLabelText(/Tutar/), '4500,25');
    await user.selectOptions(within(dialog).getByLabelText(/Kategori/), 'Kira');
    fireEvent.change(within(dialog).getByLabelText(/Vade tarihi/), { target: { value: '2026-12-20' } });
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() =>
      expect(within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')).toHaveLength(8),
    );
    const first = within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')[1]!;
    expect(first).toHaveTextContent('Depo kirası');
    expect(first).toHaveTextContent('Genel');
    expect(first).toHaveTextContent('₺4.500,25');
    expect(first).toHaveAttribute('aria-selected', 'true');
  });
});

describe('ExpensesPage keyboard path', () => {
  it('AC19_rows_are_focusable_and_enter_selects_and_the_selection_is_announced', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    const rows = within(table).getAllByRole('row').slice(1);

    rows[3]!.focus();
    await user.keyboard('{Enter}');

    expect(rows[3]).toHaveAttribute('aria-selected', 'true');
    expect(within(table.parentElement as HTMLElement).getByRole('status')).toHaveTextContent(
      'Seçildi: PLC ve sürücü seti ₺148.250,50',
    );
    for (const row of rows) expect(row).toHaveAttribute('tabindex', '0');
  });

  it('AC19_filter_chip_lists_move_with_arrow_keys_select_with_enter_and_close_with_escape', async () => {
    mockFetch({ ...baseRoutes(), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH) });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('table', { name: 'Giderler' });

    const chip = screen.getByRole('button', { name: /Ödeme:/ });
    await user.click(chip);
    expect(screen.getByRole('listbox', { name: 'Ödeme' })).toHaveFocus();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    expect(chip).toHaveFocus();
  });

  it('CB3_no_result_card_is_wide', async () => {
    const none = expenseList([], {
      ...MONTH_TOTALS,
      count: 0,
      total: 0,
      paid: 0,
      toPay: 0,
      overdueAmount: 0,
      overdueCount: 0,
      byCategory: [],
    });
    mockFetch({
      ...baseRoutes(),
      [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
      [listUrl({ categoryId: 'c-kira' })]: () => json(200, none),
    });
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Giderler — Aralık 2026' });
    await user.click(screen.getByRole('button', { name: /Kategori:/ }));
    await user.click(screen.getByRole('option', { name: 'Kira' }));

    const card = (await screen.findByRole('heading', { name: 'Bu filtreyle gider bulunamadı' })).closest(
      '.state',
    ) as HTMLElement;
    expect(card).toHaveClass('state-wide');
  });

  it.each([
    ['writers', FINANCE_ME, 'Henüz gider yok'],
    ['read-only', VIEWER_ME, 'Henüz gider kaydı yok'],
  ])('CB4_empty_cards_are_wide_for_%s', async (_who, me, title) => {
    mockFetch({ ...baseRoutes(me), [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_EMPTY) });
    renderApp('/giderler', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: title })).closest('.state') as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
  });
});
