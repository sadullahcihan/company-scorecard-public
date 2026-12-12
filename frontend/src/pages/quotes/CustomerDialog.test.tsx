import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { customerListPath, quoteListPath } from '../../api/quotes';
import {
  ASLI,
  CUSTOMER_LIST,
  DETAIL_041,
  OPEN_ITEMS,
  SALES_ME,
  bodyOf,
  json,
  mockFetch,
  quoteList,
  renderApp,
} from '../../test/helpers';

const OPEN = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 0 });

function routes(extra: Record<string, () => Response> = {}) {
  return {
    'GET /api/me': () => json(200, SALES_ME),
    'GET /api/quotes/responsibles': () => json(200, [ASLI]),
    [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
    [`GET ${customerListPath}`]: () => json(200, CUSTOMER_LIST),
    'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    ...extra,
  };
}

async function openCustomerPanel(user: ReturnType<typeof userEvent.setup>) {
  await screen.findByText('Depo Otomasyon Sistemi');
  await user.click(screen.getByRole('button', { name: '+ Yeni Teklif' }));
  const dialog = await screen.findByRole('dialog', { name: 'Yeni teklif' });
  await user.click(within(dialog).getByRole('button', { name: '+ Yeni müşteri' }));
  return screen.findByRole('dialog', { name: 'Yeni müşteri' });
}

describe('CustomerDialog', () => {
  it('AC3_new_customer_is_added_and_selected_in_the_quote_form', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch(
      routes({
        'POST /api/customers': () =>
          json(201, { id: 'c-yeni', title: 'Yeni Tarım A.Ş.', contact: 'Kemal Yurt', tags: ['tarım', 'ege'] }),
      }),
    );
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openCustomerPanel(user);
    expect(within(dialog).getByRole('textbox', { name: 'Unvan' })).toHaveFocus();
    await user.type(within(dialog).getByRole('textbox', { name: 'Unvan' }), 'Yeni Tarım A.Ş.');
    await user.type(within(dialog).getByRole('textbox', { name: 'İletişim' }), 'Kemal Yurt');
    await user.type(within(dialog).getByRole('textbox', { name: 'Etiketler' }), 'tarım, ege, ');
    await user.click(within(dialog).getByRole('button', { name: 'Müşteriyi ekle' }));

    const form = await screen.findByRole('dialog', { name: 'Yeni teklif' });
    const select = within(form).getByRole('combobox', { name: 'Müşteri' });
    expect(select).toHaveValue('c-yeni');
    expect(within(select).getByRole('option', { name: 'Yeni Tarım A.Ş.' })).toBeInTheDocument();
    expect(select).toHaveFocus();
    const postIndex = fetchMock.mock.calls.findIndex((call) => (call[1] as RequestInit | undefined)?.method === 'POST');
    expect(bodyOf(fetchMock, postIndex)).toEqual({
      title: 'Yeni Tarım A.Ş.',
      contact: 'Kemal Yurt',
      tags: ['tarım', 'ege'],
    });
  });

  it('AC3_a_duplicate_name_is_refused_with_the_message_and_the_panel_stays_open', async () => {
    const user = userEvent.setup();
    mockFetch(routes({ 'POST /api/customers': () => json(400, { detail: 'Bu adla kayıtlı bir müşteri zaten var.' }) }));
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openCustomerPanel(user);
    await user.type(within(dialog).getByRole('textbox', { name: 'Unvan' }), 'KUZEY ENERJİ');
    await user.click(within(dialog).getByRole('button', { name: 'Müşteriyi ekle' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent('Bu adla kayıtlı bir müşteri zaten var.');
    expect(screen.getByRole('dialog', { name: 'Yeni müşteri' })).toBeInTheDocument();
  });

  it('AC3_a_missing_name_is_refused_before_sending', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch(routes());
    renderApp('/teklifler', { signedIn: true });

    const dialog = await openCustomerPanel(user);
    await user.click(within(dialog).getByRole('button', { name: 'Müşteriyi ekle' }));

    expect(await within(dialog).findByText('Unvan gerekli.', { selector: '.field-error' })).toBeInTheDocument();
    expect(fetchMock.mock.calls.some((call) => (call[1] as RequestInit | undefined)?.method === 'POST')).toBe(false);
  });

  it('AC3_cancelling_returns_to_the_quote_form_with_its_entries', async () => {
    const user = userEvent.setup();
    mockFetch(routes());
    renderApp('/teklifler', { signedIn: true });

    await screen.findByText('Depo Otomasyon Sistemi');
    await user.click(screen.getByRole('button', { name: '+ Yeni Teklif' }));
    const form = await screen.findByRole('dialog', { name: 'Yeni teklif' });
    await user.type(within(form).getByRole('textbox', { name: 'Başlık' }), 'Yarım kalan');
    await user.click(within(form).getByRole('button', { name: '+ Yeni müşteri' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Yeni müşteri' })).getByRole('button', { name: 'Vazgeç' }),
    );

    const back = await screen.findByRole('dialog', { name: 'Yeni teklif' });
    expect(within(back).getByRole('textbox', { name: 'Başlık' })).toHaveValue('Yarım kalan');
  });
});
