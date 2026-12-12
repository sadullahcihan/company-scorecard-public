import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { EXPENSE_CATEGORIES_PATH, EXPENSE_JOBS_PATH } from '../../api/expenses';
import { OWNER_ME, json, mockFetch, problem, renderApp } from '../../test/helpers';
import {
  E_PLC,
  EXPENSE_CATEGORIES,
  EXPENSE_JOBS,
  EXPENSE_LIST_MONTH,
  EXPENSE_MONTH_URL,
  fieldProblem,
} from '../../test/expenseFixtures';

const base = (list: unknown) => ({
  'GET /api/me': () => json(200, OWNER_ME),
  [`GET ${EXPENSE_CATEGORIES_PATH}`]: () => json(200, EXPENSE_CATEGORIES),
  [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS),
  [`GET ${EXPENSE_MONTH_URL}`]: list as never,
});

const reloaded = {
  ...EXPENSE_LIST_MONTH,
  items: EXPENSE_LIST_MONTH.items.map((e) => (e.id === 'e-plc' ? { ...E_PLC, version: 9 } : e)),
};

async function selectPlc() {
  const user = userEvent.setup();
  renderApp('/giderler', { signedIn: true });
  const table = await screen.findByRole('table', { name: 'Giderler' });
  await user.click(within(table).getAllByRole('row')[4]!);
  return user;
}

function expectConflict() {
  const dialog = screen.getByRole('alertdialog', { name: 'Gider bu arada değişti' });
  expect(within(dialog).getByRole('alert')).toHaveTextContent(
    'Bu gider sen formu açtıktan sonra başka biri tarafından güncellendi. Değişikliğin kaydedilmedi.',
  );
  return dialog;
}

describe('ExpenseConflictDialog', () => {
  it('AC10_edit_gets_409_and_the_dialog_refreshes_the_expense', async () => {
    const fetchMock = mockFetch({
      ...base([() => json(200, EXPENSE_LIST_MONTH), () => json(200, reloaded)]),
      'PUT /api/expenses/e-plc': () => problem(409, 'Gider bu arada değişti. Yenileyip yeniden deneyin.'),
    });
    const user = await selectPlc();
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    const form = await screen.findByRole('dialog', { name: 'Gideri düzenle' });
    await user.click(within(form).getByRole('button', { name: 'Değişiklikleri kaydet' }));

    const dialog = await screen.findByRole('alertdialog', { name: 'Gider bu arada değişti' });
    expectConflict();
    await user.click(within(dialog).getByRole('button', { name: 'Gideri yenile' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    await waitFor(() => expect(fetchMock.mock.calls.filter(([u]) => u === EXPENSE_MONTH_URL)).toHaveLength(2));
  });

  it('AC10_mark_paid_gets_409', async () => {
    mockFetch({
      ...base(() => json(200, EXPENSE_LIST_MONTH)),
      'POST /api/expenses/e-plc/pay': () => problem(409, 'x'),
    });
    const user = await selectPlc();
    await user.click(screen.getByRole('button', { name: 'Ödendi işaretle' }));
    const form = await screen.findByRole('dialog', { name: 'Ödendi olarak işaretle' });
    await user.click(within(form).getByRole('button', { name: 'Ödendi işaretle' }));

    await screen.findByRole('alertdialog', { name: 'Gider bu arada değişti' });
    expectConflict();
  });

  it('AC10_delete_gets_409_and_nothing_is_lost', async () => {
    mockFetch({
      ...base(() => json(200, EXPENSE_LIST_MONTH)),
      'DELETE /api/expenses/e-plc?version=3': () => problem(409, 'x'),
    });
    const user = await selectPlc();
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Gideri düzenle' })).getByRole('button', { name: 'Sil' }),
    );
    await user.click(
      within(await screen.findByRole('alertdialog', { name: 'Bu gider silinsin mi?' })).getByRole('button', {
        name: 'Gideri sil',
      }),
    );

    await screen.findByRole('alertdialog', { name: 'Gider bu arada değişti' });
    expectConflict();
    await user.keyboard('{Escape}');
    expect(screen.getByRole('table', { name: 'Giderler' })).toHaveTextContent('PLC ve sürücü seti');
  });

  it('AC10_a_validation_error_is_not_a_conflict', async () => {
    mockFetch({
      ...base(() => json(200, EXPENSE_LIST_MONTH)),
      'PUT /api/expenses/e-plc': () => json(400, fieldProblem({ Amount: 'Tutar sıfırdan büyük olmalı.' })),
    });
    const user = await selectPlc();
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));
    const form = await screen.findByRole('dialog', { name: 'Gideri düzenle' });
    await user.click(within(form).getByRole('button', { name: 'Değişiklikleri kaydet' }));

    await within(form).findByRole('alert');
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });
});
