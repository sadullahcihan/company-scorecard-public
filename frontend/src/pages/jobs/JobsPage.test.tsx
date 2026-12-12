import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { jobListPath } from '../../api/jobs';
import {
  ASLI,
  EMPTY_JOB_LIST,
  FINANCE_ME,
  JOB_ITEMS,
  JOB_DETAIL_006,
  OWNER_ME,
  SALES_ME,
  deferred,
  json,
  jobItem,
  jobList,
  mockFetch,
  renderApp,
  useFakeDebounceClock,
  type Handler,
} from '../../test/helpers';

const OPEN = jobListPath({ status: 'open', responsibleId: '', collection: 'all', search: '', pageIndex: 0 });

function routes(extra: Record<string, Handler | Handler[]> = {}) {
  return {
    'GET /api/me': () => json(200, OWNER_ME),
    'GET /api/quotes/responsibles': () => json(200, [ASLI]),
    [`GET ${OPEN}`]: () => json(200, jobList(JOB_ITEMS)),
    ...extra,
  };
}

describe('JobsPage', () => {
  it('AC11_heading_count_totals_and_rows_follow_the_server', async () => {
    mockFetch(routes());
    renderApp('/isler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Açık işler — ₺800K' })).toBeInTheDocument();
    expect(screen.getByText(/3 iş · Tüm tutarlar KDV hariç/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Durum/ })).toHaveTextContent('Açık');
    const cards = document.querySelectorAll('.hero');
    expect([...cards].map((card) => card.querySelector('.fig')?.textContent)).toEqual([
      '₺800K',
      '₺404K',
      '₺219K',
      '₺185K',
    ]);
    const table = screen.getByRole('table', { name: 'İşler' });
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual(['İş', 'Müşteri', 'Sözleşme', 'Faturalanan', 'Tahsil edilen', 'Kalan', 'Durum']);
    const overdue = within(table).getByText('Kontrol Paneli Yenileme').closest('tr')!;
    expect(overdue).toHaveTextContent('İŞ-005');
    expect(within(overdue).getByText('AKTİF')).toBeInTheDocument();
    expect(within(overdue).getByText('GECİKTİ')).toBeInTheDocument();
    expect(overdue).toHaveTextContent('₺185.000 gecikmiş');
    expect(within(within(table).getByText('Pano Retrofit').closest('tr')!).getByText('plan yok')).toBeInTheDocument();
  });

  it('AC11_filters_and_search_are_sent_to_the_api_and_paging_stays_off_below_fifty', async () => {
    const user = userEvent.setup();
    const overduePath = jobListPath({
      status: 'open',
      responsibleId: '',
      collection: 'overdue',
      search: '',
      pageIndex: 0,
    });
    const fetchMock = mockFetch(routes({ [`GET ${overduePath}`]: () => json(200, jobList([JOB_ITEMS[1]!])) }));
    renderApp('/isler', { signedIn: true });
    await screen.findByRole('heading', { name: /^Açık işler/ });
    expect(screen.queryByRole('navigation', { name: 'Sayfalama' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Tahsilat/ }));
    await user.click(screen.getByRole('option', { name: 'Geciken' }));

    await waitFor(() => expect(fetchMock.mock.calls.some((call) => call[0] === overduePath)).toBe(true));
    expect(await screen.findByText(/1 iş ·/)).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveAttribute(
      'placeholder',
      'İş, no, müşteri veya fatura no ara',
    );
  });

  it('AC11_row_opens_the_job_by_keyboard_and_click', async () => {
    const user = userEvent.setup();
    mockFetch(routes({ 'GET /api/jobs/by-number/IS-006': () => json(200, JOB_DETAIL_006) }));
    renderApp('/isler', { signedIn: true });

    const row = (await screen.findByText('Depo Otomasyon Sistemi')).closest('tr')!;
    expect(row).toHaveAttribute('tabindex', '0');
    row.focus();
    await user.keyboard('{Enter}');

    expect(window.location.pathname).toBe('/isler/IS-006');
    expect(await screen.findByRole('heading', { name: 'İŞ-006 · Depo Otomasyon Sistemi' })).toBeInTheDocument();
  });

  it('AC12_loading_shows_skeletons_and_a_status_message', async () => {
    const pending = deferred<Response>();
    mockFetch(routes({ [`GET ${OPEN}`]: () => pending.promise }));
    renderApp('/isler', { signedIn: true });

    expect(await screen.findByText('İşler yükleniyor')).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'İşler' })).toHaveAttribute('aria-busy', 'true');
    pending.resolve(json(200, jobList(JOB_ITEMS)));
    expect(await screen.findByRole('heading', { name: /^Açık işler/ })).toBeInTheDocument();
  });

  it('AC12_empty_organization_says_no_jobs_yet', async () => {
    mockFetch(routes({ [`GET ${OPEN}`]: () => json(200, EMPTY_JOB_LIST) }));
    renderApp('/isler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Henüz iş yok' })).toBeInTheDocument();
  });

  it('AC12_no_result_offers_clearing_the_filters', async () => {
    const user = userEvent.setup();
    const searchPath = jobListPath({
      status: 'open',
      responsibleId: '',
      collection: 'all',
      search: 'yok',
      pageIndex: 0,
    });
    mockFetch(routes({ [`GET ${searchPath}`]: () => json(200, EMPTY_JOB_LIST) }));
    renderApp('/isler', { signedIn: true });
    await screen.findByRole('heading', { name: /^Açık işler/ });

    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'yok');
    expect(await screen.findByRole('heading', { name: 'Bu filtreyle iş bulunamadı' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByRole('heading', { name: /^Açık işler/ })).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('');
  });

  it('R05_paging_inside_the_mount_search_debounce_window_is_not_undone_by_it', async () => {
    const advance = useFakeDebounceClock();
    const page1 = jobListPath({ status: 'open', responsibleId: '', collection: 'all', search: '', pageIndex: 1 });
    const fifty = Array.from({ length: 50 }, (_, i) => jobItem({ id: `j-${i}`, number: `IS-${i}` }));
    mockFetch(
      routes({
        [`GET ${OPEN}`]: () => json(200, jobList(fifty, { count: 55, pages: 2, hasNext: true })),
        [`GET ${page1}`]: () =>
          json(200, jobList(JOB_ITEMS, { count: 55, index: 1, pages: 2, hasPrevious: true, hasNext: false })),
      }),
    );
    renderApp('/isler', { signedIn: true });
    await advance(50);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–53 / 55');

    await advance(600); // the mount debounce fires; the search text never changed
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–53 / 55');
  });

  it('R05_typing_a_new_search_still_returns_to_page_one_after_the_debounce', async () => {
    const advance = useFakeDebounceClock();
    const page1 = jobListPath({ status: 'open', responsibleId: '', collection: 'all', search: '', pageIndex: 1 });
    const found = jobListPath({ status: 'open', responsibleId: '', collection: 'all', search: 'vega', pageIndex: 0 });
    const fifty = Array.from({ length: 50 }, (_, i) => jobItem({ id: `j-${i}`, number: `IS-${i}` }));
    const fetchMock = mockFetch(
      routes({
        [`GET ${OPEN}`]: () => json(200, jobList(fifty, { count: 55, pages: 2, hasNext: true })),
        [`GET ${page1}`]: () =>
          json(200, jobList(JOB_ITEMS, { count: 55, index: 1, pages: 2, hasPrevious: true, hasNext: false })),
        [`GET ${found}`]: () => json(200, jobList(JOB_ITEMS)),
      }),
    );
    renderApp('/isler', { signedIn: true });
    await advance(400);
    fireEvent.click(
      within(screen.getByRole('navigation', { name: 'Sayfalama' })).getByRole('button', { name: 'Sonraki' }),
    );
    await advance(50);
    expect(screen.getByRole('navigation', { name: 'Sayfalama' })).toHaveTextContent('51–53 / 55');

    fireEvent.change(screen.getByRole('searchbox', { name: 'Ara' }), { target: { value: 'vega' } });
    await advance(299);
    expect(fetchMock).not.toHaveBeenCalledWith(found, expect.anything());
    await advance(1);
    await advance(50);
    expect(fetchMock).toHaveBeenCalledWith(found, expect.anything());
    expect(screen.queryByRole('navigation', { name: 'Sayfalama' })).not.toBeInTheDocument();
  });

  it('AC12_error_says_so_without_technical_detail_and_retry_reloads', async () => {
    const user = userEvent.setup();
    mockFetch(
      routes({
        [`GET ${OPEN}`]: [
          () => json(500, { title: 'boom', detail: 'NullReference at X' }),
          () => json(200, jobList(JOB_ITEMS)),
        ],
      }),
    );
    renderApp('/isler', { signedIn: true });

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('İşler şu an yüklenemedi');
    expect(alert).not.toHaveTextContent(/NullReference|boom|500/);
    await user.click(within(alert).getByRole('button', { name: 'Yeniden dene' }));

    expect(await screen.findByRole('heading', { name: /^Açık işler/ })).toBeInTheDocument();
  });

  it('AC11_sales_has_no_responsible_filter_and_does_not_ask_for_responsibles', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, SALES_ME),
      [`GET ${OPEN}`]: () => json(200, jobList([jobItem()])),
    });
    renderApp('/isler', { signedIn: true });

    await screen.findByRole('heading', { name: /^Açık işler/ });
    expect(screen.queryByRole('button', { name: /Sorumlu/ })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Durum/ })).toBeInTheDocument();
    expect(fetchMock.mock.calls.some((call) => String(call[0]).includes('responsibles'))).toBe(false);
  });

  it('AC11_finance_sees_the_responsible_filter', async () => {
    mockFetch(routes({ 'GET /api/me': () => json(200, FINANCE_ME) }));
    renderApp('/isler', { signedIn: true });

    await screen.findByRole('heading', { name: /^Açık işler/ });
    expect(screen.getByRole('button', { name: /Sorumlu/ })).toBeInTheDocument();
  });

  it('CB3_no_filter_result_card_is_wide_without_icon_with_a_ghost_clear_button', async () => {
    const user = userEvent.setup();
    const searchPath = jobListPath({
      status: 'open',
      responsibleId: '',
      collection: 'all',
      search: 'yok',
      pageIndex: 0,
    });
    mockFetch(routes({ [`GET ${searchPath}`]: () => json(200, EMPTY_JOB_LIST) }));
    renderApp('/isler', { signedIn: true });
    await screen.findByRole('heading', { name: /^Açık işler/ });
    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'yok');

    const card = (await screen.findByRole('heading', { name: 'Bu filtreyle iş bulunamadı' })).closest(
      '.state',
    ) as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    expect(within(card).getByRole('button', { name: 'Filtreleri temizle' })).toHaveClass('btn-ghost');
  });

  it('CB10_empty_card_mockup_text_and_teklif_hattina_git_for_every_role', async () => {
    for (const me of [OWNER_ME, SALES_ME, FINANCE_ME]) {
      const user = userEvent.setup();
      mockFetch(routes({ 'GET /api/me': () => json(200, me), [`GET ${OPEN}`]: () => json(200, EMPTY_JOB_LIST) }));
      const { unmount } = renderApp('/isler', { signedIn: true });

      const heading = await screen.findByRole('heading', { name: 'Henüz iş yok' });
      const card = heading.closest('.state') as HTMLElement;
      expect(card).toHaveClass('state-wide');
      expect(card.querySelector('.ico')).toBeNull();
      expect(card).toHaveTextContent(
        "Bir teklif kazanıldı olarak kapatıldığında iş otomatik açılır. Önce Teklif Hattı'ndan bir teklifi sonuçlandır.",
      );
      const action = within(card).getByRole('button', { name: "Teklif Hattı'na git" });
      expect(action).toHaveClass('btn-ghost');
      // Empty: the heading carries no total and there are no hero cards.
      expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/^Açık işler$/);
      expect(document.querySelectorAll('.hero')).toHaveLength(0);

      mockFetch({
        'GET /api/me': () => json(200, me),
        'GET /api/quotes?status=open&pageIndex=0': () => json(200, { ...EMPTY_JOB_LIST, totalAmount: 0 }),
        'GET /api/quotes/responsibles': () => json(200, []),
      });
      await user.click(action);
      expect(window.location.pathname).toBe('/teklifler');
      unmount();
      window.history.replaceState(null, '', '/');
    }
  });

  it('CB8_compact_heroes_heading_total_and_overdue_job_count', async () => {
    mockFetch(
      routes({
        [`GET ${OPEN}`]: () =>
          json(
            200,
            jobList(JOB_ITEMS, {
              totals: {
                contractAmount: 2030000,
                invoicedAmount: 1200000,
                collectedAmount: 608000,
                overdueAmount: 252000,
                overdueJobCount: 2,
              },
            }),
          ),
      }),
    );
    renderApp('/isler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Açık işler — ₺2,03M' })).toBeInTheDocument();
    const cards = [...document.querySelectorAll('.hero')];
    expect(cards.map((card) => card.querySelector('.fig')?.textContent)).toEqual([
      '₺2,03M',
      '₺1,20M',
      '₺608K',
      '₺252K',
    ]);
    expect(cards[3]).toHaveTextContent('2 iş');
    // Rows keep full amounts.
    expect(within(screen.getByRole('table', { name: 'İşler' })).getAllByText('₺285.000').length).toBeGreaterThan(0);
  });

  it('CB8_overdue_card_says_geciken_yok_at_zero', async () => {
    mockFetch(routes({ [`GET ${OPEN}`]: () => json(200, jobList([jobItem()])) }));
    renderApp('/isler', { signedIn: true });

    await screen.findByRole('heading', { name: 'Açık işler — ₺395K' });
    const card = document.querySelectorAll('.hero')[3]!;
    expect(card.querySelector('.fig')).toHaveTextContent('₺0');
    expect(card).toHaveTextContent('geciken yok');
  });

  it('CB8_loading_error_empty_heading_without_total', async () => {
    const pending = deferred<Response>();
    mockFetch(routes({ [`GET ${OPEN}`]: () => pending.promise }));
    const loading = renderApp('/isler', { signedIn: true });
    expect(await screen.findByText('İşler yükleniyor')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument();
    pending.resolve(json(500, { title: 'boom' }));
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(/^Açık işler$/);
    expect(await screen.findByRole('alert')).toHaveTextContent('İşler şu an yüklenemedi');
    loading.unmount();

    mockFetch(routes({ [`GET ${OPEN}`]: () => json(200, EMPTY_JOB_LIST) }));
    renderApp('/isler', { signedIn: true });
    expect(await screen.findByRole('heading', { level: 1, name: 'Açık işler' })).toBeInTheDocument();
  });

  it('CB9_no_result_heading_zero_total_and_no_heroes', async () => {
    const user = userEvent.setup();
    const searchPath = jobListPath({
      status: 'open',
      responsibleId: '',
      collection: 'all',
      search: 'yok',
      pageIndex: 0,
    });
    mockFetch(routes({ [`GET ${searchPath}`]: () => json(200, EMPTY_JOB_LIST) }));
    renderApp('/isler', { signedIn: true });
    await screen.findByRole('heading', { name: 'Açık işler — ₺800K' });
    await user.type(screen.getByRole('searchbox', { name: 'Ara' }), 'yok');

    expect(await screen.findByRole('heading', { name: 'Bu filtreyle iş bulunamadı' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Açık işler — ₺0');
    expect(screen.getByText('0 iş · Tüm tutarlar KDV hariç')).toBeInTheDocument();
    expect(document.querySelectorAll('.hero')).toHaveLength(0);
  });
});
