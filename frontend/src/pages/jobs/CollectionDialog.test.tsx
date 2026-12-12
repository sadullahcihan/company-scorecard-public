import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  FINANCE_ME,
  JOB_DETAIL_006,
  JOB_DETAIL_006_INVOICED,
  bodyOf,
  json,
  jobCollection,
  mockFetch,
  renderApp,
} from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';
const POST = 'POST /api/jobs/j-006/invoices/inv-1/collections';

async function openCollectionDialog(user: ReturnType<typeof userEvent.setup>) {
  renderApp('/isler/IS-006', { signedIn: true });
  await user.click(await screen.findByRole('button', { name: 'Tahsilat ekle — Peşinat' }));
  return screen.getByRole('dialog', { name: 'Tahsilat ekle — Peşinat · FT-2026-118' });
}

describe('CollectionDialog', () => {
  it('AC6_partial_collection_shows_the_servers_remaining_sends_the_parsed_amount_and_refreshes', async () => {
    const user = userEvent.setup();
    const after = {
      ...JOB_DETAIL_006_INVOICED,
      version: 10,
      collectedAmount: 106000.25,
      planItems: [
        {
          ...JOB_DETAIL_006_INVOICED.planItems[0]!,
          collectedAmount: 106000.25,
          remainingAmount: 12499.75,
          invoices: [
            {
              ...JOB_DETAIL_006_INVOICED.planItems[0]!.invoices[0]!,
              collectedAmount: 106000.25,
              remainingAmount: 12499.75,
              collections: [
                ...JOB_DETAIL_006_INVOICED.planItems[0]!.invoices[0]!.collections,
                jobCollection({ id: 'col-2', date: '2026-12-06', amount: 56000.25, note: 'Havale, 2. kısım' }),
              ],
            },
          ],
        },
        ...JOB_DETAIL_006_INVOICED.planItems.slice(1),
      ],
    };
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006_INVOICED),
      [POST]: () => json(201, after),
    });
    const dialog = await openCollectionDialog(user);

    expect(dialog).toHaveTextContent('Fatura ₺118.500 · tahsil edilen ₺50.000 · kalan ₺68.500');
    expect(within(dialog).getByLabelText('Tahsilat tarihi')).toHaveValue('2026-12-06');
    await user.type(within(dialog).getByLabelText('Tutar (₺)'), '56.000,25');
    await user.type(within(dialog).getByLabelText('Not (isteğe bağlı)'), ' Havale, 2. kısım ');
    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, 2)).toEqual({
      date: '2026-12-06',
      amount: 56000.25,
      note: 'Havale, 2. kısım',
      version: 9,
    });
    const row = screen.getByText('Peşinat').closest('tr')!;
    expect(row).toHaveTextContent('₺12.500'); // the remaining the server answered (never computed here)
    expect(row).toHaveTextContent('Havale, 2. kısım');
    expect(within(row).getAllByText(/Havale/)).toHaveLength(2); // both collection lines inline
  });

  it('AC6_overpayment_refused_by_the_server_names_the_remaining_and_nothing_changes', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006_INVOICED),
      [POST]: () =>
        new Response(
          JSON.stringify({
            title: 'Validation',
            status: 400,
            errors: [{ property: 'amount', errors: ['Tahsilat tutarı kalan tutarı (₺68.500,00) aşıyor.'] }],
          }),
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    });
    const dialog = await openCollectionDialog(user);
    await user.type(within(dialog).getByLabelText('Tutar (₺)'), '200.000');

    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı kaydet' }));

    expect(await within(dialog).findByText('Tahsilat tutarı kalan tutarı (₺68.500,00) aşıyor.')).toBeInTheDocument();
    expect(within(dialog).getByRole('alert')).toHaveFocus();
    // The overpayment banner (B-30): keyed on the server message containing "aşıyor", it says nothing was saved.
    expect(within(dialog).getByRole('alert')).toHaveTextContent('Tutar kalan tutarı aşıyor. Hiçbir şey kaydedilmedi.');
    expect(within(dialog).getByLabelText('Tutar (₺)')).toHaveAttribute('aria-invalid', 'true');
    expect(within(dialog).getByLabelText('Tutar (₺)')).toHaveValue('200.000'); // kept for correction
    // The page behind still shows the unchanged figures.
    const row = screen.getByText('Peşinat').closest('tr')!;
    expect(row).toHaveTextContent('₺68.500');
  });

  it.each([
    ['', 'Tutar geçerli bir sayı olmalı.'],
    ['abc', 'Tutar geçerli bir sayı olmalı.'],
    ['0', 'Tutar sıfırdan büyük olmalı.'],
  ])('AC6_amount_%j_is_refused_before_anything_is_sent', async (typed, message) => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006_INVOICED),
    });
    const dialog = await openCollectionDialog(user);
    if (typed !== '') await user.type(within(dialog).getByLabelText('Tutar (₺)'), typed);

    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı kaydet' }));

    expect(await within(dialog).findByText(message)).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('AC13_conflict_dialog', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: [() => json(200, JOB_DETAIL_006_INVOICED), () => json(200, { ...JOB_DETAIL_006_INVOICED, version: 12 })],
      [POST]: () => json(409, { title: 'Conflict', detail: 'İş bu arada değişti. Yenileyip yeniden deneyin.' }),
    });
    const dialog = await openCollectionDialog(user);
    await user.type(within(dialog).getByLabelText('Tutar (₺)'), '10.000');

    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı kaydet' }));

    const conflict = await screen.findByRole('alertdialog', { name: 'İş bu arada değişti' });
    expect(conflict).toHaveTextContent('Değişikliğin kaydedilmedi.');
    expect(screen.queryByRole('dialog', { name: /Tahsilat ekle/ })).not.toBeInTheDocument();
    await user.click(within(conflict).getByRole('button', { name: 'İşi yenile' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    // After the refresh the action works again on the fresh version.
    expect(await screen.findByRole('button', { name: 'Tahsilat ekle — Peşinat' })).toBeInTheDocument();
  });

  it('AC6_a_fully_collected_item_offers_no_more_collections', async () => {
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () =>
        json(200, {
          ...JOB_DETAIL_006,
          planItems: [
            {
              ...JOB_DETAIL_006_INVOICED.planItems[0]!,
              state: 'COLLECTED',
              collectedAmount: 118500,
              remainingAmount: 0,
              invoices: [
                { ...JOB_DETAIL_006_INVOICED.planItems[0]!.invoices[0]!, collectedAmount: 118500, remainingAmount: 0 },
              ],
            },
          ],
        }),
    });
    renderApp('/isler/IS-006', { signedIn: true });

    await screen.findByText('Peşinat');
    expect(screen.queryByRole('button', { name: 'Tahsilat ekle — Peşinat' })).not.toBeInTheDocument();
  });
});
