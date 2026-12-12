import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  FINANCE_ME,
  JOB_DETAIL_006,
  JOB_DETAIL_006_INVOICED,
  bodyOf,
  json,
  jobInvoice,
  mockFetch,
  planItem,
  renderApp,
} from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';
const POST = 'POST /api/jobs/j-006/plan-items/pi-1/invoice';

async function openInvoiceDialog(user: ReturnType<typeof userEvent.setup>) {
  renderApp('/isler/IS-006', { signedIn: true });
  await user.click(await screen.findByRole('button', { name: 'Fatura kes — Peşinat' }));
  return screen.getByRole('dialog', { name: 'Fatura kes — Peşinat (₺118.500)' });
}

describe('InvoiceDialog', () => {
  it('AC5_invoice_sends_number_date_and_the_items_own_amount_and_shows_the_refreshed_job', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006),
      [POST]: () => json(201, JOB_DETAIL_006_INVOICED),
    });
    const dialog = await openInvoiceDialog(user);

    // The amount is the item's and cannot be typed; the due date follows the job's term (advisory).
    expect(within(dialog).getByLabelText('Fatura tutarı (₺, KDV hariç)')).toHaveAttribute('readonly');
    expect(within(dialog).getByLabelText('Fatura tarihi')).toHaveValue('2026-12-06');
    expect(within(dialog).getByLabelText('Vade')).toHaveValue('05.01.2027');
    await user.type(within(dialog).getByLabelText('Fatura numarası'), '  FT-2026-118 ');
    await user.click(within(dialog).getByRole('button', { name: 'Faturayı kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    const body = bodyOf(fetchMock, 2);
    expect(body).toEqual({ number: 'FT-2026-118', invoiceDate: '2026-12-06', amount: 118500, version: 5 });
    const row = screen.getByText('Peşinat').closest('tr')!;
    expect(within(row).getByText('KISMEN TAHSİL')).toBeInTheDocument();
    expect(row).toHaveTextContent('FT-2026-118');
  });

  it('AC5_invoice_field_errors_from_the_server_land_under_their_fields_and_focus_the_summary', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006),
      [POST]: () =>
        new Response(
          JSON.stringify({
            title: 'Validation',
            status: 400,
            errors: [
              { property: 'number', errors: ['Bu fatura numarası kullanılmış.'] },
              { property: 'invoiceDate', errors: ['Fatura tarihi bugünden sonra olamaz.'] },
            ],
          }),
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    });
    const dialog = await openInvoiceDialog(user);
    await user.type(within(dialog).getByLabelText('Fatura numarası'), 'FT-1');

    await user.click(within(dialog).getByRole('button', { name: 'Faturayı kaydet' }));

    const summary = await within(dialog).findByRole('alert');
    expect(summary).toHaveTextContent('Formda 2 hata var. Düzeltip yeniden dene.');
    expect(summary).toHaveFocus();
    const number = within(dialog).getByLabelText('Fatura numarası');
    expect(number).toHaveAttribute('aria-invalid', 'true');
    expect(number.getAttribute('aria-describedby')).toBe(
      within(dialog).getByText('Bu fatura numarası kullanılmış.').id,
    );
    expect(within(dialog).getByText('Fatura tarihi bugünden sonra olamaz.')).toBeInTheDocument();
    expect(screen.getByRole('dialog')).toBeInTheDocument(); // stays open with what was typed
    expect(number).toHaveValue('FT-1');
  });

  it('AC5_an_empty_number_is_refused_before_anything_is_sent', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006),
    });
    const dialog = await openInvoiceDialog(user);

    await user.click(within(dialog).getByRole('button', { name: 'Faturayı kaydet' }));

    expect(await within(dialog).findByText('Fatura numarası gerekli.')).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(2); // me + job: no write
  });

  it('AC18_esc_closes_and_focus_returns_to_the_opener', async () => {
    const user = userEvent.setup();
    mockFetch({ 'GET /api/me': () => json(200, FINANCE_ME), [URL]: () => json(200, JOB_DETAIL_006) });
    const dialog = await openInvoiceDialog(user);
    expect(dialog).toContainElement(document.activeElement as HTMLElement); // focus moved in

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Fatura kes — Peşinat' })).toHaveFocus();
  });

  it('AC5_an_item_whose_invoice_was_cancelled_offers_a_new_invoice', async () => {
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () =>
        json(200, {
          ...JOB_DETAIL_006,
          planItems: [
            planItem({
              invoices: [
                jobInvoice({
                  cancelled: {
                    at: '2026-12-02T09:00:00Z',
                    by: { id: 'u-selim', fullName: 'Selim Boreas' },
                    reason: 'Yanlış unvan',
                  },
                }),
              ],
            }),
            ...JOB_DETAIL_006.planItems.slice(1),
          ],
        }),
    });
    renderApp('/isler/IS-006', { signedIn: true });

    const row = (await screen.findByText('Peşinat')).closest('tr')!;
    expect(within(row).getByText(/iptal/)).toBeInTheDocument();
    expect(row).toHaveTextContent('Selim Boreas');
    expect(row).toHaveTextContent('Yanlış unvan');
    expect(within(row).getByRole('button', { name: 'Fatura kes — Peşinat' })).toBeInTheDocument();
  });
});
