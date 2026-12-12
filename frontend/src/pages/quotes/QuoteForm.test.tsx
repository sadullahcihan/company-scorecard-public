import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { customerListPath, quoteListPath } from '../../api/quotes';
import {
  ASLI,
  CUSTOMER_LIST,
  DETAIL_041,
  type Handler,
  OPEN_ITEMS,
  SALES_ME,
  bodyOf,
  json,
  mockFetch,
  quoteItem,
  quoteList,
  renderApp,
} from '../../test/helpers';

const OPEN = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 0 });

const NEW_QUOTE = {
  ...DETAIL_041,
  id: 'q-047',
  number: 'TKF-2026-047',
  title: 'Sulama Otomasyonu',
  customer: { id: 'c-meridyen', title: 'Meridyen Tarım' },
  currentRevision: 0,
  amount: 310000,
  status: 'DRAFT' as const,
  ageDays: 0,
  validUntil: '2026-12-31',
  version: 1,
  scopeNote: 'Pompa istasyonu + uzaktan izleme',
  revisions: [
    {
      number: 0,
      amount: 310000,
      validUntil: '2026-12-31',
      scopeNote: 'Pompa istasyonu + uzaktan izleme',
      changeNote: null,
      createdAt: '2026-12-06T06:00:00Z',
      createdBy: ASLI,
      isCurrent: true,
    },
  ],
};

function routes(extra: Record<string, Handler | Handler[]> = {}) {
  return {
    'GET /api/me': () => json(200, SALES_ME),
    'GET /api/quotes/responsibles': () => json(200, [ASLI]),
    [`GET ${customerListPath}`]: () => json(200, CUSTOMER_LIST),
    'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    ...extra,
  };
}

async function openForm(user: ReturnType<typeof userEvent.setup>) {
  await screen.findByText('Depo Otomasyon Sistemi');
  await user.click(screen.getByRole('button', { name: '+ Yeni Teklif' }));
  return screen.findByRole('dialog', { name: 'Yeni teklif' });
}

describe('QuoteForm', () => {
  it('AC1_new_quote_form_creates_a_draft_and_selects_it', async () => {
    const user = userEvent.setup();
    const created = quoteItem({ ...NEW_QUOTE });
    const fetchMock = mockFetch(
      routes({
        [`GET ${OPEN}`]: [() => json(200, quoteList(OPEN_ITEMS)), () => json(200, quoteList([created, ...OPEN_ITEMS]))],
        'POST /api/quotes': () => json(201, NEW_QUOTE),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openForm(user);
    expect(within(dialog).getByRole('combobox', { name: 'Müşteri' })).toHaveFocus();
    expect(dialog).toHaveTextContent('Sorumlu: Aslı Demir');
    await user.selectOptions(within(dialog).getByRole('combobox', { name: 'Müşteri' }), 'Meridyen Tarım');
    await user.type(within(dialog).getByRole('textbox', { name: 'Başlık' }), 'Sulama Otomasyonu');
    await user.type(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' }), '310.000');
    fireEvent.change(within(dialog).getByLabelText('Geçerlilik tarihi'), { target: { value: '2026-12-31' } });
    await user.type(within(dialog).getByRole('textbox', { name: 'Kapsam notu' }), 'Pompa istasyonu + uzaktan izleme');
    await user.click(within(dialog).getByRole('button', { name: 'Taslak olarak kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    const postIndex = fetchMock.mock.calls.findIndex((call) => (call[1] as RequestInit | undefined)?.method === 'POST');
    expect(bodyOf(fetchMock, postIndex)).toEqual({
      customerId: 'c-meridyen',
      title: 'Sulama Otomasyonu',
      amount: 310000,
      validUntil: '2026-12-31',
      scopeNote: 'Pompa istasyonu + uzaktan izleme',
    });
    const panel = await screen.findByRole('complementary', { name: 'Teklif ayrıntısı' });
    expect(panel).toHaveTextContent('TKF-2026-047 — Taslak');
    expect(panel).toHaveTextContent('TASLAK');
    expect(await screen.findByText('Sulama Otomasyonu', { selector: 'b' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ Yeni Teklif' })).toHaveFocus();
  });

  it('AC2_server_validation_shows_summary_message_per_field_and_focuses_the_summary', async () => {
    const user = userEvent.setup();
    mockFetch(
      routes({
        [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
        'POST /api/quotes': () =>
          json(400, {
            errors: [
              { property: 'CustomerId', errors: ['Müşteri seçilmeli.'] },
              { property: 'Title', errors: ['Başlık gerekli.'] },
              { property: 'ValidUntil', errors: ['Geçerlilik tarihi gerekli.'] },
            ],
          }),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openForm(user);
    await user.type(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' }), '1.000');
    await user.click(within(dialog).getByRole('button', { name: 'Taslak olarak kaydet' }));

    const summary = await within(dialog).findByRole('alert');
    expect(summary).toHaveTextContent('Formda 3 hata var. Düzeltip yeniden dene.');
    expect(summary).toHaveFocus();
    const title = within(dialog).getByRole('textbox', { name: 'Başlık' });
    expect(title).toHaveAttribute('aria-invalid', 'true');
    expect(title).toHaveAccessibleDescription('Başlık gerekli.');
    expect(within(dialog).getByRole('combobox', { name: 'Müşteri' })).toHaveAccessibleDescription(
      /Müşteri seçilmeli\./,
    );
    expect(within(dialog).getByLabelText('Geçerlilik tarihi')).toHaveAccessibleDescription(
      'Geçerlilik tarihi gerekli.',
    );
    expect(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' })).not.toHaveAttribute('aria-invalid');
  });

  it('AC2_amount_that_is_not_a_number_is_refused_before_sending', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch(routes({ [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)) }));
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openForm(user);
    await user.type(within(dialog).getByRole('textbox', { name: 'Tutar (₺, KDV hariç)' }), 'çok');
    await user.click(within(dialog).getByRole('button', { name: 'Taslak olarak kaydet' }));

    expect(
      await within(dialog).findByText('Tutar geçerli bir sayı olmalı.', { selector: '.field-error' }),
    ).toBeInTheDocument();
    expect(within(dialog).getByRole('alert')).toHaveTextContent('Formda 1 hata var.');
    expect(fetchMock.mock.calls.some((call) => (call[1] as RequestInit | undefined)?.method === 'POST')).toBe(false);
  });

  it('AC11_form_keeps_focus_inside_closes_on_Escape_and_returns_focus_to_the_opener', async () => {
    const user = userEvent.setup();
    mockFetch(routes({ [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)) }));
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openForm(user);
    expect(dialog).toHaveAttribute('aria-modal', 'true');
    for (let i = 0; i < 12; i += 1) {
      await user.tab();
      expect(dialog.contains(document.activeElement)).toBe(true);
    }
    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ Yeni Teklif' })).toHaveFocus();
  });
});
