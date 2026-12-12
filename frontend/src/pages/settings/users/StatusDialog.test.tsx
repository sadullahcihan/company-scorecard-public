import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { json } from '../../../test/helpers';
import {
  DEACTIVATED_USER,
  ORG_USER_ITEMS,
  ORG_USER_ITEMS_WITH_DEACTIVATED,
  detailProblemBody,
  orgUser,
  orgUsers,
  userDeactivateUrl,
  userReactivateUrl,
  USERS_URL,
  usersChanged,
} from '../../../test/settingsFixtures';
import { callsTo, openSettings, ownerRoutes, sentTo } from '../../../test/usersHelpers';

const AYSE_OFF = orgUser({
  id: 'u-ayse',
  fullName: 'Ayşe Kara',
  email: 'ayse@boreas.example',
  role: 'Viewer',
  status: 'Deactivated',
  version: 2,
});
const AFTER_DEACTIVATE = usersChanged([...ORG_USER_ITEMS.filter((u) => u.id !== 'u-ayse'), AYSE_OFF], 'u-ayse');
const CEM_BACK = orgUser({ ...DEACTIVATED_USER, status: 'Active', version: 4 });
const AFTER_REACTIVATE = usersChanged([...ORG_USER_ITEMS, CEM_BACK], 'u-cem');

