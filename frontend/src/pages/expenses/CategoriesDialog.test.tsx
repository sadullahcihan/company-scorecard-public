import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { EXPENSE_CATEGORIES_PATH, EXPENSE_JOBS_PATH } from '../../api/expenses';
import { OWNER_ME, json, mockFetch, problem, renderApp, type Handler } from '../../test/helpers';
import {
  CAT_DANISMANLIK,
  CAT_MALZEME,
  EXPENSE_CATEGORIES,
  EXPENSE_JOBS,
  EXPENSE_LIST_MONTH,
  EXPENSE_MONTH_URL,
  fieldProblem,
  sentBodies,
} from '../../test/expenseFixtures';

const routes = (categories: Handler | Handler[], extra: Record<string, Handler | Handler[]> = {}) => ({
  'GET /api/me': () => json(200, OWNER_ME),
  [`GET ${EXPENSE_CATEGORIES_PATH}`]: categories,
  [`GET ${EXPENSE_JOBS_PATH}`]: () => json(200, EXPENSE_JOBS),
  [`GET ${EXPENSE_MONTH_URL}`]: () => json(200, EXPENSE_LIST_MONTH),
  ...extra,
});

const listOf =
  (categories: unknown): Handler =>
  () =>
    json(200, categories);

async function openDialog() {
  const user = userEvent.setup();
  renderApp('/giderler', { signedIn: true });
  await screen.findByRole('table', { name: 'Giderler' });
  const opener = screen.getByRole('button', { name: 'Kategorileri yönet' });
  await user.click(opener);
  const dialog = await screen.findByRole('dialog', { name: 'Gider kategorileri' });
  return { user, dialog, opener };
}

