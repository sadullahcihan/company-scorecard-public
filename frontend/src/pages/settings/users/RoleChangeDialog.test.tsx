import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { deferred, json } from '../../../test/helpers';
import {
  ORG_USER_ITEMS,
  USERS_URL,
  detailProblemBody,
  orgUser,
  orgUsers,
  userRoleUrl,
  usersChanged,
} from '../../../test/settingsFixtures';
import { callsTo, openSettings, ownerRoutes, sentTo } from '../../../test/usersHelpers';

const CEREN = 'u-ceren';
const ROLE_URL = userRoleUrl(CEREN);
const CEREN_AS_VIEWER = orgUser({
  id: CEREN,
  fullName: 'Ceren Aksoy',
  email: 'ceren@boreas.example',
  role: 'Viewer',
  version: 2,
});
const AFTER_ROLE = usersChanged(
  [
    ...ORG_USER_ITEMS.filter((u) => u.id !== CEREN && u.id !== 'u-ayse'),
    orgUser({ id: 'u-ayse', fullName: 'Ayşe Kara', email: 'ayse@boreas.example', role: 'Viewer' }),
    CEREN_AS_VIEWER,
  ].sort((a, b) => a.fullName.localeCompare(b.fullName, 'tr')),
  CEREN,
);

async function openRole(routes = ownerRoutes(), who = 'Ceren Aksoy') {
  const opened = await openSettings(routes);
  await opened.user.click(screen.getByRole('button', { name: `${who} için işlemler` }));
  await opened.user.click(screen.getByRole('menuitem', { name: 'Rolü değiştir' }));
  const dialog = await screen.findByRole('dialog', { name: `Rolü değiştir — ${who}` });
  return { ...opened, dialog };
}

