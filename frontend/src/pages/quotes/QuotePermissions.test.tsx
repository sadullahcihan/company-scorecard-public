import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { customerListPath, quoteListPath } from '../../api/quotes';
import {
  ASLI,
  CUSTOMER_LIST,
  DETAIL_041,
  DETAIL_046_DRAFT,
  EMPTY_QUOTE_LIST,
  FINANCE_ME,
  OPEN_ITEMS,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  json,
  mockFetch,
  quoteList,
  renderApp,
} from '../../test/helpers';

const OPEN = quoteListPath({ status: 'open', responsibleId: '', search: '', pageIndex: 0 });

function routes(me: unknown, extra: Record<string, () => Response> = {}) {
  return {
    'GET /api/me': () => json(200, me),
    'GET /api/quotes/responsibles': () => json(200, [ASLI]),
    [`GET ${OPEN}`]: () => json(200, quoteList(OPEN_ITEMS)),
    [`GET ${customerListPath}`]: () => json(200, CUSTOMER_LIST),
    'GET /api/quotes/q-041': () => json(200, DETAIL_041),
    'GET /api/quotes/q-046': () => json(200, DETAIL_046_DRAFT),
    ...extra,
  };
}

const WRITE_BUTTONS = ['+ Yeni Teklif', 'Revizyon ekle', 'Düzenle', 'Gönderildi olarak işaretle'];

describe('QuotePermissions', () => {
  it.each([
    ['Finance', FINANCE_ME],
    ['Viewer', VIEWER_ME],
  ])('AC10_%s_sees_the_pipeline_and_the_revision_chain_without_any_write_action', async (_role, me) => {
    const user = userEvent.setup();
    mockFetch(routes(me));
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByText('Depo Otomasyon Sistemi')).toBeInTheDocument();
    const panel = await screen.findByRole('complementary', { name: 'Teklif ayrıntısı' });
    await within(panel).findByText('TKF-2026-041 — Revizyon geçmişi');
    expect(within(panel).getAllByRole('listitem')).toHaveLength(3);
    expect(screen.queryByRole('button', { name: /Sonuçlandır/ })).not.toBeInTheDocument();
    for (const name of WRITE_BUTTONS) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();

    await user.click((await screen.findByText('Saha Veri Toplama')).closest('tr')!);
    await within(panel).findByText('TKF-2026-046 — Taslak');
    for (const name of WRITE_BUTTONS) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
  });

  it.each([
    ['Owner', OWNER_ME],
    ['Sales', SALES_ME],
  ])('AC10_%s_sees_the_write_actions', async (_role, me) => {
    mockFetch(routes(me));
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByRole('button', { name: '+ Yeni Teklif' })).toBeInTheDocument();
    expect(await screen.findByRole('button', { name: 'Revizyon ekle' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Sonuçlandır/ })).toBeInTheDocument();
  });

  it('AC10_a_Viewer_sees_the_empty_message_without_the_new_quote_action', async () => {
    mockFetch(routes(VIEWER_ME, { [`GET ${OPEN}`]: () => json(200, EMPTY_QUOTE_LIST) }));
    renderApp('/teklifler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Henüz teklif yok' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '+ Yeni Teklif' })).not.toBeInTheDocument();
  });

  it('AC10_a_403_from_the_API_shows_a_plain_message_and_keeps_the_quote', async () => {
    const user = userEvent.setup();
    mockFetch(routes(SALES_ME, { 'POST /api/quotes/q-046/send': () => json(403, { title: 'Forbidden' }) }));
    renderApp('/teklifler', { signedIn: true });

    await user.click((await screen.findByText('Saha Veri Toplama')).closest('tr')!);
    await user.click(await screen.findByRole('button', { name: 'Gönderildi olarak işaretle' }));

    expect(await screen.findByText('Bu işlem için yetkin yok.')).toBeInTheDocument();
    expect(screen.getByRole('complementary', { name: 'Teklif ayrıntısı' })).toHaveTextContent('TASLAK');
  });

  it('CB4_read_only_empty_card_is_wide_without_icon_or_action', async () => {
    mockFetch(routes(VIEWER_ME, { [`GET ${OPEN}`]: () => json(200, EMPTY_QUOTE_LIST) }));
    renderApp('/teklifler', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'Henüz teklif yok' })).closest('.state') as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    expect(card.querySelector('button')).toBeNull();
    expect(card).toHaveTextContent('Satış ekibi teklif açınca burada görünür.');
  });
});