describe('CategoriesDialog', () => {
  it('AC11_list_shows_usage_and_disables_delete_of_a_used_category', async () => {
    mockFetch(routes(listOf(EXPENSE_CATEGORIES)));
    const { dialog } = await openDialog();

    const rows = within(within(dialog).getByRole('list', { name: 'Kategoriler' })).getAllByRole('listitem');
    expect(rows).toHaveLength(7);
    const malzeme = rows.find((row) => row.textContent?.includes('Malzeme'))!;
    expect(malzeme).toHaveTextContent('22 gider');
    expect(within(malzeme).getByRole('button', { name: 'Malzeme kategorisini sil' })).toBeDisabled();
    expect(within(malzeme).getByRole('button', { name: 'Malzeme kategorisini yeniden adlandır' })).toBeEnabled();
    const danismanlik = rows.find((row) => row.textContent?.includes('Danışmanlık'))!;
    expect(danismanlik).toHaveTextContent('kullanılmıyor');
    expect(within(danismanlik).getByRole('button', { name: 'Danışmanlık kategorisini sil' })).toBeEnabled();
    expect(within(dialog).getByText(/Ad değişikliği eski giderlere de yansır/)).toBeInTheDocument();
  });

  it('AC11_AddRename_name_is_posted_and_the_list_reloads', async () => {
    const sigorta = { id: 'c-sigorta', name: 'Sigorta', expenseCount: 0, version: 1 };
    const fetchMock = mockFetch(
      routes([listOf(EXPENSE_CATEGORIES), listOf([...EXPENSE_CATEGORIES, sigorta])], {
        'POST /api/expense-categories': () => json(201, sigorta),
      }),
    );
    const { user, dialog } = await openDialog();
    await user.type(within(dialog).getByLabelText('Yeni kategori'), ' Sigorta ');
    await user.click(within(dialog).getByRole('button', { name: 'Ekle' }));

    await waitFor(() =>
      expect(sentBodies(fetchMock, 'POST', '/api/expense-categories')).toEqual([{ name: 'Sigorta' }]),
    );
    expect(await within(dialog).findByText('Sigorta')).toBeInTheDocument();
    expect(within(dialog).getByLabelText('Yeni kategori')).toHaveValue('');
  });

  it('AC11_name_error_is_shown_under_the_field_on_rename_with_focus_in_the_field', async () => {
    const fetchMock = mockFetch(
      routes(listOf(EXPENSE_CATEGORIES), {
        [`PUT /api/expense-categories/${CAT_MALZEME.id}`]: () =>
          json(400, fieldProblem({ Name: 'Bu adda bir kategori var.' })),
      }),
    );
    const { user, dialog } = await openDialog();
    await user.click(within(dialog).getByRole('button', { name: 'Malzeme kategorisini yeniden adlandır' }));
    const input = within(dialog).getByLabelText('Yeni ad');
    expect(input).toHaveFocus();
    expect(input).toHaveValue('Malzeme');
    await user.clear(input);
    await user.type(input, 'personel');
    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    expect(await within(dialog).findByText('Bu adda bir kategori var.')).toBeInTheDocument();
    expect(input).toHaveAttribute('aria-invalid', 'true');
    expect(input).toHaveAccessibleDescription('Bu adda bir kategori var.');
    await waitFor(() => expect(input).toHaveFocus());
    expect(sentBodies(fetchMock, 'PUT', `/api/expense-categories/${CAT_MALZEME.id}`)).toEqual([
      { name: 'personel', version: 1 },
    ]);
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    expect(within(dialog).queryByLabelText('Yeni ad')).not.toBeInTheDocument();
  });

  it('AC11_add_with_a_taken_name_shows_the_message_under_the_new_category_field', async () => {
    mockFetch(
      routes(listOf(EXPENSE_CATEGORIES), {
        'POST /api/expense-categories': () => json(400, fieldProblem({ Name: 'Bu adda bir kategori var.' })),
      }),
    );
    const { user, dialog } = await openDialog();
    await user.type(within(dialog).getByLabelText('Yeni kategori'), 'IŞIK');
    await user.click(within(dialog).getByRole('button', { name: 'Ekle' }));

    const field = within(dialog).getByLabelText('Yeni kategori');
    await waitFor(() => expect(field).toHaveAccessibleDescription('Bu adda bir kategori var.'));
    expect(field).toHaveFocus();
  });

  it('AC11_delete_confirmation_removes_an_unused_category', async () => {
    const fetchMock = mockFetch(
      routes([listOf(EXPENSE_CATEGORIES), listOf(EXPENSE_CATEGORIES.filter((c) => c.id !== CAT_DANISMANLIK.id))], {
        [`DELETE /api/expense-categories/${CAT_DANISMANLIK.id}?version=1`]: () => new Response(null, { status: 204 }),
      }),
    );
    const { user, dialog } = await openDialog();
    await user.click(within(dialog).getByRole('button', { name: 'Danışmanlık kategorisini sil' }));

    const confirm = await screen.findByRole('alertdialog', { name: 'Danışmanlık kategorisi silinsin mi?' });
    expect(confirm).toHaveTextContent('Bu kategoriyi hiçbir gider kullanmıyor. Silme olay kaydına yazılır.');
    expect(within(confirm).getByRole('button', { name: 'Vazgeç' })).toHaveFocus();
    await user.click(within(confirm).getByRole('button', { name: 'Kategoriyi sil' }));

    const reopened = await screen.findByRole('dialog', { name: 'Gider kategorileri' });
    await waitFor(() => expect(within(reopened).queryByText('Danışmanlık')).not.toBeInTheDocument());
    expect(fetchMock).toHaveBeenCalledWith(
      `/api/expense-categories/${CAT_DANISMANLIK.id}?version=1`,
      expect.objectContaining({ method: 'DELETE' }),
    );
  });

  it('AC11_cancelling_the_delete_confirmation_returns_to_the_list_without_a_request', async () => {
    const fetchMock = mockFetch(routes(listOf(EXPENSE_CATEGORIES)));
    const { user, dialog } = await openDialog();
    await user.click(within(dialog).getByRole('button', { name: 'Danışmanlık kategorisini sil' }));
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Vazgeç' }));

    expect(await screen.findByRole('dialog', { name: 'Gider kategorileri' })).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([, init]) => (init as RequestInit | undefined)?.method === 'DELETE')).toBe(false);
  });

  it('AC11_UsedCategory_CannotBeDeleted_AlsoWithStaleList', async () => {
    // The list was stale: the category got used meanwhile; the API refuses (400) and the dialog says so.
    mockFetch(
      routes(
        [
          listOf(EXPENSE_CATEGORIES),
          listOf(EXPENSE_CATEGORIES.map((c) => (c.id === CAT_DANISMANLIK.id ? { ...c, expenseCount: 1 } : c))),
        ],
        {
          [`DELETE /api/expense-categories/${CAT_DANISMANLIK.id}?version=1`]: () =>
            json(400, {
              type: 'about:blank',
              title: 'Business',
              status: 400,
              detail: 'Bu kategori giderlerde kullanıldığı için silinemez.',
            }),
        },
      ),
    );
    const { user, dialog } = await openDialog();
    await user.click(within(dialog).getByRole('button', { name: 'Danışmanlık kategorisini sil' }));
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Kategoriyi sil' }));

    const refused = await screen.findByRole('alertdialog', { name: 'Kategori silinemedi' });
    expect(within(refused).getByRole('alert')).toHaveTextContent(
      'Danışmanlık kategorisi bu arada bir gider tarafından kullanılmaya başlandı; silinmedi.',
    );
    await user.click(within(refused).getByRole('button', { name: 'Listeyi yenile' }));

    const list = await screen.findByRole('dialog', { name: 'Gider kategorileri' });
    await waitFor(() =>
      expect(within(list).getByRole('button', { name: 'Danışmanlık kategorisini sil' })).toBeDisabled(),
    );
  });

  it('AC10_category_rename_stale_gets_the_category_conflict_dialog', async () => {
    mockFetch(
      routes(listOf(EXPENSE_CATEGORIES), {
        [`PUT /api/expense-categories/${CAT_MALZEME.id}`]: () => problem(409, 'x'),
      }),
    );
    const { user, dialog } = await openDialog();
    await user.click(within(dialog).getByRole('button', { name: 'Malzeme kategorisini yeniden adlandır' }));
    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    const conflict = await screen.findByRole('alertdialog', { name: 'Kategori bu arada değişti' });
    await user.click(within(conflict).getByRole('button', { name: 'Listeyi yenile' }));
    expect(await screen.findByRole('dialog', { name: 'Gider kategorileri' })).toBeInTheDocument();
  });

  it('AC11_no_category_state_asks_to_add_one', async () => {
    mockFetch(routes(listOf([])));
    const { dialog } = await openDialog();

    expect(within(dialog).getByRole('heading', { name: 'Kategori yok' })).toBeInTheDocument();
    expect(
      within(dialog).getByText('Gider eklemek için en az bir kategori gerekir. Aşağıdan ekle.'),
    ).toBeInTheDocument();
    expect(within(dialog).getByLabelText('Yeni kategori')).toHaveAttribute('placeholder', 'Örn. Personel');
    expect(within(dialog).queryByRole('list', { name: 'Kategoriler' })).not.toBeInTheDocument();
  });

  it('AC19_escape_closes_and_focus_returns_to_the_opener_and_every_control_is_labelled', async () => {
    mockFetch(routes(listOf(EXPENSE_CATEGORIES)));
    const { user, dialog, opener } = await openDialog();
    for (const button of within(dialog).getAllByRole('button')) expect(button).toHaveAccessibleName();
    expect(dialog).toHaveAttribute('aria-modal', 'true');

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(opener).toHaveFocus();
  });
});
