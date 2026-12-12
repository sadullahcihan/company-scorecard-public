import { fireEvent, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { OWNER_ME, bodyOf, deferred, json, mockFetch, problem, renderApp } from '../../test/helpers';
import {
  ORG_SETTINGS,
  ORG_SETTINGS_SAVED,
  ORG_USERS,
  SETTINGS_SAVE_URL,
  SETTINGS_URL,
  USERS_URL,
  orgSettings,
} from '../../test/settingsFixtures';

function open(routes: Parameters<typeof mockFetch>[0] = {}) {
  const fetchMock = mockFetch({
    'GET /api/me': () => json(200, OWNER_ME),
    [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
    [USERS_URL]: () => json(200, ORG_USERS),
    ...routes,
  });
  renderApp('/ayarlar', { signedIn: true });
  return { fetchMock, user: userEvent.setup() };
}

const nameField = () => screen.findByLabelText('Kurum adı');
const save = () => screen.getByRole('button', { name: 'Kaydet' });
const discard = () => screen.getByRole('button', { name: 'Vazgeç' });
const putCalls = (fetchMock: ReturnType<typeof mockFetch>) =>
  fetchMock.mock.calls.filter((call) => (call[1] as RequestInit | undefined)?.method === 'PUT');

describe('OrganizationForm', () => {
  it('AC4_dirty_enables_vazgec_restores', async () => {
    const { user } = open();
    const name = await nameField();
    expect(save()).toBeDisabled();
    expect(discard()).toBeDisabled();

    await user.type(name, ' Ltd.');
    expect(save()).toBeEnabled();
    expect(discard()).toBeEnabled();
    expect(screen.getByText('Kaydedilmemiş değişiklik var')).toBeInTheDocument();

    await user.click(discard());
    expect(name).toHaveValue('Boreas Mühendislik A.Ş.');
    expect(save()).toBeDisabled();
    expect(discard()).toBeDisabled();

    // Typing the saved value back is "not different" either.
    await user.type(name, 'x');
    await user.type(name, '{Backspace}');
    expect(save()).toBeDisabled();
  });

  it('AC4_whitespace_only_edit_is_not_a_change', async () => {
    const { user } = open();
    const name = await nameField();

    await user.type(name, '   ');
    expect(save()).toBeDisabled();
    expect(discard()).toBeDisabled();
    expect(screen.queryByText('Kaydedilmemiş değişiklik var')).not.toBeInTheDocument();

    await user.type(name, 'x');
    expect(save()).toBeEnabled();
  });

  it('M1_hints_match_the_mockup_and_the_name_is_capped_and_described', async () => {
    const { user } = open();
    const name = await nameField();

    expect(name).toHaveAttribute('maxlength', '100');
    expect(name).toHaveAccessibleDescription('En çok 100 karakter. Menüde ve raporlarda görünür.');
    expect(screen.getByLabelText('Saat dilimi')).toHaveAccessibleDescription(
      'Bugün ve dönem sınırları bu saat diliminde hesaplanır.',
    );
    expect(screen.getByLabelText('Para birimi')).toHaveAccessibleDescription(
      'Tüm tutarlar KDV hariç, tek para birimiyle tutulur.',
    );
    expect(screen.getByRole('button', { name: /Mali yıl başlangıcı/ })).toHaveAccessibleDescription(
      'Mali yıl başlangıcı henüz kullanılmıyor: Karne ve Hedefler takvim yılıyla çalışır.',
    );

    await user.clear(name); // an error replaces the hint as the description
    expect(name).toHaveAccessibleDescription('Kurum adı boş olamaz.');
  });

  it('AC2_empty_and_too_long_names_are_refused_beside_the_field', async () => {
    const { fetchMock, user } = open();
    const name = await nameField();

    await user.clear(name);
    expect(name).toHaveAttribute('aria-invalid', 'true');
    const message = screen.getByText('Kurum adı boş olamaz.');
    expect(name).toHaveAccessibleDescription('Kurum adı boş olamaz.');
    expect(message).toBeInTheDocument();
    expect(save()).toBeDisabled();

    await user.type(name, '   ');
    expect(screen.getByText('Kurum adı boş olamaz.')).toBeInTheDocument();

    await user.clear(name);
    await user.type(name, 'a'.repeat(105));
    expect(name).toHaveValue('a'.repeat(100)); // maxLength stops typing at 100
    expect(name).not.toHaveAttribute('aria-invalid');
    fireEvent.change(name, { target: { value: 'a'.repeat(101) } }); // a value that got past maxLength
    expect(screen.getByText('Kurum adı en çok 100 karakter olabilir.')).toBeInTheDocument();
    expect(save()).toBeDisabled();

    await user.type(name, '{Backspace}');
    expect(name).not.toHaveAttribute('aria-invalid');
    expect(save()).toBeEnabled();
    expect(putCalls(fetchMock)).toHaveLength(0);
  });

  it('AC2_save_trims_updates_the_rail_footer_without_reload_and_shows_saved', async () => {
    const { fetchMock, user } = open({
      [SETTINGS_SAVE_URL]: () => json(200, ORG_SETTINGS_SAVED),
    });
    const name = await nameField();
    expect(document.querySelector('.rail .foot')).toHaveTextContent('Boreas Mühendislik A.Ş.');
    const meCalls = () => fetchMock.mock.calls.filter((call) => String(call[0]) === '/api/me').length;
    const before = meCalls();

    await user.clear(name);
    await user.type(name, '  Boreas Mühendislik ve Enerji A.Ş.  ');
    await user.click(save());

    expect(
      await screen.findByText(/Kurum adı menüde güncellendi; değişiklik olay kaydına yazıldı\./),
    ).toBeInTheDocument();
    expect(
      bodyOf(
        fetchMock,
        fetchMock.mock.calls.findIndex((call) => (call[1] as RequestInit | undefined)?.method === 'PUT'),
      ),
    ).toEqual({
      name: 'Boreas Mühendislik ve Enerji A.Ş.',
      fiscalYearStartMonth: 1,
      version: 3,
    });
    expect(name).toHaveValue('Boreas Mühendislik ve Enerji A.Ş.');
    // The rail footer shows the saved name at once (before: the loaded one).
    expect(document.querySelector('.rail .foot')).toHaveTextContent('Boreas Mühendislik ve Enerji A.Ş.');
    expect(meCalls()).toBe(before); // no extra /api/me, no loading flash
    expect(save()).toBeDisabled();
  });

  it('AC4_saved_banner_disables_kaydet', async () => {
    const { user } = open({
      [SETTINGS_SAVE_URL]: () => json(200, orgSettings({ fiscalYearStartMonth: 4, version: 4 })),
    });
    await nameField();

    await user.click(screen.getByRole('button', { name: /Mali yıl başlangıcı/ }));
    await user.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}{Enter}');
    expect(screen.getByRole('button', { name: /Mali yıl başlangıcı/ })).toHaveTextContent('Nisan');
    await user.click(save());

    const banner = await screen.findByText('Değişiklik olay kaydına yazıldı.');
    expect(banner.closest('[role="status"]')).not.toBeNull();
    expect(save()).toBeDisabled();
    expect(discard()).toBeDisabled();

    // Editing again dismisses the banner.
    await user.type(await nameField(), 'x');
    expect(screen.queryByText('Değişiklik olay kaydına yazıldı.')).not.toBeInTheDocument();
  });

  it('AC4_double_click_one_request', async () => {
    const pending = deferred<Response>();
    const { fetchMock, user } = open({ [SETTINGS_SAVE_URL]: () => pending.promise });
    const name = await nameField();
    await user.type(name, 'x');

    const button = save();
    await user.dblClick(button);

    expect(putCalls(fetchMock)).toHaveLength(1);
    expect(name).toBeDisabled();
    expect(button).toBeDisabled();
    expect(discard()).toBeDisabled();
    // Spec 0018 CB-5: the button and the status line both read "Kaydediliyor…" (was one exact text for the status line).
    expect(document.querySelector('.fstat')).toHaveTextContent(/^Kaydediliyor…$/);
    expect(button).toHaveTextContent(/^Kaydediliyor…$/);

    pending.resolve(json(200, orgSettings({ name: 'Boreas Mühendislik A.Ş.x', version: 4 })));
    expect(await screen.findByText(/Kurum bilgileri kaydedildi\./)).toBeInTheDocument();
  });

  it('CB5_saving_button_reads_kaydediliyor_without_spinner', async () => {
    const pending = deferred<Response>();
    const { user } = open({ [SETTINGS_SAVE_URL]: () => pending.promise });
    await user.type(await nameField(), 'x');
    expect(save()).toBeEnabled();

    await user.click(save());

    const busy = screen.getByRole('button', { name: 'Kaydediliyor…' });
    expect(busy).toBeDisabled();
    expect(busy).toHaveAttribute('aria-busy', 'true');
    expect(busy.querySelector('.spin')).toBeNull();

    pending.resolve(json(200, orgSettings({ name: 'Boreas Mühendislik A.Ş.x', version: 4 })));
    expect(await screen.findByText(/Kurum bilgileri kaydedildi\./)).toBeInTheDocument();
    expect(save()).not.toHaveAttribute('aria-busy');
    expect(save()).toBeDisabled();
  });

  it('CB4_kaydet_without_a_change_is_disabled_and_not_busy', async () => {
    open();
    await nameField();

    expect(save()).toBeDisabled();
    expect(save()).not.toHaveAttribute('aria-busy');
  });

  it('AC4_network_and_500_keep_values_plain_message', async () => {
    const { fetchMock, user } = open({
      [SETTINGS_SAVE_URL]: [
        () => problem(500, 'Boom'),
        () => Promise.reject(new TypeError('network')),
        () => json(200, orgSettings({ name: 'X', version: 4 })),
      ],
    });
    const name = await nameField();
    await user.clear(name);
    await user.type(name, 'Yeni Ad');

    await user.click(save());
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, değişikliklerin kaydedilmedi. Yazdıkların burada duruyor; yeniden dene.',
    );
    expect(alert).not.toHaveTextContent(/500|Boom|network/);
    expect(name).toHaveValue('Yeni Ad');
    expect(save()).toBeEnabled();

    await user.click(save()); // network failure
    expect(await screen.findByRole('alert')).toHaveTextContent('Kaydedilemedi.');
    expect(name).toHaveValue('Yeni Ad');
    expect(save()).toBeEnabled();

    await user.click(save()); // third try works
    expect(await screen.findByText(/Kurum bilgileri kaydedildi\./)).toBeInTheDocument();
    expect(putCalls(fetchMock)).toHaveLength(3);
  });

  it('AC2_server_400_names_the_field_and_moves_focus_to_it', async () => {
    const { user } = open({
      [SETTINGS_SAVE_URL]: () =>
        json(400, {
          type: 'about:blank',
          title: 'Validation',
          status: 400,
          errors: [{ property: 'Name', errors: ['Kurum adı en çok 100 karakter olabilir.'] }],
        }),
    });
    const name = await nameField();
    await user.type(name, 'x');
    await user.click(save());

    expect(await screen.findByText('Kurum adı en çok 100 karakter olabilir.')).toBeInTheDocument();
    expect(name).toHaveAttribute('aria-invalid', 'true');
    expect(name).toHaveAccessibleDescription('Kurum adı en çok 100 karakter olabilir.');
    await waitFor(() => expect(name).toHaveFocus());
  });

  it('AC5_conflict_keeps_values_reload_replaces', async () => {
    const { user } = open({
      [SETTINGS_SAVE_URL]: () => problem(409, 'Conflict'),
      [SETTINGS_URL]: [
        () => json(200, ORG_SETTINGS),
        () => json(200, orgSettings({ name: 'Başkasının Adı', fiscalYearStartMonth: 7, version: 5 })),
      ],
    });
    const name = await nameField();
    await user.clear(name);
    await user.type(name, 'Benim Adım');
    await user.click(save());

    const banner = await screen.findByRole('alert');
    expect(banner).toHaveTextContent(
      'Kurum bilgileri bu arada değişti. Başka bir kurum sahibi seninle aynı anda kaydetti. Hiçbir şey kaydedilmedi; yazdıkların burada duruyor.',
    );
    expect(screen.getByRole('button', { name: 'Güncel değerleri yükle' })).not.toHaveClass('btn-ghost');
    expect(name).toHaveValue('Benim Adım'); // what the user typed is kept
    expect(save()).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Güncel değerleri yükle' }));
    expect(await screen.findByDisplayValue('Başkasının Adı')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Mali yıl başlangıcı/ })).toHaveTextContent('Temmuz');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(save()).toBeDisabled(); // the loaded values are the saved ones

    // A save after the reload carries the new version.
    await user.type(screen.getByLabelText('Kurum adı'), '!');
    expect(save()).toBeEnabled();
  });

  it('M2_focus_moves_to_the_saved_banner_after_a_save', async () => {
    const { user } = open({ [SETTINGS_SAVE_URL]: () => json(200, ORG_SETTINGS_SAVED) });
    const name = await nameField();
    await user.type(name, 'x');
    await user.click(save());

    const banner = (await screen.findByText(/Kurum bilgileri kaydedildi\./)).closest('[role="status"]');
    expect(banner).not.toBeNull();
    await waitFor(() => expect(document.activeElement).toBe(banner));
  });

  it('M2_focus_moves_to_the_banner_after_409_and_to_the_name_after_reload', async () => {
    const { user } = open({
      [SETTINGS_SAVE_URL]: () => problem(409, 'Conflict'),
      [SETTINGS_URL]: [
        () => json(200, ORG_SETTINGS),
        () => json(200, orgSettings({ name: 'Başkasının Adı', version: 5 })),
      ],
    });
    await user.type(await nameField(), 'x');
    await user.click(save());

    const banner = await screen.findByRole('alert');
    await waitFor(() => expect(document.activeElement).toBe(banner));

    await user.click(screen.getByRole('button', { name: 'Güncel değerleri yükle' }));
    expect(await screen.findByDisplayValue('Başkasının Adı')).toBeInTheDocument();
    await waitFor(() => expect(document.activeElement).toBe(screen.getByLabelText('Kurum adı')));
  });

  it('M2_focus_moves_to_the_name_field_after_vazgec', async () => {
    const { user } = open();
    const name = await nameField();
    await user.type(name, 'x');
    await user.click(discard());

    expect(discard()).toBeDisabled();
    await waitFor(() => expect(document.activeElement).toBe(name));
  });

  it('L3_footer_status_matches_the_mockup', async () => {
    const { user } = open();
    const name = await nameField();
    const status = () => document.querySelector('.ffoot .fstat');

    expect(status()).toHaveTextContent(/^$/); // idle: nothing (no "Mali yıl … ayında başlar")

    await user.type(name, 'x');
    expect(status()).toHaveTextContent('Kaydedilmemiş değişiklik var');

    await user.clear(name); // validation error: no unsaved-changes text
    expect(screen.getByText('Kurum adı boş olamaz.')).toBeInTheDocument();
    expect(status()).toHaveTextContent(/^$/);
  });
});
