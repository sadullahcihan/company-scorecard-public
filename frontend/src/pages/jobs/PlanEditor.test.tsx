import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { JOB_DETAIL_006, OWNER_ME, bodyOf, deferred, json, mockFetch, planItem, renderApp } from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';

function setup(extra: Record<string, () => Response> = {}) {
  return mockFetch({ 'GET /api/me': () => json(200, OWNER_ME), [URL]: () => json(200, JOB_DETAIL_006), ...extra });
}

async function openEditor(user: ReturnType<typeof userEvent.setup>) {
  renderApp('/isler/IS-006', { signedIn: true });
  await user.click(await screen.findByRole('button', { name: 'Planı düzenle' }));
  return screen.getByRole('form', { name: 'Planı düzenle' });
}

describe('PlanEditor', () => {
  it('CB4_planı_kaydet_is_grey_not_busy_when_the_plan_differs_and_busy_only_while_saving', async () => {
    const user = userEvent.setup();
    const pending = deferred<Response>();
    setup({ 'PUT /api/jobs/j-006/plan': () => pending.promise as unknown as Response });
    const form = await openEditor(user);
    const save = within(form).getByRole('button', { name: 'Planı kaydet' });
    const amount = within(form).getByRole('textbox', { name: 'Tutar, satır 3' });

    await user.clear(amount);
    await user.type(amount, '136.500');
    expect(save).toBeDisabled();
    expect(save).not.toHaveAttribute('aria-busy');

    await user.clear(amount);
    await user.type(amount, '176.500');
    expect(save).toBeEnabled();
    await user.click(save);
    expect(save).toBeDisabled();
    expect(save).toHaveAttribute('aria-busy', 'true');
  });

  it('AC4_difference_bar_and_disabled_save', async () => {
    const user = userEvent.setup();
    setup();
    const form = await openEditor(user);

    expect(within(form).getByRole('status')).toHaveTextContent('sözleşmeyle eşit ✓');
    const save = within(form).getByRole('button', { name: 'Planı kaydet' });
    expect(save).toBeEnabled();

    const amount = within(form).getByRole('textbox', { name: 'Tutar, satır 3' });
    await user.clear(amount);
    await user.type(amount, '136.500');

    expect(within(form).getByRole('alert')).toHaveTextContent('Fark: ₺40.000 eksik');
    expect(within(form).getByRole('alert')).toHaveTextContent('Sözleşme ₺');
    expect(within(form).getByRole('alert')).toHaveTextContent('Toplam sözleşmeye eşit olmadan kaydedilemez.');
    expect(save).toBeDisabled();

    await user.clear(amount);
    await user.type(amount, '216.500');
    expect(within(form).getByRole('alert')).toHaveTextContent('Fark: ₺40.000 fazla');
    expect(save).toBeDisabled();

    await user.clear(amount);
    await user.type(amount, '176.500');
    expect(within(form).getByRole('status')).toHaveTextContent('sözleşmeyle eşit ✓');
    expect(save).toBeEnabled();
  });

  it('AC3_summary_field_messages_and_focus', async () => {
    const user = userEvent.setup();
    setup();
    const form = await openEditor(user);

    await user.clear(within(form).getByRole('textbox', { name: 'Kalem adı, satır 1' }));
    await user.click(within(form).getByRole('button', { name: 'Planı kaydet' }));

    const summary = await screen.findByRole('alert', { name: '' });
    expect(summary).toHaveTextContent('Planda 1 hata var: 1. kalemde ad. Düzeltip yeniden kaydet.');
    expect(summary).toHaveFocus();
    const name = within(form).getByRole('textbox', { name: 'Kalem adı, satır 1' });
    expect(name).toHaveAttribute('aria-invalid', 'true');
    expect(within(form).getByText('Kalem adı zorunlu.')).toBeInTheDocument();
    expect(name.getAttribute('aria-describedby')).toBe(within(form).getByText('Kalem adı zorunlu.').id);
  });

  it('AC3_server_field_errors_land_under_their_row', async () => {
    const user = userEvent.setup();
    setup({
      'PUT /api/jobs/j-006/plan': () =>
        new Response(
          JSON.stringify({
            title: 'Validation',
            status: 400,
            errors: [{ property: 'items[1].amount', errors: ['Tutar sıfırdan büyük olmalı.'] }],
          }),
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    });
    const form = await openEditor(user);

    await user.click(within(form).getByRole('button', { name: 'Planı kaydet' }));

    expect(await screen.findByText('Tutar sıfırdan büyük olmalı.')).toBeInTheDocument();
    expect(within(form).getByRole('textbox', { name: 'Tutar, satır 2' })).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('alert', { name: '' })).toHaveTextContent('Planda 1 hata var: 2. kalemde tutar.');
  });

  it('AC4_save_sends_the_whole_plan_with_ids_and_the_version_then_shows_the_saved_plan', async () => {
    const user = userEvent.setup();
    const saved = {
      ...JOB_DETAIL_006,
      version: 6,
      planItems: [planItem({ id: 'pi-9', name: 'Tek kalem', amount: 395000, remainingAmount: 395000 })],
    };
    const fetchMock = setup({ 'PUT /api/jobs/j-006/plan': () => json(200, saved) });
    const form = await openEditor(user);

    // Remove rows 2 and 3, set row 1 to the whole contract.
    await user.click(within(form).getByRole('button', { name: 'Kalemi sil, satır 3' }));
    await user.click(within(form).getByRole('button', { name: 'Kalemi sil, satır 2' }));
    const amount = within(form).getByRole('textbox', { name: 'Tutar, satır 1' });
    await user.clear(amount);
    await user.type(amount, '395.000');
    await user.click(within(form).getByRole('button', { name: 'Planı kaydet' }));

    await waitFor(() => expect(screen.queryByRole('form', { name: 'Planı düzenle' })).not.toBeInTheDocument());
    const putIndex = fetchMock.mock.calls.findIndex((call) => (call[1] as RequestInit | undefined)?.method === 'PUT');
    expect(bodyOf(fetchMock, putIndex)).toEqual({
      items: [{ id: 'pi-1', name: 'Peşinat', type: 'INSTALLMENT', expectedDate: '2026-12-20', amount: 395000 }],
      version: 5,
    });
    expect(await screen.findByText('Tek kalem')).toBeInTheDocument();
  });

  it('AC4_new_row_is_added_without_an_id_and_the_difference_bar_reacts', async () => {
    const user = userEvent.setup();
    setup();
    const form = await openEditor(user);

    await user.click(within(form).getByRole('button', { name: '+ Kalem ekle' }));
    expect(within(form).getByRole('textbox', { name: 'Kalem adı, satır 4' })).toHaveValue('');
    await user.type(within(form).getByRole('textbox', { name: 'Tutar, satır 4' }), '1.000');

    expect(within(form).getByRole('alert')).toHaveTextContent('Fark: ₺1.000 fazla');
  });

  it('AC4_invoiced_item_cannot_be_removed_and_keeps_its_amount', async () => {
    const user = userEvent.setup();
    const invoiced = {
      ...JOB_DETAIL_006,
      planItems: [
        planItem({
          state: 'INVOICED',
          invoices: [
            {
              id: 'inv-1',
              number: 'FT-1',
              invoiceDate: '2026-11-01',
              amount: 118500,
              paymentTermDays: 30,
              dueDate: '2026-12-01',
              collectedAmount: 0,
              remainingAmount: 118500,
              isOverdue: false,
              overdueDays: 0,
              createdBy: { id: 'u', fullName: 'X' },
              cancelled: null,
              collections: [],
            },
          ],
        }),
        ...JOB_DETAIL_006.planItems.slice(1),
      ],
    };
    setup({ [URL]: () => json(200, invoiced) });
    const form = await openEditor(user);

    expect(within(form).getByRole('button', { name: 'Kalemi sil, satır 1' })).toBeDisabled();
    expect(within(form).getByRole('columnheader', { name: '#' })).toBeInTheDocument();
    expect(within(form).getByText('faturalı — tutar kilitli')).toBeInTheDocument();
    expect(within(form).getByRole('textbox', { name: 'Tutar, satır 1' })).toHaveClass('locked');
    expect(within(form).getByRole('textbox', { name: 'Tutar, satır 1' })).toHaveAttribute('readonly');
    expect(within(form).getByRole('button', { name: 'Kalemi sil, satır 2' })).toBeEnabled();
  });

  it('AC13_conflict_opens_the_changed_in_the_meantime_dialog', async () => {
    const user = userEvent.setup();
    setup({ 'PUT /api/jobs/j-006/plan': () => json(409, { title: 'Conflict', status: 409 }) });
    const form = await openEditor(user);

    await user.click(within(form).getByRole('button', { name: 'Planı kaydet' }));

    expect(await screen.findByRole('alertdialog', { name: 'İş bu arada değişti' })).toBeInTheDocument();
  });

  it('AC4_server_business_message_is_shown_in_the_summary', async () => {
    const user = userEvent.setup();
    setup({
      'PUT /api/jobs/j-006/plan': () =>
        new Response(
          JSON.stringify({ title: 'Business Exception', status: 400, detail: 'Plan toplamı sözleşmeden ₺0,01 eksik.' }),
          {
            status: 400,
            headers: { 'Content-Type': 'application/problem+json' },
          },
        ),
    });
    const form = await openEditor(user);

    await user.click(within(form).getByRole('button', { name: 'Planı kaydet' }));

    expect(await screen.findByRole('alert', { name: '' })).toHaveTextContent('Plan toplamı sözleşmeden ₺0,01 eksik.');
  });
});
