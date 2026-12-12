import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { EXPENSE_CATEGORIES_PATH, EXPENSE_JOBS_PATH } from '../../api/expenses';
import { FINANCE_ME, json, mockFetch, renderApp, type Handler } from '../../test/helpers';
import {
  E_PLC,
  EXPENSE_CATEGORIES,
  EXPENSE_JOBS,
  EXPENSE_LIST_MONTH,
  EXPENSE_MONTH_URL,
  MONTH_ITEMS,
  fieldProblem,
  sentBodies,
} from '../../test/expenseFixtures';

const routes = (extra: Record<string, Handler | Handler[]> = {}) => ({
  'GET /api/me': () => json(200, FINANCE_ME),
  [`GET ${EXPENSE_CATEGORIES_PATH}`]: () => json(200, EXPENSE_CATEGORIES),
  [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS),
  [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
  ...extra,
});

/** Selects the overdue PLC row (mockup tab 13) and opens "Ödendi işaretle" from the side panel. */
async function openPay() {
  const user = userEvent.setup();
  renderApp('/giderler', { signedIn: true });
  const table = await screen.findByRole('table', { name: 'Giderler' });
  await user.click(within(table).getAllByRole('row')[4]!); // PLC ve sürücü seti
  await user.click(screen.getByRole('button', { name: 'Ödendi işaretle' }));
  const dialog = await screen.findByRole('dialog', { name: 'Ödendi olarak işaretle' });
  return { user, dialog };
}

describe('MarkPaidDialog', () => {
  it('AC4_dialog_names_the_expense_and_defaults_the_payment_date_to_today', async () => {
    mockFetch(routes());
    const { dialog } = await openPay();

    expect(dialog).toHaveTextContent('Anka Otomasyon Ltd. · PLC ve sürücü seti · ₺148.250,50');
    expect(within(dialog).getByLabelText(/Ödeme tarihi/)).toHaveValue('2026-12-06');
    expect(within(dialog).getByLabelText(/Ödeme tarihi/)).toHaveFocus();
  });

  it('AC4_MarkPaid_posts_the_date_and_version_and_the_expense_leaves_the_overdue_state', async () => {
    const paid = {
      ...E_PLC,
      paymentStatus: 'PAID' as const,
      paidOn: '2026-12-04',
      dueOn: null,
      isOverdue: false,
      overdueDays: null,
      version: 4,
    };
    const after = { ...EXPENSE_LIST_MONTH, items: MONTH_ITEMS.map((e) => (e.id === 'e-plc' ? paid : e)) };
    const fetchMock = mockFetch(
      routes({
        'POST /api/expenses/e-plc/pay': () => json(200, paid),
        [`GET ${EXPENSE_MONTH_URL}`]: [() => json(200, EXPENSE_LIST_MONTH), () => json(200, after)],
      }),
    );
    const { user, dialog } = await openPay();
    fireEvent.change(within(dialog).getByLabelText(/Ödeme tarihi/), { target: { value: '2026-12-04' } });
    await user.click(within(dialog).getByRole('button', { name: 'Ödendi işaretle' }));

    await waitFor(() => expect(sentBodies(fetchMock, 'POST', '/api/expenses/e-plc/pay')).toHaveLength(1));
    expect(sentBodies(fetchMock, 'POST', '/api/expenses/e-plc/pay')[0]).toEqual({ paidOn: '2026-12-04', version: 3 });
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() =>
      expect(within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')[4]).toHaveTextContent(
        'ÖDENDİ',
      ),
    );
    expect(within(screen.getByRole('table', { name: 'Giderler' })).getAllByRole('row')[4]).toHaveTextContent(
      'ödeme 04.12.2026',
    );
    expect(screen.queryByRole('button', { name: 'Ödendi işaretle' })).not.toBeInTheDocument();
  });

  it('AC4_a_future_payment_date_is_refused_by_the_server_and_shown_under_the_field', async () => {
    mockFetch(
      routes({
        'POST /api/expenses/e-plc/pay': () =>
          json(400, fieldProblem({ PaidOn: 'Ödeme tarihi bugünden sonra olamaz.' })),
      }),
    );
    const { user, dialog } = await openPay();
    fireEvent.change(within(dialog).getByLabelText(/Ödeme tarihi/), { target: { value: '2026-12-30' } });
    await user.click(within(dialog).getByRole('button', { name: 'Ödendi işaretle' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Formda 1 hata var.');
    expect(within(dialog).getByLabelText(/Ödeme tarihi/)).toHaveAccessibleDescription(
      'Ödeme tarihi bugünden sonra olamaz.',
    );
  });

  it('AC4_an_empty_date_is_refused_before_sending', async () => {
    const fetchMock = mockFetch(routes());
    const { user, dialog } = await openPay();
    fireEvent.change(within(dialog).getByLabelText(/Ödeme tarihi/), { target: { value: '' } });
    await user.click(within(dialog).getByRole('button', { name: 'Ödendi işaretle' }));

    expect(await within(dialog).findByText('Ödeme tarihi zorunlu.')).toBeInTheDocument();
    expect(sentBodies(fetchMock, 'POST', '/api/expenses/e-plc/pay')).toHaveLength(0);
  });

  it('AC4_a_paid_expense_has_no_pay_action', async () => {
    mockFetch(routes());
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    await user.click(within(table).getAllByRole('row')[2]!); // Saha ziyareti akaryakıt (paid)

    expect(screen.getByRole('button', { name: 'Düzenle' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Ödendi işaretle' })).not.toBeInTheDocument();
  });
});
