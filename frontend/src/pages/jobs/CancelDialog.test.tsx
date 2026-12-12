import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  FINANCE_ME,
  JOB_DETAIL_006,
  JOB_DETAIL_006_INVOICED,
  SELIM,
  bodyOf,
  json,
  jobCollection,
  jobInvoice,
  mockFetch,
  planItem,
  renderApp,
} from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';
const CANCELLED = { at: '2026-12-06T07:00:00Z', by: SELIM, reason: 'Yanlış fatura seçildi' };

describe('CancelDialog', () => {
  it('AC8_cancelling_a_collection_needs_a_reason_keeps_the_record_visible_and_marks_it', async () => {
    const user = userEvent.setup();
    const original = JOB_DETAIL_006_INVOICED.planItems[0]!;
    const cancelled = {
      ...JOB_DETAIL_006_INVOICED,
      version: 10,
      collectedAmount: 0,
      planItems: [
        {
          ...original,
          state: 'INVOICED' as const,
          collectedAmount: 0,
          remainingAmount: 118500,
          invoices: [
            {
              ...original.invoices[0]!,
              collectedAmount: 0,
              remainingAmount: 118500,
              collections: [jobCollection({ note: 'Havale, 1. kısım', cancelled: CANCELLED })],
            },
          ],
        },
        ...JOB_DETAIL_006_INVOICED.planItems.slice(1),
      ],
    };
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006_INVOICED),
      'POST /api/jobs/j-006/collections/col-1/cancel': () => json(200, cancelled),
    });
    renderApp('/isler/IS-006', { signedIn: true });
    await user.click(await screen.findByRole('button', { name: /^Tahsilatı düzelt/ }));
    const dialog = screen.getByRole('alertdialog', { name: 'Tahsilat iptal edilsin mi?' });
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toHaveFocus(); // the safe choice

    // The reason is required: nothing is sent without it.
    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı iptal et' }));
    expect(await within(dialog).findByText('İptal gerekçesi gerekli.')).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(2);

    await user.type(within(dialog).getByLabelText('İptal nedeni (zorunlu)'), ' Yanlış fatura seçildi ');
    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı iptal et' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, 2)).toEqual({ reason: 'Yanlış fatura seçildi', version: 9 });
    const row = screen.getByText('Peşinat').closest('tr')!;
    expect(within(row).getByText('FATURALANDI')).toBeInTheDocument(); // the remaining is open again (server state)
    expect(row).toHaveTextContent('Havale, 1. kısım'); // still visible ...
    expect(row).toHaveTextContent('iptal'); // ... marked cancelled with who, when and why
    expect(row).toHaveTextContent('Selim Boreas');
    expect(row).toHaveTextContent('Yanlış fatura seçildi');
    expect(within(row).queryByRole('button', { name: /^Tahsilatı düzelt/ })).not.toBeInTheDocument();
  });

  it('AC8_cancelling_an_invoice_is_offered_only_without_active_collections_and_returns_the_item_to_planned', async () => {
    const user = userEvent.setup();
    const invoiced = {
      ...JOB_DETAIL_006,
      planItems: [planItem({ state: 'INVOICED', invoices: [jobInvoice()] }), ...JOB_DETAIL_006.planItems.slice(1)],
    };
    const cancelled = {
      ...invoiced,
      version: 6,
      planItems: [planItem({ invoices: [jobInvoice({ cancelled: CANCELLED })] }), ...JOB_DETAIL_006.planItems.slice(1)],
    };
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, invoiced),
      'POST /api/jobs/j-006/invoices/inv-1/cancel': () => json(200, cancelled),
    });
    renderApp('/isler/IS-006', { signedIn: true });
    await user.click(await screen.findByRole('button', { name: 'Faturayı düzelt — FT-2026-118' }));
    const dialog = screen.getByRole('alertdialog', { name: 'Fatura iptal edilsin mi?' });
    expect(dialog).toHaveTextContent('FT-2026-118');
    expect(dialog).toHaveTextContent('fatura numarası yeniden kullanılamaz');

    await user.type(within(dialog).getByLabelText('İptal nedeni (zorunlu)'), 'Yanlış fatura seçildi');
    await user.click(within(dialog).getByRole('button', { name: 'Faturayı iptal et' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, 2)).toEqual({ reason: 'Yanlış fatura seçildi', version: 5 });
    const row = screen.getByText('Peşinat').closest('tr')!;
    expect(within(row).getByText('PLANLANDI')).toBeInTheDocument();
    expect(row).toHaveTextContent('FT-2026-118 · iptal');
    expect(within(row).getByRole('button', { name: 'Fatura kes — Peşinat' })).toBeInTheDocument(); // a new invoice may follow
  });

  it('AC8_an_invoice_with_an_active_collection_cannot_be_cancelled_from_the_screen', async () => {
    mockFetch({ 'GET /api/me': () => json(200, FINANCE_ME), [URL]: () => json(200, JOB_DETAIL_006_INVOICED) });
    renderApp('/isler/IS-006', { signedIn: true });

    const button = await screen.findByRole('button', { name: 'Faturayı düzelt — FT-2026-118' });

    expect(button).toBeDisabled();
    expect(button).toHaveAttribute('title', 'Önce tahsilatları iptal et');
  });

  it('AC8_a_server_refusal_stays_in_the_dialog_and_esc_returns_focus_to_the_opener', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006_INVOICED),
      'POST /api/jobs/j-006/collections/col-1/cancel': () =>
        new Response(
          JSON.stringify({ title: 'Bad Request', status: 400, detail: 'Bu tahsilat zaten iptal edilmiş.' }),
          {
            status: 400,
            headers: { 'Content-Type': 'application/problem+json' },
          },
        ),
    });
    renderApp('/isler/IS-006', { signedIn: true });
    const opener = await screen.findByRole('button', { name: /^Tahsilatı düzelt/ });
    await user.click(opener);
    const dialog = screen.getByRole('alertdialog');
    await user.type(within(dialog).getByLabelText('İptal nedeni (zorunlu)'), 'Yanlış');

    await user.click(within(dialog).getByRole('button', { name: 'Tahsilatı iptal et' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Bu tahsilat zaten iptal edilmiş.');
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(opener).toHaveFocus();
  });
});