describe('StatusDialog', () => {
  it('AC6_deactivate_confirmation_vazgec_changes_nothing', async () => {
    const { user, fetchMock } = await openSettings(ownerRoutes());
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Ayşe Kara pasife alınsın mı?' });
    expect(within(dialog).getByRole('heading', { name: 'Ayşe Kara pasife alınsın mı?' })).toBeInTheDocument();
    expect(
      within(within(dialog).getByRole('list'))
        .getAllByRole('listitem')
        .map((item) => item.textContent),
    ).toEqual([
      'Açık oturumu hemen kapanır, giriş yapamaz.',
      'Sorumlu olduğu teklif ve işler olduğu gibi kalır; yeni tekliflerde sorumlu olarak seçilemez.',
      'Hesabı silinmez; istediğin zaman yeniden etkinleştirebilirsin.',
    ]);
    expect(dialog).toHaveAccessibleDescription(expect.stringContaining('Açık oturumu hemen kapanır'));

    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(callsTo(fetchMock, userDeactivateUrl('u-ayse'))).toBe(0);
    expect(screen.queryByText('PASİF')).not.toBeInTheDocument();
  });

  it('AC6_deactivate_row_muted_pasif_banner', async () => {
    const { user, fetchMock } = await openSettings(
      ownerRoutes({ [userDeactivateUrl('u-ayse')]: () => json(200, AFTER_DEACTIVATE) }),
    );
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Ayşe Kara pasife alınsın mı?' });

    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sentTo(fetchMock, userDeactivateUrl('u-ayse'))).toEqual([{ version: 1 }]);
    const row = screen.getByText('Ayşe Kara').closest('tr')!;
    expect(row).toHaveClass('usr-row-off');
    expect(within(row).getByText('PASİF')).toBeInTheDocument();
    expect(screen.getByText('Ayşe Kara pasife alındı.')).toBeInTheDocument();
    expect(screen.getByText('Değişiklik olay kaydına yazıldı.')).toBeInTheDocument();
    expect(screen.getByText(/6 kullanıcı · 2 etkin kurum sahibi · 1 pasif/)).toBeInTheDocument();
  });

  it('AC6_reactivate_confirmation_restores_the_user', async () => {
    const routes = ownerRoutes({
      [USERS_URL]: () => json(200, orgUsers(ORG_USER_ITEMS_WITH_DEACTIVATED)),
      [userReactivateUrl('u-cem')]: () => json(200, AFTER_REACTIVATE),
    });
    const { user, fetchMock } = await openSettings(routes);
    await user.click(screen.getByRole('button', { name: 'Cem Eski için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Yeniden etkinleştir' }));
    const dialog = await screen.findByRole('dialog', { name: 'Cem Eski yeniden etkinleştirilsin mi?' });
    expect(
      within(within(dialog).getByRole('list'))
        .getAllByRole('listitem')
        .map((item) => item.textContent),
    ).toEqual(['Görüntüleyici rolüyle geri gelir.', 'Eski şifresiyle hemen giriş yapabilir; şifre değişmez.']);

    await user.click(within(dialog).getByRole('button', { name: 'Yeniden etkinleştir' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sentTo(fetchMock, userReactivateUrl('u-cem'))).toEqual([{ version: 3 }]);
    expect(screen.getByText('Cem Eski yeniden etkinleştirildi.')).toBeInTheDocument();
    expect(screen.queryByText('PASİF')).not.toBeInTheDocument();
  });

  it('AC7_last_owner_refusal_in_the_dialog', async () => {
    const refused = () => json(400, detailProblemBody(400, 'Kurumda en az bir etkin kurum sahibi kalmalı.'));
    const { user } = await openSettings(ownerRoutes({ [userDeactivateUrl('u-derya')]: refused }));
    await user.click(screen.getByRole('button', { name: 'Derya Yıldız için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Derya Yıldız pasife alınsın mı?' });

    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Kurumda en az bir etkin kurum sahibi kalmalı.');
    // Spec 0018 CB-6 (replaces the old "toBeEnabled": after a refusal the action waits until the dialog is reopened).
    expect(within(dialog).getByRole('button', { name: 'Pasife al' })).toBeDisabled();
  });

  it('CB6_last_owner_refusal_disables_pasife_al_until_reopened', async () => {
    const refused = () => json(400, detailProblemBody(400, 'Kurumda en az bir etkin kurum sahibi kalmalı.'));
    const { user, fetchMock } = await openSettings(ownerRoutes({ [userDeactivateUrl('u-derya')]: refused }));
    const openDialog = async () => {
      await user.click(screen.getByRole('button', { name: 'Derya Yıldız için işlemler' }));
      await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
      return screen.findByRole('dialog', { name: 'Derya Yıldız pasife alınsın mı?' });
    };
    const dialog = await openDialog();
    expect(within(dialog).getByRole('button', { name: 'Pasife al' })).toBeEnabled();

    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Kurumda en az bir etkin kurum sahibi kalmalı.');
    const action = within(dialog).getByRole('button', { name: 'Pasife al' });
    expect(action).toBeDisabled();
    expect(action).not.toHaveAttribute('aria-busy');
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toBeEnabled();
    await user.click(action);
    expect(callsTo(fetchMock, userDeactivateUrl('u-derya'))).toBe(1);

    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    const reopened = await openDialog();
    expect(within(reopened).getByRole('button', { name: 'Pasife al' })).toBeEnabled();
    expect(within(reopened).queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC14_network_failure_keeps_the_dialog_open_kaydedilemedi', async () => {
    const { user } = await openSettings(
      ownerRoutes({ [userDeactivateUrl('u-ayse')]: () => json(500, detailProblemBody(500, 'Boom')) }),
    );
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Ayşe Kara pasife alınsın mı?' });

    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, kullanıcı pasife alınmadı. Yeniden dene.',
    );
    expect(dialog).not.toHaveTextContent(/500|Boom/);
    expect(within(dialog).getByRole('button', { name: 'Pasife al' })).toBeEnabled();
  });

  it('AC9_conflict_offers_listeyi_yenile', async () => {
    const { user, fetchMock } = await openSettings(
      ownerRoutes({
        [userDeactivateUrl('u-ayse')]: () => json(409, detailProblemBody(409, 'Kullanıcı bu arada değişti.')),
        [USERS_URL]: [
          () => json(200, orgUsers()),
          () => json(200, orgUsers([...ORG_USER_ITEMS.filter((u) => u.id !== 'u-ayse'), AYSE_OFF])),
        ],
      }),
    );
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Ayşe Kara pasife alınsın mı?' });
    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent(
      'Ayşe Kara bu arada değişti. Başka bir kurum sahibi bu kullanıcıyı senden önce güncelledi. Hiçbir şey kaydedilmedi.',
    );
    expect(within(dialog).getByRole('button', { name: 'Pasife al' })).toBeDisabled();

    await user.click(within(alert).getByRole('button', { name: 'Listeyi yenile' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() => expect(callsTo(fetchMock, USERS_URL)).toBe(2));
    expect(within(screen.getByText('Ayşe Kara').closest('tr')!).getByText('PASİF')).toBeInTheDocument();
  });
});
