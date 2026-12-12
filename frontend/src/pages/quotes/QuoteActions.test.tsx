import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { customerListPath, quoteListPath } from '../../api/quotes';
import {
  ASLI,
  CUSTOMER_LIST,
  CLOSED_ITEMS,
  DETAIL_036_WON,
  DETAIL_041,
  JOB_DETAIL_006,
  OWNER_ME,
  DETAIL_046_DRAFT,
  OPEN_ITEMS,
  SALES_ME,
  bodyOf,
  json,
  mockFetch,
  quoteList,
  renderApp,
  type Handler,
} from '../../test/helpers';
import type { QuoteDetail } from '../../api/types';

const OPEN = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 0 });

function routes(extra: Record<string, Handler | Handler[]> = {}) {
  return {
    'GET /api/me': () => json(200, SALES_ME),
    'GET /api/quotes/responsibles': () => json(200, [ASLI]),
    [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
    [`GET ${customerListPath}`]: () => json(200, CUSTOMER_LIST),
    'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    'GET /api/quotes/q-046': () => json(200, DETAIL_046_DRAFT),
    ...extra,
  };
}

const lastPost = (fetchMock: ReturnType<typeof mockFetch>) =>
  fetchMock.mock.calls.findLastIndex((call) =>
    ['POST', 'PUT'].includes((call[1] as RequestInit | undefined)?.method ?? ''),
  );

async function panelOf(name: string) {
  const row = (await screen.findByText(name)).closest('tr')!;
  return row;
}

describe('QuoteActions', () => {
  it('AC4_draft_edit_sends_a_put_with_the_version_and_shows_the_edited_draft', async () => {
    const user = userEvent.setup();
    const edited: QuoteDetail = {
      ...DETAIL_046_DRAFT,
      title: 'Saha Veri Toplama v2',
      amount: 275000,
      version: 2,
      revisions: [{ ...DETAIL_046_DRAFT.revisions[0]!, amount: 275000 }],
    };
    const fetchMock = mockFetch(routes({ 'PUT /api/quotes/q-046': () => json(200, edited) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await panelOf('Saha Veri Toplama'));
    await screen.findByText('TKF-2026-046 — Taslak');
    // A draft shows its R0 from the quote row, marked editable (verify 0006 R1 V-2).
    expect(document.querySelector('ol.rev li .rn')).toHaveTextContent('R0');
    expect(screen.getByText(/düzenlenebilir/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    const dialog = await screen.findByRole('dialog', { name: 'Taslağı düzenle — TKF-2026-046' });
    const title = within(dialog).getByRole('textbox', { name: 'Başlık' });
    expect(title).toHaveValue('Saha Veri Toplama');
    expect(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' })).toHaveValue('260.000');
    expect(within(dialog).getByRole('combobox', { name: 'Müşteri' })).toHaveDisplayValue('Meridyen Tarım');
    await user.clear(title);
    await user.type(title, 'Saha Veri Toplama v2');
    await user.clear(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' }));
    await user.type(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' }), '275.000');
    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toMatchObject({
      customerId: 'c-meridyen',
      title: 'Saha Veri Toplama v2',
      amount: 275000,
      version: 1,
    });
    const panel = screen.getByRole('complementary', { name: 'Teklif ayrıntısı' });
    expect(within(panel).getAllByRole('listitem')).toHaveLength(1);
    expect(within(panel).getByText(/₺275\.000/)).toBeInTheDocument();
  });

  it('AC4_mark_as_sent_posts_send_with_the_version_and_the_quote_becomes_GÖNDERİLDİ', async () => {
    const user = userEvent.setup();
    const sent: QuoteDetail = {
      ...DETAIL_046_DRAFT,
      status: 'SENT',
      ageDays: 0,
      version: 2,
      sentAt: '2026-12-06T06:00:00Z',
    };
    const fetchMock = mockFetch(routes({ 'POST /api/quotes/q-046/send': () => json(200, sent) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await panelOf('Saha Veri Toplama'));
    await user.click(await screen.findByRole('button', { name: 'Gönderildi olarak işaretle' }));

    const panel = screen.getByRole('complementary', { name: 'Teklif ayrıntısı' });
    await waitFor(() => expect(within(panel).getByText('GÖNDERİLDİ')).toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({ version: 1 });
    expect(within(panel).getByText('TKF-2026-046 — Revizyon geçmişi')).toBeInTheDocument();
    expect(within(panel).getByRole('button', { name: 'Revizyon ekle' })).toBeInTheDocument();
    expect(within(panel).queryByRole('button', { name: 'Gönderildi olarak işaretle' })).not.toBeInTheDocument();
  });

  it('AC5_add_revision_posts_the_next_revision_with_its_note_and_lists_it_as_current', async () => {
    const user = userEvent.setup();
    const revised: QuoteDetail = {
      ...DETAIL_041,
      currentRevision: 3,
      amount: 380000,
      version: 8,
      revisions: [
        ...DETAIL_041.revisions.map((revision) => ({ ...revision, isCurrent: false })),
        {
          number: 3,
          amount: 380000,
          validUntil: '2026-12-31',
          scopeNote: DETAIL_041.scopeNote,
          changeNote: 'kurulum Ocak’a kaydı',
          createdAt: '2026-12-06T06:00:00Z',
          createdBy: ASLI,
          isCurrent: true,
        },
      ],
    };
    const fetchMock = mockFetch(routes({ 'POST /api/quotes/q-041/revisions': () => json(201, revised) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: 'Revizyon ekle' }));
    const dialog = await screen.findByRole('dialog', { name: 'Revizyon ekle — TKF-2026-041 · R3' });
    expect(dialog).toHaveTextContent('Geçerli sürüm R2: ₺395.000 · ödeme 3 taksite bölündü');
    const amount = within(dialog).getByRole('textbox', { name: 'Yeni tutar (₺, KDV hariç)' });
    await user.clear(amount);
    await user.type(amount, '380.000');
    await user.type(within(dialog).getByRole('textbox', { name: 'Değişiklik notu' }), 'kurulum Ocak’a kaydı');
    await user.click(within(dialog).getByRole('button', { name: 'R3 olarak kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({
      amount: 380000,
      validUntil: '2026-12-15',
      scopeNote: 'Depo otomasyonu, 60 gün teslim',
      changeNote: 'kurulum Ocak’a kaydı',
      version: 7,
    });
    const chain = within(screen.getByRole('complementary', { name: 'Teklif ayrıntısı' })).getAllByRole('listitem');
    expect(chain.map((item) => item.querySelector('.rn')?.textContent)).toEqual(['R0', 'R1', 'R2', 'R3']);
    expect(chain[3]).toHaveClass('cur');
    expect(chain[2]).not.toHaveClass('cur');
  });

  it('AC5_a_revision_without_a_note_shows_the_field_message', async () => {
    const user = userEvent.setup();
    mockFetch(
      routes({
        'POST /api/quotes/q-041/revisions': () =>
          json(400, { errors: [{ property: 'ChangeNote', errors: ['Değişiklik notu gerekli.'] }] }),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: 'Revizyon ekle' }));
    const dialog = await screen.findByRole('dialog');
    await user.click(within(dialog).getByRole('button', { name: 'R3 olarak kaydet' }));

    const note = within(dialog).getByRole('textbox', { name: 'Değişiklik notu' });
    await waitFor(() => expect(note).toHaveAttribute('aria-invalid', 'true'));
    expect(note).toHaveAccessibleDescription('Değişiklik notu gerekli.');
    expect(within(dialog).getByRole('alert')).toHaveTextContent('Formda 1 hata var.');
  });

  it('AC6_won_is_a_confirmation_that_names_the_contract_amount_and_posts_WON', async () => {
    const user = userEvent.setup();
    const won: QuoteDetail = {
      ...DETAIL_041,
      status: 'WON',
      ageDays: null,
      closedAt: '2026-12-06T06:00:00Z',
      closedBy: ASLI,
      contractAmount: 395000,
      version: 8,
    };
    const fetchMock = mockFetch(
      routes({
        [`GET ${OPEN}`]: [() => json(200, quoteList(OPEN_ITEMS)), () => json(200, quoteList(OPEN_ITEMS.slice(1)))],
        'POST /api/quotes/q-041/close': () => json(200, won),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    const trigger = await screen.findByRole('button', { name: /Sonuçlandır/ });
    await user.click(trigger);
    await user.click(screen.getByRole('button', { name: 'Kazanıldı' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-041 kazanıldı olarak kapatılsın mı?' });
    expect(dialog).toHaveTextContent('Sözleşme tutarı son sürümün tutarı olur: ₺395.000 (R2)');
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toHaveFocus();
    await user.click(within(dialog).getByRole('button', { name: 'Kazanıldı olarak kapat' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({ outcome: 'WON', version: 7 });
    await waitFor(() =>
      expect(screen.queryByText('Depo Otomasyon Sistemi', { selector: 'b' })).not.toBeInTheDocument(),
    );
  });

  it('AC1_won_confirmation_names_job_number', async () => {
    const user = userEvent.setup();
    mockFetch(routes({ 'GET /api/jobs/next-number': () => json(200, { number: 'IS-007' }) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: /Sonuçlandır/ }));
    await user.click(screen.getByRole('button', { name: 'Kazanıldı' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-041 kazanıldı olarak kapatılsın mı?' });

    expect(await within(dialog).findByText(/Kapanınca İŞ-007 numaralı iş açılır\./)).toBeInTheDocument();
    expect(dialog).not.toHaveTextContent(/sürümüyle/);
  });

  it('AC1_won_confirmation_without_a_number_says_it_is_given_automatically_and_still_closes', async () => {
    const user = userEvent.setup();
    const won: QuoteDetail = { ...DETAIL_041, status: 'WON', ageDays: null, contractAmount: 395000, version: 8 };
    const fetchMock = mockFetch(
      routes({
        'GET /api/jobs/next-number': () => json(500, { title: 'boom' }),
        'POST /api/quotes/q-041/close': () => json(200, won),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: /Sonuçlandır/ }));
    await user.click(screen.getByRole('button', { name: 'Kazanıldı' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-041 kazanıldı olarak kapatılsın mı?' });
    expect(await within(dialog).findByText(/iş numarası otomatik verilir/)).toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Kazanıldı olarak kapat' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({ outcome: 'WON', version: 7 });
  });

  it('AC1_panel_links_job', async () => {
    const user = userEvent.setup();
    const closedPath = quoteListPath({ status: 'closed', responsibleId: '', search: '', pageIndex: 0 });
    mockFetch(
      routes({
        [`GET ${closedPath}`]: () => json(200, quoteList([CLOSED_ITEMS[0]!])),
        'GET /api/quotes/q-036': () => json(200, DETAIL_036_WON),
        'GET /api/jobs/by-number/IS-007': () => json(200, JOB_DETAIL_006),
        'GET /api/me': () => json(200, OWNER_ME),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: /Durum/ }));
    await user.click(screen.getByRole('option', { name: 'Kapanan' }));
    const link = await screen.findByRole('link', { name: 'İŞ-007 → işi aç' });
    expect(link).toHaveAttribute('href', '/isler/IS-007');
    await user.click(link);

    expect(window.location.pathname).toBe('/isler/IS-007');
  });

  it('AC6_lost_needs_a_reason_from_a_labelled_radio_group_then_posts_reason_and_note', async () => {
    const user = userEvent.setup();
    const lost: QuoteDetail = {
      ...DETAIL_041,
      status: 'LOST',
      ageDays: null,
      lostReason: 'COMPETITOR',
      lostNote: 'Rakip %8 daha düşük',
      closedAt: '2026-12-06T06:00:00Z',
      closedBy: ASLI,
      version: 8,
    };
    const fetchMock = mockFetch(routes({ 'POST /api/quotes/q-041/close': () => json(200, lost) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: /Sonuçlandır/ }));
    await user.click(screen.getByRole('button', { name: 'Kaybedildi' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-041 kaybedildi' });
    const group = within(dialog).getByRole('group', { name: 'Kayıp nedeni (zorunlu)' });
    expect(
      within(group)
        .getAllByRole('radio')
        .map((radio) => radio.parentElement?.textContent?.trim()),
    ).toEqual(['Fiyat', 'Rakip', 'Zamanlama', 'Diğer']);

    await user.click(within(dialog).getByRole('button', { name: 'Kaybedildi olarak kapat' }));
    expect(await within(dialog).findByText('Kayıp nedeni seçilmeli.')).toBeInTheDocument();
    expect(fetchMock.mock.calls.some((call) => (call[1] as RequestInit | undefined)?.method === 'POST')).toBe(false);

    await user.click(within(group).getByRole('radio', { name: 'Rakip' }));
    await user.type(within(dialog).getByRole('textbox', { name: 'Not (isteğe bağlı)' }), 'Rakip %8 daha düşük');
    await user.click(within(dialog).getByRole('button', { name: 'Kaybedildi olarak kapat' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({
      outcome: 'LOST',
      lostReason: 'COMPETITOR',
      lostNote: 'Rakip %8 daha düşük',
      version: 7,
    });
    expect(screen.getByRole('complementary', { name: 'Teklif ayrıntısı' })).toHaveTextContent('Rakip');
  });

  it('AC6_abandoned_posts_the_outcome_without_a_reason', async () => {
    const user = userEvent.setup();
    const abandoned: QuoteDetail = {
      ...DETAIL_041,
      status: 'ABANDONED',
      ageDays: null,
      closedAt: '2026-12-06T06:00:00Z',
      closedBy: ASLI,
      version: 8,
    };
    const fetchMock = mockFetch(routes({ 'POST /api/quotes/q-041/close': () => json(200, abandoned) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: /Sonuçlandır/ }));
    await user.click(screen.getByRole('button', { name: 'Vazgeçildi' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-041 vazgeçildi olarak kapatılsın mı?' });
    expect(within(dialog).queryByRole('radio')).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeçildi olarak kapat' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({ outcome: 'ABANDONED', version: 7 });
  });

  it('AC6_a_draft_can_be_abandoned', async () => {
    const user = userEvent.setup();
    const abandoned: QuoteDetail = {
      ...DETAIL_046_DRAFT,
      status: 'ABANDONED',
      closedAt: '2026-12-06T06:00:00Z',
      closedBy: ASLI,
      version: DETAIL_046_DRAFT.version + 1,
    };
    const fetchMock = mockFetch(routes({ 'POST /api/quotes/q-046/close': () => json(200, abandoned) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click(await panelOf('Saha Veri Toplama'));
    await screen.findByText('TKF-2026-046 — Taslak');
    await user.click(screen.getByRole('button', { name: 'Vazgeçildi' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'TKF-2026-046 vazgeçildi olarak kapatılsın mı?' });
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeçildi olarak kapat' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, lastPost(fetchMock))).toEqual({ outcome: 'ABANDONED', version: DETAIL_046_DRAFT.version });
  });

  it('AC11_closing_dialog_returns_focus_to_the_Sonuçlandır_button_on_Escape', async () => {
    const user = userEvent.setup();
    mockFetch(routes());
    renderApp('/teklifler', { signedIn: true });

    const trigger = await screen.findByRole('button', { name: /Sonuçlandır/ });
    await user.click(trigger);
    await user.click(screen.getByRole('button', { name: 'Vazgeçildi' }));
    await screen.findByRole('alertdialog');
    await user.keyboard('{Escape}');

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Sonuçlandır/ })).toHaveFocus();
  });

  it('AC7_a_conflict_opens_the_changed_in_the_meantime_dialog_and_refreshing_reloads_the_quote', async () => {
    const user = userEvent.setup();
    const reloaded: QuoteDetail = {
      ...DETAIL_041,
      currentRevision: 3,
      amount: 390000,
      version: 9,
      revisions: [
        ...DETAIL_041.revisions.map((revision) => ({ ...revision, isCurrent: false })),
        { ...DETAIL_041.revisions[2]!, number: 3, amount: 390000, changeNote: 'başkası ekledi', isCurrent: true },
      ],
    };
    const fetchMock = mockFetch(
      routes({
        'POST /api/quotes/q-041/revisions': () =>
          json(409, { title: 'Conflict', detail: 'Teklif bu arada değişti. Yenileyip yeniden deneyin.' }),
        'GET /api/quotes/q-041': [() => json(200, DETAIL_041), () => json(200, reloaded)],
        [`GET ${OPEN}`]: [() => json(200, quoteList(OPEN_ITEMS)), () => json(200, quoteList(OPEN_ITEMS))],
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    await user.click(await screen.findByRole('button', { name: 'Revizyon ekle' }));
    const form = await screen.findByRole('dialog');
    await user.type(within(form).getByRole('textbox', { name: 'Değişiklik notu' }), 'not');
    await user.click(within(form).getByRole('button', { name: 'R3 olarak kaydet' }));

    const conflict = await screen.findByRole('alertdialog', { name: 'Teklif bu arada değişti' });
    expect(conflict).toHaveTextContent('Değişikliğin kaydedilmedi.');
    expect(screen.queryByRole('dialog', { name: /Revizyon ekle/ })).not.toBeInTheDocument();
    await user.click(within(conflict).getByRole('button', { name: 'Teklifi yenile' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(await screen.findByText('R3', { selector: '.rn' })).toBeInTheDocument();
    expect(fetchMock.mock.calls.filter((call) => String(call[0]) === '/api/quotes/q-041')).toHaveLength(2);
  });

  it('AC7_a_conflict_on_send_opens_the_same_dialog', async () => {
    const user = userEvent.setup();
    mockFetch(
      routes({
        'POST /api/quotes/q-046/send': () =>
          json(409, { title: 'Conflict', detail: 'Teklif bu arada değişti. Yenileyip yeniden deneyin.' }),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    await user.click(await panelOf('Saha Veri Toplama'));
    await user.click(await screen.findByRole('button', { name: 'Gönderildi olarak işaretle' }));

    expect(await screen.findByRole('alertdialog', { name: 'Teklif bu arada değişti' })).toBeInTheDocument();
  });
});
