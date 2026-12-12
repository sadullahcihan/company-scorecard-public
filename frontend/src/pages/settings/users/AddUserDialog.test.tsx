import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { deferred, json } from '../../../test/helpers';
import {
  ORG_USER_ITEMS,
  USER_ADD_URL,
  detailProblemBody,
  fieldProblemBody,
  orgUser,
  usersChanged,
} from '../../../test/settingsFixtures';
import { callsTo, openSettings, ownerRoutes, sentTo } from '../../../test/usersHelpers';

const NEW_USER = orgUser({
  id: 'u-eda',
  fullName: 'Eda Karaca',
  email: 'eda@boreas.example',
  role: 'Finance',
  version: 1,
});
// The server's order: Finance after Sales, before Viewer.
const AFTER_ADD = usersChanged([...ORG_USER_ITEMS.slice(0, 5), NEW_USER, ORG_USER_ITEMS[5]!], 'u-eda');

async function openAdd(routes = ownerRoutes()) {
  const opened = await openSettings(routes);
  await opened.user.click(screen.getByRole('button', { name: '+ Kullanıcı ekle' }));
  const dialog = await screen.findByRole('dialog', { name: 'Kullanıcı ekle' });
  return { ...opened, dialog };
}

async function fillValid(
  user: ReturnType<typeof import('@testing-library/user-event').default.setup>,
  dialog: HTMLElement,
) {
  await user.type(within(dialog).getByLabelText('Ad soyad'), '  Eda Karaca ');
  await user.type(within(dialog).getByLabelText('E-posta'), 'eda@boreas.example');
  await user.click(within(dialog).getByRole('radio', { name: /Finans/ }));
  await user.type(within(dialog).getByLabelText('Başlangıç şifresi'), 'ilk-sifre-12345');
}