describe('RoleChangeDialog', () => {
  it('AC5_current_marked_save_disabled_until_other', async () => {
    const { user, dialog } = await openRole();

    expect(within(dialog).getAllByRole('radio')).toHaveLength(4);
    expect(within(dialog).getByRole('radio', { name: /Finans/ })).toBeChecked();
    expect(within(dialog).getByText('· şu anki')).toBeInTheDocument();
    expect(within(dialog).getByText('· şu anki').closest('label')).toHaveTextContent(/^Finans · şu anki/);
    expect(within(dialog).getAllByText(/şu anki/)).toHaveLength(1);
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeDisabled();

    await user.click(within(dialog).getByRole('radio', { name: /Görüntüleyici/ }));
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeEnabled();
    await user.click(within(dialog).getByRole('radio', { name: /Finans/ }));
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeDisabled();
  });

  it('AC16_title_names_the_user_and_the_lead_says_what_happens_to_the_session', async () => {
    const { dialog } = await openRole();

    expect(within(dialog).getByRole('heading', { name: 'Rolü değiştir — Ceren Aksoy' })).toBeInTheDocument();
    expect(dialog).toHaveAccessibleDescription(
      'Açık oturumu kapanır; yeniden girişte yeni rolüyle devam eder. Sorumlu olduğu teklif ve işler olduğu gibi kalır.',
    );
    expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC5_success_row_pill_changes_banner_names_the_role', async () => {
    const { user, dialog, fetchMock } = await openRole(ownerRoutes({ [ROLE_URL]: () => json(200, AFTER_ROLE) }));
    await user.click(within(dialog).getByRole('radio', { name: /Görüntüleyici/ }));

    await user.click(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sentTo(fetchMock, ROLE_URL)).toEqual([{ role: 'Viewer', version: 1 }]);
    expect(within(screen.getByText('Ceren Aksoy').closest('tr')!).getByText('GÖRÜNTÜLEYİCİ')).toBeInTheDocument();
    expect(screen.getByText('Ceren Aksoy artık Görüntüleyici.')).toBeInTheDocument();
    expect(screen.getByText('Değişiklik olay kaydına yazıldı.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ceren Aksoy için işlemler' })).toHaveFocus();
  });

  it('AC14_saving_disabled_one_request', async () => {
    const hold = deferred<Response>();
    const { user, dialog, fetchMock } = await openRole(ownerRoutes({ [ROLE_URL]: () => hold.promise }));
    await user.click(within(dialog).getByRole('radio', { name: /Satış/ }));

    await user.dblClick(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    await waitFor(() => expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeDisabled());
    expect(within(dialog).getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(callsTo(fetchMock, ROLE_URL)).toBe(1);
    hold.resolve(json(200, AFTER_ROLE));
  });

  it('AC14_network_500_keeps_values_kaydedilemedi', async () => {
    const { user, dialog } = await openRole(
      ownerRoutes({ [ROLE_URL]: () => json(500, detailProblemBody(500, 'Boom')) }),
    );
    await user.click(within(dialog).getByRole('radio', { name: /Satış/ }));

    await user.click(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, rol değişmedi. Seçimin burada duruyor; yeniden dene.',
    );
    expect(dialog).not.toHaveTextContent(/500|Boom/);
    expect(within(dialog).getByRole('radio', { name: /Satış/ })).toBeChecked();
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeEnabled();
  });

  it('AC14_esc_vazgec_no_request_focus_back', async () => {
    const { user, fetchMock } = await openRole();

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ceren Aksoy için işlemler' })).toHaveFocus();
    expect(callsTo(fetchMock, ROLE_URL)).toBe(0);
  });

  it('AC7_last_owner_refusal_shows_its_text_and_changes_nothing', async () => {
    const refused = () => json(400, detailProblemBody(400, 'Kurumda en az bir etkin kurum sahibi kalmalı.'));
    const { user, dialog } = await openRole(ownerRoutes({ [userRoleUrl('u-selim')]: refused }), 'Selim Boreas');
    await user.click(within(dialog).getByRole('radio', { name: /Finans/ }));

    await user.click(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent(
      'Kurumda en az bir etkin kurum sahibi kalmalı. Önce başka bir kullanıcıyı kurum sahibi yap. Hiçbir şey değişmedi.',
    );
    expect(within(alert).getByText('Kurumda en az bir etkin kurum sahibi kalmalı.').tagName).toBe('B');
    expect(dialog).toHaveAccessibleDescription(
      'Kendi rolünü değiştiriyorsun: kaydedince oturumun kapanır, yeni rolünle yeniden giriş yaparsın.',
    );
    expect(screen.getByRole('table', { name: 'Kurumun kullanıcıları' })).toBeInTheDocument();
    // The same choice would be refused again: saving waits for another role.
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeDisabled();
    await user.click(within(dialog).getByRole('radio', { name: /Görüntüleyici/ }));
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeEnabled();
  });

  it('AC9_conflict_listeyi_yenile_closes_and_reloads', async () => {
    const reloaded = orgUsers([
      ...ORG_USER_ITEMS.filter((u) => u.id !== CEREN),
      orgUser({ id: CEREN, fullName: 'Ceren Aksoy', role: 'Sales', version: 2 }),
    ]);
    const { user, dialog, fetchMock } = await openRole(
      ownerRoutes({
        [ROLE_URL]: () => json(409, detailProblemBody(409, 'Kullanıcı bu arada değişti.')),
        [USERS_URL]: [() => json(200, orgUsers()), () => json(200, reloaded)],
      }),
    );
    await user.click(within(dialog).getByRole('radio', { name: /Görüntüleyici/ }));
    await user.click(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent(
      'Ceren Aksoy bu arada değişti. Başka bir kurum sahibi bu kullanıcıyı senden önce güncelledi. Hiçbir şey kaydedilmedi.',
    );
    expect(within(alert).getByRole('button', { name: 'Listeyi yenile' })).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Rolü değiştir' })).toBeDisabled();

    await user.click(within(dialog).getByRole('button', { name: 'Listeyi yenile' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() => expect(callsTo(fetchMock, USERS_URL)).toBe(2));
    expect(within(screen.getByText('Ceren Aksoy').closest('tr')!).getByText('SATIŞ')).toBeInTheDocument();
  });
});
