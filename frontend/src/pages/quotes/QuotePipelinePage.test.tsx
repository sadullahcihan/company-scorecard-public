import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { quoteListPath } from '../../api/quotes';
import {
  ASLI,
  CLOSED_ITEMS,
  DETAIL_036_WON,
  DETAIL_041,
  EMPTY_QUOTE_LIST,
  OPEN_ITEMS,
  OWNER_ME,
  SELIM,
  deferred,
  json,
  mockFetch,
  quoteItem,
  quoteList,
  renderApp,
  useFakeDebounceClock,
} from '../../test/helpers';

const OPEN = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 0 });
const CLOSED = quoteListPath({ status: 'closed', responsibleId: '', search: '', pageIndex: 0 });

const baseRoutes = {
  'GET /api/me': () => json(200, OWNER_ME),
  'GET /api/quotes/responsibles': () => json(200, [ASLI, SELIM]),
};

describe('QuotePipelinePage', () => {
  it('AC8_loading_state_draws_heading_skeleton_filter_bar_and_skeleton_rows', async () => {
    const list = deferred<Response>();
    mockFetch({ ...baseRoutes, [`GET ${OPEN}`]: () => list.promise });
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByRole('button', { name: /Durum:/ })).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toBeInTheDocument();
    expect(screen.getByText('Tablo yükleniyor')).toBeInTheDocument();
    expect(screen.getByText('Teklifler yükleniyor')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /Açık teklifler/ })).not.toBeInTheDocument();

    list.resolve(json(200, quoteList([])));
  });

  it('AC8_heading_shows_api_count_and_total', async () => {
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS, { count: 137, totalAmount: 2140000 })),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: 'Açık teklifler — ₺2,14M' })).toBeInTheDocument();
    expect(screen.getByText('137 açık teklif · Tüm tutarlar KDV hariç')).toBeInTheDocument();
  });

  it('AC8_filled_list_shows_rows_pills_age_expired_tag_and_the_selected_quotes_revision_chain', async () => {
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });

    // Plan 0017 A-7: the table is drawn loading first (aria-hidden skeleton rows); wait for the list, as the page mounts after /api/me.
    const table = await screen.findByRole('table', { name: 'Teklifler' });
    await waitFor(() => expect(within(table).getAllByRole('row').slice(1)).toHaveLength(5));
    const rows = within(table).getAllByRole('row').slice(1);
    expect(rows).toHaveLength(5);
    const first = rows[0]!;
    expect(first).toHaveAttribute('aria-selected', 'true');
    expect(first).toHaveTextContent('Depo Otomasyon Sistemi');
    expect(first).toHaveTextContent('TKF-2026-041 · R2 · Aslı Demir');
    expect(first).toHaveTextContent('Vega Lojistik');
    expect(first).toHaveTextContent('₺395.000');
    expect(first).toHaveTextContent('REVİZYONDA');
    expect(first).toHaveTextContent('21 g');
    expect(rows[2]).toHaveTextContent('süresi geçti');
    expect(rows[3]).toHaveTextContent('TASLAK');

    const panel = await screen.findByRole('complementary', { name: 'Teklif ayrıntısı' });
    expect(within(panel).getByText('TKF-2026-041 — Revizyon geçmişi')).toBeInTheDocument();
    const chain = within(panel).getAllByRole('listitem');
    expect(chain.map((item) => item.querySelector('.rn')?.textContent)).toEqual(['R0', 'R1', 'R2']);
    expect(chain[2]).toHaveClass('cur');
    expect(chain[2]).toHaveTextContent('₺395.000');
    expect(chain[2]).toHaveTextContent('ödeme 3 taksite bölündü');
    expect(chain[0]).not.toHaveClass('cur');
    expect(within(panel).getByText('15.12.2026')).toBeInTheDocument();
    expect(within(panel).getByText('Vega Lojistik')).toBeInTheDocument();
  });

  it('AC11_rows_are_focusable_and_selectable_with_Enter', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
      'GET /api/quotes/q-044': () => json(200, { ...DETAIL_041, ...OPEN_ITEMS[1], revisions: [] }),
    });
    renderApp('/teklifler', { signedIn: true });

    const row = (await screen.findByText('Yıllık Bakım Sözleşmesi')).closest('tr')!;
    row.focus();
    expect(row).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(row).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByText('TKF-2026-044 — Revizyon geçmişi')).toBeInTheDocument();
    expect(fetchMock.mock.calls.map((call) => String(call[0]))).toContain('/api/quotes/q-044');
  });

  it('AC8_closed_filter_lists_closed_quotes_without_actions_and_shows_closing_details', async () => {
    const user = userEvent.setup();
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      [`GET ${CLOSED}`]: () => json(200, quoteList(CLOSED_ITEMS)),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
      'GET /api/quotes/q-036': () => json(200, DETAIL_036_WON),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Depo Otomasyon Sistemi');

    await user.click(screen.getByRole('button', { name: /Durum:/ }));
    await user.click(screen.getByRole('option', { name: 'Kapanan' }));

    expect(await screen.findByRole('heading', { level: 1, name: /Kapanan teklifler/ })).toBeInTheDocument();
    expect(screen.getByText('2 teklif · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    const table = screen.getByRole('table', { name: 'Teklifler' });
    expect(within(table).getByText('KAZANILDI')).toBeInTheDocument();
    expect(within(table).getByText('KAYBEDİLDİ')).toBeInTheDocument();
    expect(within(table).getAllByText('—')).toHaveLength(2);
    const panel = await screen.findByRole('complementary', { name: 'Teklif ayrıntısı' });
    expect(within(panel).getByText('02.12.2026 · Aslı Demir')).toBeInTheDocument();
    expect(within(panel).getByText('Kapanmış teklif değiştirilemez.')).toBeInTheDocument();
    expect(within(panel).queryByRole('button')).not.toBeInTheDocument();
  });

  it('CB13_lost_row_shows_neden_reason_other_rows_unchanged', async () => {
    const user = userEvent.setup();
    const lost = { ...CLOSED_ITEMS[1]!, lostReason: 'COMPETITOR' as const };
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      [`GET ${CLOSED}`]: () => json(200, quoteList([CLOSED_ITEMS[0]!, lost])),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Depo Otomasyon Sistemi');
    await user.click(screen.getByRole('button', { name: /Durum:/ }));
    await user.click(screen.getByRole('option', { name: 'Kapanan' }));

    const table = await screen.findByRole('table', { name: 'Teklifler' });
    const lostRow = (await within(table).findByText('Enerji İzleme Yazılımı')).closest('tr')!;
    expect(within(lostRow).getByText('KAYBEDİLDİ')).toBeInTheDocument();
    const reason = within(lostRow).getByText('neden: Rakip');
    expect(reason).toHaveClass('small');
    expect(lostRow.querySelectorAll('.small.q-reason')).toHaveLength(1);
    const wonRow = within(table).getByText('Kontrol Paneli Yenileme').closest('tr')!;
    expect(within(wonRow).queryByText(/neden:/)).not.toBeInTheDocument();
    expect(within(table).getAllByText(/neden:/)).toHaveLength(1);
  });

  it('AC8_responsible_filter_and_search_are_sent_to_the_api', async () => {
    const user = userEvent.setup();
    const byAsli = quoteListPath({ status: 'open', responsibleId: ASLI.id, search: '', pageIndex: 0 });
    const searched = quoteListPath({ status: 'open', responsibleId: ASLI.id, search: 'ışık', pageIndex: 0 });
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      [`GET ${byAsli}`]: () => json(200, quoteList([OPEN_ITEMS[0]!])),
      [`GET ${searched}`]: () => json(200, EMPTY_QUOTE_LIST),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Yıllık Bakım Sözleşmesi');

    await user.click(screen.getByRole('button', { name: /Sorumlu:/ }));
    await user.click(await screen.findByRole('option', { name: 'Aslı Demir' }));
    await waitFor(() => expect(screen.queryByText('Yıllık Bakım Sözleşmesi')).not.toBeInTheDocument());
    expect(screen.getByRole('button', { name: /Sorumlu:/ })).toHaveTextContent('Aslı Demir');

    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'ışık');
    expect(await screen.findByRole('heading', { name: 'Bu filtreyle teklif bulunamadı' })).toBeInTheDocument();
  });

  it('AC8_empty_organization_shows_the_empty_message', async () => {
    mockFetch({ ...baseRoutes, [`GET ${OPEN}`]: () => json(200, EMPTY_QUOTE_LIST) });
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Henüz teklif yok' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Açık teklifler' })).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('AC8_no_filter_result_offers_clearing_the_filters', async () => {
    const user = userEvent.setup();
    const byAsli = quoteListPath({ status: 'open', responsibleId: ASLI.id, search: '', pageIndex: 0 });
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: [() => json(200, quoteList(OPEN_ITEMS)), () => json(200, quoteList(OPEN_ITEMS))],
      [`GET ${byAsli}`]: () => json(200, EMPTY_QUOTE_LIST),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Yıllık Bakım Sözleşmesi');
    await user.click(screen.getByRole('button', { name: /Sorumlu:/ }));
    await user.click(await screen.findByRole('option', { name: 'Aslı Demir' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Açık teklifler — ₺0' })).toBeInTheDocument();
    expect(screen.getByText('0 teklif · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByText('Yıllık Bakım Sözleşmesi')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Sorumlu:/ })).toHaveTextContent('Tümü');
  });

  it('AC8_error_state_is_plain_and_retry_reloads', async () => {
    const user = userEvent.setup();
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: [() => json(500, { title: 'boom' }), () => json(200, quoteList(OPEN_ITEMS))],
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Teklifler şu an yüklenemedi');
    expect(alert).toHaveTextContent('Biraz sonra yeniden dene.');
    expect(alert).not.toHaveTextContent('500');
    await user.click(within(alert).getByRole('button', { name: 'Yeniden dene' }));

    expect(await screen.findByText('Depo Otomasyon Sistemi')).toBeInTheDocument();
  });

  it('AC8_pager_appears_only_above_fifty_quotes_and_asks_for_the_next_page', async () => {
    const user = userEvent.setup();
    const page1 = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 1 });
    const fifty = Array.from({ length: 50 }, (_, i) => quoteItem({ id: `q-${i}`, number: `TKF-2026-${i}` }));
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(fifty, { count: 55, pages: 2, hasNext: true })),
      [`GET ${page1}`]: () =>
        json(200, quoteList(OPEN_ITEMS, { count: 55, index: 1, pages: 2, hasPrevious: true, hasNext: false })),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
      'GET /api/quotes/q-0': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });

    const pager = await screen.findByRole('navigation', { name: 'Sayfalama' });
    expect(pager).toHaveTextContent('1–50 / 55');
    expect(within(pager).getByRole('button', { name: 'Önceki' })).toBeDisabled();
    await user.click(within(pager).getByRole('button', { name: 'Sonraki' }));

    // 50 rows render first; the default 1 s findBy flaked under a loaded full run (verify 0006 R1 V-3).
    expect(await screen.findByText('51–55 / 55', undefined, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sonraki' })).toBeDisabled();
  });

  it('R05_paging_inside_the_mount_search_debounce_window_is_not_undone_by_it', async () => {
    const advance = useFakeDebounceClock();
    const page1 = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 1 });
    const fifty = Array.from({ length: 50 }, (_, i) => quoteItem({ id: `q-${i}`, number: `TKF-2026-${i}` }));
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(fifty, { count: 55, pages: 2, hasNext: true })),
      [`GET ${page1}`]: () =>
        json(200, quoteList(OPEN_ITEMS, { count: 55, index: 1, pages: 2, hasPrevious: true, hasNext: false })),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
      'GET /api/quotes/q-0': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await advance(50);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–55 / 55');

    await advance(600); // the mount debounce fires; the search text never changed
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–55 / 55');
  });

  it('R05_typing_a_new_search_still_returns_to_page_one_after_the_debounce', async () => {
    const advance = useFakeDebounceClock();
    const page1 = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 1 });
    const found = quoteListPath({ status: 'open', responsibleId: '', search: 'vega', pageIndex: 0 });
    const fifty = Array.from({ length: 50 }, (_, i) => quoteItem({ id: `q-${i}`, number: `TKF-2026-${i}` }));
    const fetchMock = mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(fifty, { count: 55, pages: 2, hasNext: true })),
      [`GET ${page1}`]: () =>
        json(200, quoteList(OPEN_ITEMS, { count: 55, index: 1, pages: 2, hasPrevious: true, hasNext: false })),
      [`GET ${found}`]: () => json(200, quoteList(OPEN_ITEMS)),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
      'GET /api/quotes/q-0': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await advance(400);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–55 / 55');

    fireEvent.change(screen.getByRole('searchbox', { name: 'Ara' }), { target: { value: 'vega' } });
    await advance(299);
    expect(fetchMock).not.toHaveBeenCalledWith(found, expect.anything());
    await advance(1);
    await advance(50);
    expect(fetchMock).toHaveBeenCalledWith(found, expect.anything());
    expect(screen.queryByRole('navigation', { name: 'Sayfalama' })).not.toBeInTheDocument();
  });

  it('AC8_a_list_without_more_than_fifty_quotes_has_no_pager', async () => {
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Depo Otomasyon Sistemi');
    expect(screen.queryByRole('navigation', { name: 'Sayfalama' })).not.toBeInTheDocument();
  });

  it('CB3_no_filter_result_card_is_wide_without_icon_with_a_ghost_clear_button', async () => {
    const searched = quoteListPath({ status: 'open', responsibleId: '', search: 'ışık', pageIndex: 0 });
    const user = userEvent.setup();
    mockFetch({
      ...baseRoutes,
      [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
      [`GET ${searched}`]: () => json(200, EMPTY_QUOTE_LIST),
      'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    });
    renderApp('/teklifler', { signedIn: true });
    await screen.findByText('Yıllık Bakım Sözleşmesi');
    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'ışık');

    const heading = await screen.findByRole('heading', { name: 'Bu filtreyle teklif bulunamadı' });
    const card = heading.closest('.state') as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    expect(within(card).getByRole('button', { name: 'Filtreleri temizle' })).toHaveClass('btn-ghost');
  });

  it('CB4_empty_card_is_wide_without_icon_and_new_quote_stays_primary', async () => {
    mockFetch({ ...baseRoutes, [`GET ${OPEN}`]: () => json(200, EMPTY_QUOTE_LIST) });
    renderApp('/teklifler', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'Henüz teklif yok' })).closest('.state') as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    const add = within(card).getByRole('button', { name: '+ Yeni Teklif' });
    expect(add).not.toHaveClass('btn-ghost');
  });
});
