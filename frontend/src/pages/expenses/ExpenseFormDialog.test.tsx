import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { EXPENSE_CATEGORIES_PATH, EXPENSE_JOBS_PATH } from '../../api/expenses';
import { OWNER_ME, json, mockFetch, renderApp, type Handler } from '../../test/helpers';
import {
  E_PLC,
  E_YAKIT,
  EXPENSE_CATEGORIES,
  EXPENSE_JOBS,
  EXPENSE_LIST_MONTH,
  EXPENSE_MONTH_URL,
  fieldProblem,
  sentBodies,
} from '../../test/expenseFixtures';

const routes = (extra: Record<string, Handler | Handler[]> = {}, categories: unknown = EXPENSE_CATEGORIES) => ({
  'GET /api/me': () => json(200, OWNER_ME),
  [`GET ${EXPENSE_CATEGORIES_PATH}`]: () => json(200, categories),
  [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS),
  [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
  ...extra,
});

async function openNew() {
  const user = userEvent.setup();
  renderApp('/giderler', { signedIn: true });
  await screen.findByRole('table', { name: 'Giderler' });
  await user.click(screen.getByRole('button', { name: '+ Yeni Gider' }));
  const dialog = await screen.findByRole('dialog', { name: 'Yeni gider' });
  return { user, dialog };
}

describe('ExpenseFormDialog', () => {
  it('L4_required_marker_is_a_small_tag_inside_the_label_and_the_accessible_name_is_unchanged', async () => {
    mockFetch(routes());
    const { dialog } = await openNew();

    const amount = within(dialog).getByLabelText('Tutar (₺, KDV hariç) (zorunlu)');
    const label = dialog.querySelector(`label[for="${amount.id}"]`) as HTMLElement;
    const tag = label.querySelector('.x-req') as HTMLElement;
    expect(tag).toHaveTextContent('(zorunlu)');
    expect(label.textContent).toBe('Tutar (₺, KDV hariç) (zorunlu)');
    expect(within(dialog).getByLabelText('Gider tarihi (zorunlu)')).toBeInTheDocument();
    expect(within(dialog).getByLabelText('Kategori (zorunlu)')).toBeInTheDocument();
  });

  it('AC1_form_sends_the_typed_values_with_no_job', async () => {
    const created = {
      ...E_PLC,
      id: 'e-new',
      job: null,
      categoryId: 'c-kira',
      categoryName: 'Kira',
      amount: 4500.25,
      paymentStatus: 'TO_PAY' as const,
      dueOn: '2026-12-20',
      isOverdue: false,
      overdueDays: null,
      supplier: 'Çınar',
      note: 'Depo kirası',
      version: 1,
    };
    const fetchMock = mockFetch(routes({ 'POST /api/expenses': () => json(201, created) }));
    const { user, dialog } = await openNew();
    // no category and no amount yet: the first field has focus, today is the default date
    expect(within(dialog).getByLabelText(/Gider tarihi/)).toHaveFocus();
    expect(within(dialog).getByLabelText(/Gider tarihi/)).toHaveValue('2026-12-06');

    await user.type(within(dialog).getByLabelText(/Tutar/), '4.500,25');
    await user.selectOptions(within(dialog).getByLabelText(/Kategori/), 'Kira');
    await user.type(within(dialog).getByLabelText('Tedarikçi'), 'Çınar');
    await user.type(within(dialog).getByLabelText('Not'), 'Depo kirası');
    fireEvent.change(within(dialog).getByLabelText(/Vade tarihi/), { target: { value: '2026-12-20' } });
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    await waitFor(() => expect(sentBodies(fetchMock, 'POST', '/api/expenses')).toHaveLength(1));
    expect(sentBodies(fetchMock, 'POST', '/api/expenses')[0]).toEqual({
      expenseDate: '2026-12-06',
      amount: 4500.25,
      categoryId: 'c-kira',
      supplier: 'Çınar',
      note: 'Depo kirası',
      jobId: null,
      paymentStatus: 'TO_PAY',
      paidOn: null,
      dueOn: '2026-12-20',
    });
  });

  it('AC2_summary_and_field_messages_linked', async () => {
    mockFetch(
      routes({
        'POST /api/expenses': () =>
          json(
            400,
            fieldProblem({
              Amount: 'Tutar sıfırdan büyük olmalı.',
              CategoryId: 'Kategori seç.',
              DueOn: 'Vade tarihi zorunlu.',
            }),
          ),
      }),
    );
    const { user, dialog } = await openNew();
    await user.type(within(dialog).getByLabelText(/Tutar/), '0');
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    const summary = await within(dialog).findByRole('alert');
    expect(summary).toHaveTextContent('Formda 3 hata var. Düzeltip yeniden dene.');
    expect(summary).toHaveFocus();
    const amount = within(dialog).getByLabelText(/Tutar/);
    expect(amount).toHaveAttribute('aria-invalid', 'true');
    expect(amount).toHaveAccessibleDescription('Tutar sıfırdan büyük olmalı.');
    const category = within(dialog).getByLabelText(/Kategori/);
    expect(category).toHaveAttribute('aria-invalid', 'true');
    expect(category).toHaveAccessibleDescription('Kategori seç.');
    expect(within(dialog).getByLabelText(/Vade tarihi/)).toHaveAccessibleDescription('Vade tarihi zorunlu.');
    // the dialog stays open with what was typed
    expect(amount).toHaveValue('0');
  });

  it('AC2_a_text_that_is_not_a_number_is_refused_before_anything_is_sent', async () => {
    const fetchMock = mockFetch(routes());
    const { user, dialog } = await openNew();
    await user.type(within(dialog).getByLabelText(/Tutar/), '12.5');
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    expect(await within(dialog).findByText('Tutar geçerli bir sayı olmalı.')).toBeInTheDocument();
    expect(sentBodies(fetchMock, 'POST', '/api/expenses')).toHaveLength(0);
  });

  it('AC2_each_server_field_message_lands_under_its_field', async () => {
    mockFetch(
      routes({
        'POST /api/expenses': () =>
          json(
            400,
            fieldProblem({
              ExpenseDate: 'Gider tarihi bugünden sonra olamaz.',
              Supplier: 'Tedarikçi en fazla 120 karakter olabilir.',
              Note: 'Not en fazla 500 karakter olabilir.',
              JobId: 'İş bulunamadı.',
            }),
          ),
      }),
    );
    const { user, dialog } = await openNew();
    await user.type(within(dialog).getByLabelText(/Tutar/), '10');
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    await within(dialog).findByText('Formda 4 hata var. Düzeltip yeniden dene.');
    expect(within(dialog).getByLabelText(/Gider tarihi/)).toHaveAccessibleDescription(
      'Gider tarihi bugünden sonra olamaz.',
    );
    expect(within(dialog).getByLabelText('Tedarikçi')).toHaveAccessibleDescription(
      'Tedarikçi en fazla 120 karakter olabilir.',
    );
    expect(within(dialog).getByLabelText('Not')).toHaveAccessibleDescription('Not en fazla 500 karakter olabilir.');
    expect(within(dialog).getByLabelText('İş')).toHaveAccessibleDescription('İş bulunamadı.');
  });

  it('AC3_job_picker_offers_genel_and_every_job_and_a_chosen_job_is_sent', async () => {
    const fetchMock = mockFetch(routes({ 'POST /api/expenses': () => json(201, E_PLC) }));
    const { user, dialog } = await openNew();
    const picker = within(dialog).getByLabelText('İş');
    expect(
      within(picker)
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual([
      'Genel gider (işe bağlı değil)',
      'İŞ-014 · Kontrol Paneli Yenileme',
      'İŞ-016 · Pano Retrofit',
      'İŞ-017 · Saha Veri Toplama',
    ]);
    await user.selectOptions(picker, 'İŞ-016 · Pano Retrofit');
    await user.type(within(dialog).getByLabelText(/Tutar/), '10');
    await user.selectOptions(within(dialog).getByLabelText(/Kategori/), 'Taşeron');
    fireEvent.change(within(dialog).getByLabelText(/Vade tarihi/), { target: { value: '2026-12-20' } });
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    await waitFor(() => expect(sentBodies(fetchMock, 'POST', '/api/expenses')).toHaveLength(1));
    expect(sentBodies(fetchMock, 'POST', '/api/expenses')[0]).toMatchObject({
      jobId: 'j-016',
      categoryId: 'c-taseron',
    });
  });

  it('AC4_payment_status_is_a_radio_group_and_paid_asks_for_a_payment_date', async () => {
    const fetchMock = mockFetch(routes({ 'POST /api/expenses': () => json(201, E_YAKIT) }));
    const { user, dialog } = await openNew();
    const group = within(dialog).getByRole('group', { name: 'Ödeme durumu' });
    expect(within(group).getByRole('radio', { name: 'Ödenecek' })).toBeChecked();
    expect(within(dialog).getByLabelText(/Vade tarihi/)).toBeInTheDocument();

    await user.click(within(group).getByRole('radio', { name: 'Ödendi' }));

    expect(within(dialog).queryByLabelText(/Vade tarihi/)).not.toBeInTheDocument();
    expect(within(dialog).getByLabelText(/Ödeme tarihi/)).toHaveValue('2026-12-06');
    await user.type(within(dialog).getByLabelText(/Tutar/), '7.820');
    await user.selectOptions(within(dialog).getByLabelText(/Kategori/), 'Ulaşım');
    await user.click(within(dialog).getByRole('button', { name: 'Gideri kaydet' }));

    await waitFor(() => expect(sentBodies(fetchMock, 'POST', '/api/expenses')).toHaveLength(1));
    expect(sentBodies(fetchMock, 'POST', '/api/expenses')[0]).toMatchObject({
      amount: 7820,
      paymentStatus: 'PAID',
      paidOn: '2026-12-06',
      dueOn: null,
    });
  });

  it('AC3_edit_form_of_a_paid_job_linked_expense_is_prefilled_and_offers_sil', async () => {
    const fetchMock = mockFetch(routes({ 'PUT /api/expenses/e-yakit': () => json(200, E_YAKIT) }));
    const user = userEvent.setup();
    renderApp('/giderler', { signedIn: true });
    const table = await screen.findByRole('table', { name: 'Giderler' });
    await user.click(within(table).getAllByRole('row')[2]!); // Saha ziyareti akaryakıt
    await user.click(screen.getByRole('button', { name: 'Düzenle' }));

    const dialog = await screen.findByRole('dialog', { name: 'Gideri düzenle' });
    expect(within(dialog).getByLabelText(/Gider tarihi/)).toHaveValue('2026-12-05');
    expect(within(dialog).getByLabelText(/Tutar/)).toHaveValue('7.820');
    expect(within(dialog).getByLabelText(/Kategori/)).toHaveValue('c-ulasim');
    expect(within(dialog).getByLabelText('Tedarikçi')).toHaveValue('Marmara Akaryakıt');
    expect(within(dialog).getByLabelText('İş')).toHaveValue('j-016');
    expect(within(dialog).getByLabelText('Not')).toHaveValue('Saha ziyareti akaryakıt');
    expect(within(dialog).getByRole('radio', { name: 'Ödendi' })).toBeChecked();
    expect(within(dialog).getByLabelText(/Ödeme tarihi/)).toHaveValue('2026-12-05');
    expect(within(dialog).getByRole('button', { name: 'Sil' })).toBeInTheDocument();

    // AC-3 / AC-4: link removed and back to Ödenecek clears the payment date and sends the due date + version
    await user.selectOptions(within(dialog).getByLabelText('İş'), 'Genel gider (işe bağlı değil)');
    await user.click(within(dialog).getByRole('radio', { name: 'Ödenecek' }));
    fireEvent.change(within(dialog).getByLabelText(/Vade tarihi/), { target: { value: '2026-12-31' } });
    await user.click(within(dialog).getByRole('button', { name: 'Değişiklikleri kaydet' }));

    await waitFor(() => expect(sentBodies(fetchMock, 'PUT', '/api/expenses/e-yakit')).toHaveLength(1));
    expect(sentBodies(fetchMock, 'PUT', '/api/expenses/e-yakit')[0]).toEqual({
      expenseDate: '2026-12-05',
      amount: 7820,
      categoryId: 'c-ulasim',
      supplier: 'Marmara Akaryakıt',
      note: 'Saha ziyareti akaryakıt',
      jobId: null,
      paymentStatus: 'TO_PAY',
      paidOn: null,
      dueOn: '2026-12-31',
      version: 1,
    });
  });

  it('AC11_with_no_category_the_form_cannot_be_saved_and_says_to_add_one_first', async () => {
    mockFetch(routes({}, []));
    const { user, dialog } = await openNew();

    expect(within(dialog).getByText('Önce bir kategori ekle.')).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Gideri kaydet' })).toBeDisabled();
    // Spec 0018 CB-4: disabled, but nothing is in progress — not marked busy (grey, not the light-blue busy look).
    expect(within(dialog).getByRole('button', { name: 'Gideri kaydet' })).not.toHaveAttribute('aria-busy');
    await user.click(within(dialog).getByRole('button', { name: 'Kategorileri yönet' }));
    expect(await screen.findByRole('dialog', { name: 'Gider kategorileri' })).toBeInTheDocument();
  });

  it('AC19_escape_closes_the_form_and_focus_returns_to_the_opener', async () => {
    mockFetch(routes());
    const { user } = await openNew();
    expect(screen.getByRole('dialog', { name: 'Yeni gider' })).toHaveAttribute('aria-modal', 'true');

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ Yeni Gider' })).toHaveFocus();
  });

  it('AC19_tab_stays_inside_the_form_and_every_control_has_a_label', async () => {
    mockFetch(routes());
    const { user, dialog } = await openNew();
    const controls = within(dialog).getAllByRole('textbox').concat(within(dialog).getAllByRole('combobox'));
    for (const control of controls) expect(control).toHaveAccessibleName();
    for (let i = 0; i < 25; i += 1) {
      await user.tab();
      expect(dialog.contains(document.activeElement)).toBe(true);
    }
  });
});