describe('AddUserDialog', () => {
  it('AC2_success_closes_row_yeni_banner_focus_to_actions', async () => {
    const { user, dialog, fetchMock } = await openAdd(ownerRoutes({ [USER_ADD_URL]: () => json(201, AFTER_ADD) }));
    // None preselected, and the password is a password field with its toggle.
    expect(
      within(dialog)
        .getAllByRole('radio')
        .filter((radio) => (radio as HTMLInputElement).checked),
    ).toHaveLength(0);
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toHaveAttribute('type', 'password');
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toHaveAttribute('autocomplete', 'new-password');
    await fillValid(user, dialog);

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sentTo(fetchMock, USER_ADD_URL)).toEqual([
      { fullName: 'Eda Karaca', email: 'eda@boreas.example', role: 'Finance', password: 'ilk-sifre-12345' },
    ]);
    const row = screen.getByText('Eda Karaca').closest('tr')!;
    expect(within(row).getByText('yeni')).toBeInTheDocument();
    expect(row).toHaveClass('usr-row-new');
    expect(document.querySelectorAll('tr.usr-row-new')).toHaveLength(1);
    expect(screen.getByText('Eda Karaca eklendi.')).toBeInTheDocument();
    expect(screen.getByText('Değişiklik olay kaydına yazıldı.')).toBeInTheDocument();
    expect(screen.getByText('Eda Karaca eklendi.').closest('.alert')).toHaveTextContent(
      // Spec 0017, requirement 8 (AC-6) replaced the 0012 banner line.
      'Eda Karaca eklendi. Finans rolüyle; ilk girişinde verdiğin şifreyi değiştirecek. Değişiklik olay kaydına yazıldı.',
    );
    expect(screen.getByText(/7 kullanıcı · 2 etkin kurum sahibi/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Eda Karaca için işlemler' })).toHaveFocus();
  });

  // Spec 0017, requirement 8 (AC-6): the intro and the password hint replaced the 0012 texts; the other hints are unchanged.
  it('AC6_subtitle_and_hint_texts', async () => {
    const { dialog } = await openAdd();

    expect(dialog).toHaveAccessibleDescription(
      'Kullanıcı bu kuruma eklenir. İlk girişinde verdiğin şifreyi kendi şifresiyle değiştirmesi istenir.',
    );
    expect(within(dialog).getByLabelText('Ad soyad')).toHaveAccessibleDescription('En çok 100 karakter.');
    expect(within(dialog).getByLabelText('E-posta')).toHaveAccessibleDescription(
      'Giriş bu adresle yapılır; harfler yazıldığı gibi saklanır.',
    );
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toHaveAccessibleDescription(
      'En az 10, en çok 128 karakter. Şifreyi kullanıcıya güvenli bir yoldan ilet; kullanıcı ilk girişte değiştirecek.',
    );
  });

  it('AC16_role_cards_carry_the_mockup_descriptions', async () => {
    const { dialog } = await openAdd();

    expect(
      within(within(dialog).getByRole('group', { name: 'Rol' }))
        .getAllByRole('radio')
        .map((radio) => radio.closest('label')!.textContent),
    ).toEqual([
      'Kurum SahibiHer şey: hedefler, ayarlar, kullanıcılar.',
      'SatışMüşteriler ve teklifler; yalnız kendi işlerini görür.',
      'Finansİşler, faturalar, tahsilatlar ve giderler.',
      'GörüntüleyiciYalnız okur; hiçbir şeyi değiştiremez.',
    ]);
  });

  it('AC3_messages_aria_invalid_focus_first_invalid', async () => {
    const { user, dialog, fetchMock } = await openAdd();

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    expect(within(dialog).getByText('Ad soyad boş olamaz.')).toBeInTheDocument();
    expect(within(dialog).getByText('Geçerli bir e-posta adresi yaz.')).toBeInTheDocument();
    expect(within(dialog).getByText('Bir rol seç.')).toBeInTheDocument();
    expect(within(dialog).getByText('Şifre en az 10 karakter olmalı.')).toBeInTheDocument();
    const name = within(dialog).getByLabelText('Ad soyad');
    expect(name).toHaveAttribute('aria-invalid', 'true');
    expect(name).toHaveAttribute('aria-describedby', expect.stringContaining('-message'));
    expect(within(dialog).getByLabelText('E-posta')).toHaveAttribute('aria-invalid', 'true');
    expect(within(dialog).getByRole('group', { name: 'Rol' })).toHaveAttribute('aria-invalid', 'true');
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toHaveAttribute('aria-invalid', 'true');
    expect(name).toHaveFocus();
    expect(callsTo(fetchMock, USER_ADD_URL)).toBe(0);
  });

  it('AC3_focus_goes_to_the_first_invalid_field_not_the_first_field', async () => {
    const { user, dialog } = await openAdd();
    await user.type(within(dialog).getByLabelText('Ad soyad'), 'Eda');
    await user.type(within(dialog).getByLabelText('E-posta'), 'eda@boreas');

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    expect(within(dialog).getByLabelText('E-posta')).toHaveFocus();
  });

  it('AC3_boundaries_name_101_email_321_password_129', async () => {
    const { user, dialog } = await openAdd();
    await user.click(within(dialog).getByRole('radio', { name: /Satış/ }));
    await user.type(within(dialog).getByLabelText('Ad soyad'), 'a'.repeat(101));
    await user.type(within(dialog).getByLabelText('E-posta'), `${'a'.repeat(317)}@b.c`.slice(0, 321));
    await user.click(within(dialog).getByLabelText('Başlangıç şifresi'));
    await user.paste('p'.repeat(129));

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    expect(within(dialog).getByText('Ad soyad en çok 100 karakter olabilir.')).toBeInTheDocument();
    expect(within(dialog).getByText('Şifre en çok 128 karakter olabilir.')).toBeInTheDocument();
  });

  it('AC4_email_taken_beside_field', async () => {
    const taken = () => json(400, fieldProblemBody('Email', 'Bu e-posta adresi zaten kullanılıyor.'));
    const { user, dialog } = await openAdd(ownerRoutes({ [USER_ADD_URL]: taken }));
    await fillValid(user, dialog);

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    expect(await within(dialog).findByText('Bu e-posta adresi zaten kullanılıyor.')).toBeInTheDocument();
    const email = within(dialog).getByLabelText('E-posta');
    expect(email).toHaveAttribute('aria-invalid', 'true');
    await waitFor(() => expect(email).toHaveFocus());
    expect(within(dialog).getByLabelText('Ad soyad')).toHaveValue('  Eda Karaca ');
    expect(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' })).toBeEnabled();
  });

  it('AC13_password_empty_on_reopen', async () => {
    const { user, dialog } = await openAdd();
    await user.type(within(dialog).getByLabelText('Başlangıç şifresi'), 'ilk-sifre-12345');
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));

    await user.click(screen.getByRole('button', { name: '+ Kullanıcı ekle' }));

    const reopened = await screen.findByRole('dialog', { name: 'Kullanıcı ekle' });
    expect(within(reopened).getByLabelText('Başlangıç şifresi')).toHaveValue('');
    expect(within(reopened).getByLabelText('Ad soyad')).toHaveValue('');
  });

  it('AC14_saving_disabled_one_request', async () => {
    const hold = deferred<Response>();
    const { user, dialog, fetchMock } = await openAdd(ownerRoutes({ [USER_ADD_URL]: () => hold.promise }));
    await fillValid(user, dialog);

    const submit = within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' });
    await user.dblClick(submit);

    expect(await within(dialog).findByRole('button', { name: /Ekleniyor/ })).toBeDisabled();
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(within(dialog).getByLabelText('Ad soyad')).toBeDisabled();
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toBeDisabled();
    expect(within(dialog).getByRole('radio', { name: /Finans/ })).toBeDisabled();
    expect(callsTo(fetchMock, USER_ADD_URL)).toBe(1);

    hold.resolve(json(201, AFTER_ADD));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(callsTo(fetchMock, USER_ADD_URL)).toBe(1);
  });

  it('AC14_network_500_keeps_values_kaydedilemedi', async () => {
    const { user, dialog } = await openAdd(
      ownerRoutes({
        [USER_ADD_URL]: [
          () => json(500, detailProblemBody(500, 'Boom')),
          () => Promise.reject(new TypeError('network')),
        ],
      }),
    );
    await fillValid(user, dialog);

    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, kullanıcı eklenmedi. Yazdıkların burada duruyor; yeniden dene.',
    );
    expect(dialog).not.toHaveTextContent(/500|Boom|network/);
    expect(within(dialog).getByLabelText('Ad soyad')).toHaveValue('  Eda Karaca ');
    expect(within(dialog).getByLabelText('E-posta')).toHaveValue('eda@boreas.example');
    expect(within(dialog).getByLabelText('Başlangıç şifresi')).toHaveValue('ilk-sifre-12345');
    expect(within(dialog).getByRole('radio', { name: /Finans/ })).toBeChecked();
    expect(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' })).toBeEnabled();

    // A network failure ends the same way.
    await user.click(within(dialog).getByRole('button', { name: 'Kullanıcıyı ekle' }));
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Kaydedilemedi.');
    expect(screen.getByRole('dialog', { name: 'Kullanıcı ekle' })).toBeInTheDocument();
  });

  it('AC14_esc_vazgec_no_request_focus_back', async () => {
    const { user, dialog, fetchMock } = await openAdd();
    const opener = screen.getByRole('button', { name: '+ Kullanıcı ekle' });
    await user.type(within(dialog).getByLabelText('Ad soyad'), 'Eda');

    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(opener).toHaveFocus();

    await user.click(opener);
    await user.click(
      within(await screen.findByRole('dialog', { name: 'Kullanıcı ekle' })).getByRole('button', { name: 'Vazgeç' }),
    );
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(opener).toHaveFocus();
    expect(callsTo(fetchMock, USER_ADD_URL)).toBe(0);
  });

  it('AC14_goster_toggles', async () => {
    const { user, dialog } = await openAdd();
    const password = within(dialog).getByLabelText('Başlangıç şifresi');
    const toggle = within(dialog).getByRole('button', { name: 'Göster' });
    expect(toggle).toHaveAttribute('aria-pressed', 'false');

    await user.click(toggle);
    expect(password).toHaveAttribute('type', 'text');
    expect(toggle).toHaveAttribute('aria-pressed', 'true');

    await user.click(toggle);
    expect(password).toHaveAttribute('type', 'password');
  });
});
