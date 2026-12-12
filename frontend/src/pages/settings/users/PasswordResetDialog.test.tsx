import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { deferred, json } from '../../../test/helpers';
import {
  ORG_USER_ITEMS,
  USERS_URL,
  detailProblemBody,
  fieldProblemBody,
  orgUser,
  orgUsers,
  userResetUrl,
  usersChanged,
} from '../../../test/settingsFixtures';
import { callsTo, openSettings, ownerRoutes, sentTo } from '../../../test/usersHelpers';

const MERT = 'u-mert';
const RESET_URL = userResetUrl(MERT);
const AFTER_RESET = usersChanged(
  ORG_USER_ITEMS.map((u) => (u.id === MERT ? orgUser({ ...u, version: 2 }) : u)),
  MERT,
);

async function openReset(routes = ownerRoutes()) {
  const opened = await openSettings(routes);
  await opened.user.click(screen.getByRole('button', { name: 'Mert Aydın için işlemler' }));
  await opened.user.click(screen.getByRole('menuitem', { name: 'Şifreyi sıfırla' }));
  const dialog = await screen.findByRole('dialog', { name: 'Şifreyi sıfırla — Mert Aydın' });
  return { ...opened, dialog };
}

describe('PasswordResetDialog', () => {
  it('AC10_texts_labels_aria_pressed_focus_on_field', async () => {
    const { user, dialog } = await openReset();

    expect(dialog).toHaveAccessibleDescription(
      'Kullanıcıya yeni bir geçici şifre verirsin; ilk girişinde onu kendi şifresiyle değiştirmesi istenir.',
    );
    expect(
      within(dialog)
        .getAllByRole('listitem')
        .map((item) => item.textContent),
    ).toEqual([
      'Eski şifresi artık giriş yapmaz; açık oturumları hemen kapanır.',
      'Çok fazla hatalı deneme yüzünden giriş kilitliyse kilit kalkar.',
      'Rolü, durumu, teklif ve işleri değişmez.',
    ]);
    const field = within(dialog).getByLabelText('Geçici şifre');
    expect(field).toHaveFocus();
    expect(field).toHaveAttribute('type', 'password');
    expect(
      within(dialog).getByText(/En az 10, en çok 128 karakter\. Şifreyi kullanıcıya güvenli bir yoldan ilet/),
    ).toBeInTheDocument();

    const show = within(dialog).getByRole('button', { name: 'Göster' });
    expect(show).toHaveAttribute('aria-pressed', 'false');
    await user.click(show);
    expect(show).toHaveAttribute('aria-pressed', 'true');
    expect(field).toHaveAttribute('type', 'text');
  });

  it('AC9_new_password_never_prefilled', async () => {
    const { user, dialog } = await openReset();
    const field = within(dialog).getByLabelText('Geçici şifre');
    expect(field).toHaveValue('');
    expect(field).toHaveAttribute('autocomplete', 'new-password');
    await user.type(field, 'gecici-sifre-12');
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));

    await user.click(screen.getByRole('button', { name: 'Mert Aydın için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Şifreyi sıfırla' }));

    expect(within(await screen.findByRole('dialog')).getByLabelText('Geçici şifre')).toHaveValue('');
  });

  it('AC4_error_focus_aria_invalid', async () => {
    const { user, dialog, fetchMock } = await openReset();
    const field = within(dialog).getByLabelText('Geçici şifre');

    await user.type(field, '123456789');
    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    expect(within(dialog).getByText('Şifre en az 10 karakter olmalı.')).toBeInTheDocument();
    expect(field).toHaveAttribute('aria-invalid', 'true');
    expect(field).toHaveFocus();
    await user.clear(field);
    await user.type(field, 'a'.repeat(129));
    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));
    expect(within(dialog).getByText('Şifre en çok 128 karakter olabilir.')).toBeInTheDocument();
    expect(callsTo(fetchMock, RESET_URL)).toBe(0);
  });

  it('AC4_server_field_error_shown_under_the_field', async () => {
    const { user, dialog } = await openReset(
      ownerRoutes({
        [RESET_URL]: () => json(400, fieldProblemBody('TemporaryPassword', 'Şifre en az 10 karakter olmalı.')),
      }),
    );
    await user.type(within(dialog).getByLabelText('Geçici şifre'), 'gecici-sifre-12');

    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    expect(await within(dialog).findByText('Şifre en az 10 karakter olmalı.')).toBeInTheDocument();
    await waitFor(() => expect(within(dialog).getByLabelText('Geçici şifre')).toHaveFocus());
  });

  it('AC1_success_banner_focus_to_menu_button', async () => {
    const { user, dialog, fetchMock } = await openReset(ownerRoutes({ [RESET_URL]: () => json(200, AFTER_RESET) }));
    await user.type(within(dialog).getByLabelText('Geçici şifre'), '  gecici sifre 12  ');

    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sentTo(fetchMock, RESET_URL)).toEqual([{ version: 1, temporaryPassword: '  gecici sifre 12  ' }]);
    const banner = document.querySelector('.usr-banner');
    expect(banner).toHaveTextContent(
      'Mert Aydın için geçici şifre belirlendi. Açık oturumları kapandı; ilk girişinde kendi şifresini belirleyecek. Değişiklik olay kaydına yazıldı.',
    );
    expect(document.body).not.toHaveTextContent('gecici sifre 12');
    expect(within(screen.getByText('Mert Aydın').closest('tr')!).getByText('SATIŞ')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Mert Aydın için işlemler' })).toHaveFocus();
  });

  it('AC9_saving_disabled_one_request', async () => {
    const hold = deferred<Response>();
    const { user, dialog, fetchMock } = await openReset(ownerRoutes({ [RESET_URL]: () => hold.promise }));
    await user.type(within(dialog).getByLabelText('Geçici şifre'), 'gecici-sifre-12');

    await user.dblClick(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    const saving = await within(dialog).findByRole('button', { name: 'Sıfırlanıyor…' });
    expect(saving).toBeDisabled();
    expect(within(dialog).getByLabelText('Geçici şifre')).toBeDisabled();
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(callsTo(fetchMock, RESET_URL)).toBe(1);
    hold.resolve(json(200, AFTER_RESET));
  });

  it('AC9_network_500_keeps_value_kaydedilemedi', async () => {
    const { user, dialog } = await openReset(
      ownerRoutes({ [RESET_URL]: () => json(500, detailProblemBody(500, 'Boom')) }),
    );
    await user.type(within(dialog).getByLabelText('Geçici şifre'), 'gecici-sifre-12');

    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, şifre değişmedi. Yazdığın şifre burada duruyor; yeniden dene.',
    );
    expect(dialog).not.toHaveTextContent(/500|Boom/);
    expect(within(dialog).getByLabelText('Geçici şifre')).toHaveValue('gecici-sifre-12');
    expect(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' })).toBeEnabled();
  });

  it('AC5_rejected_400_message', async () => {
    const { user, dialog } = await openReset(
      ownerRoutes({ [RESET_URL]: () => json(400, detailProblemBody(400, 'Bu kullanıcının şifresi sıfırlanamaz.')) }),
    );
    await user.type(within(dialog).getByLabelText('Geçici şifre'), 'gecici-sifre-12');

    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Bu kullanıcının şifresi sıfırlanamaz. Hiçbir şey değişmedi.',
    );
    expect(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' })).toBeDisabled();
  });

  it('AC7_conflict_message_listeyi_yenile', async () => {
    const reloaded = orgUsers([
      ...ORG_USER_ITEMS.filter((u) => u.id !== MERT),
      orgUser({ id: MERT, fullName: 'Mert Aydın', role: 'Viewer', version: 2 }),
    ]);
    const { user, dialog, fetchMock } = await openReset(
      ownerRoutes({
        [RESET_URL]: () => json(409, detailProblemBody(409, 'Kullanıcı bu arada değişti.')),
        [USERS_URL]: [() => json(200, orgUsers()), () => json(200, reloaded)],
      }),
    );
    await user.type(within(dialog).getByLabelText('Geçici şifre'), 'gecici-sifre-12');
    await user.click(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent(
      'Mert Aydın bu arada değişti. Başka bir kurum sahibi bu kullanıcıyı senden önce güncelledi. Hiçbir şey kaydedilmedi.',
    );
    expect(within(dialog).getByRole('button', { name: 'Şifreyi sıfırla' })).toBeDisabled();

    await user.click(within(alert).getByRole('button', { name: 'Listeyi yenile' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() => expect(callsTo(fetchMock, USERS_URL)).toBe(2));
  });

  it('AC10_esc_vazgec_no_request_focus_back_trap', async () => {
    const { user, dialog, fetchMock } = await openReset();
    // Tab cycles inside the dialog.
    for (let i = 0; i < 6; i += 1) await user.tab();
    expect(dialog).toContainElement(document.activeElement as HTMLElement);

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Mert Aydın için işlemler' })).toHaveFocus();
    expect(callsTo(fetchMock, RESET_URL)).toBe(0);
  });
});
