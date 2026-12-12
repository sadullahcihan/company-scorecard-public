import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { KARNE_QUARTER, OWNER_ME, VIEWER_ME, deferred, json, mockFetch, problem, renderApp } from '../test/helpers';
import type { OrganizationUser } from '../api/organization';
import {
  ORG_SETTINGS,
  ORG_USERS,
  ORG_USER_ITEMS,
  SETTINGS_URL,
  USERS_URL,
  orgUser,
  userDeactivateUrl,
  userReactivateUrl,
  userRoleUrl,
  usersChanged,
} from '../test/settingsFixtures';
import { openSettings, ownerRoutes } from '../test/usersHelpers';

describe('Settings', () => {
  it('AC1_owner_sees_form_users_and_categories_buttons_disabled', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(await screen.findByLabelText('Kurum adı')).toHaveValue('Boreas Mühendislik A.Ş.');
    expect(screen.getByRole('heading', { level: 1, name: 'Ayarlar' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Mali yıl başlangıcı/ })).toHaveTextContent('Ocak');
    expect(screen.getByLabelText('Saat dilimi')).toHaveValue('Europe/Istanbul (UTC+03:00)');
    expect(screen.getByLabelText('Saat dilimi')).toHaveAttribute('readonly');
    expect(screen.getByLabelText('Para birimi')).toHaveValue('Türk lirası (TRY)');
    expect(screen.getAllByText('değiştirilemez')).toHaveLength(2);
    expect(screen.getByRole('button', { name: 'Kaydet' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(await screen.findByRole('table', { name: 'Kurumun kullanıcıları' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 2, name: 'Gider kategorileri' })).toBeInTheDocument();
    expect(screen.queryByText('Ayarlar yakında')).not.toBeInTheDocument();
  });

  it('AC8_api_403_on_settings_shows_no_permission', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => problem(403, 'Forbidden'),
      [USERS_URL]: () => problem(403, 'Forbidden'),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/403|Forbidden/)).not.toBeInTheDocument();
  });

  it('AC8_non_owner_calls_no_organization_endpoint', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, VIEWER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(
      fetchMock.mock.calls.map((call) => String(call[0])).filter((url) => url.includes('/api/organization')),
    ).toEqual([]);
  });

  it('AC11_loading_skeleton_announced', async () => {
    const settings = deferred<Response>();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => settings.promise,
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(await screen.findByRole('status')).toHaveTextContent('Ayarlar yükleniyor');
    expect(screen.getByRole('heading', { level: 1, name: 'Ayarlar' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 2, name: 'Gider kategorileri' })).toBeInTheDocument();
    expect(screen.queryByLabelText('Kurum adı')).not.toBeInTheDocument();
    // AC-15 (spec 0012): the user list's skeleton keeps "+ Kullanıcı ekle", disabled until the list is there.
    expect(screen.getByRole('button', { name: '+ Kullanıcı ekle' })).toBeDisabled();

    settings.resolve(json(200, ORG_SETTINGS));
    expect(await screen.findByLabelText('Kurum adı')).toBeInTheDocument();
    expect(screen.queryByText('Ayarlar yükleniyor')).not.toBeInTheDocument();
  });

  it('AC11_page_error_retry', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: [() => problem(500, 'Boom'), () => json(200, ORG_SETTINGS)],
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 2, name: 'Ayarlar şu an yüklenemedi' })).toBeInTheDocument();
    expect(screen.queryByText(/500|Boom/)).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));
    expect(await screen.findByLabelText('Kurum adı')).toHaveValue('Boreas Mühendislik A.Ş.');
  });

  it('AC11_users_error_form_still_usable', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
      [USERS_URL]: [() => problem(500, 'Boom'), () => json(200, ORG_USERS)],
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Kullanıcılar yüklenemedi' })).toBeInTheDocument();
    const name = screen.getByLabelText('Kurum adı');
    await user.type(name, ' Ltd.');
    expect(name).toHaveValue('Boreas Mühendislik A.Ş. Ltd.');
    expect(screen.getByRole('button', { name: 'Kaydet' })).toBeEnabled();

    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));
    expect(await screen.findByRole('table', { name: 'Kurumun kullanıcıları' })).toBeInTheDocument();
    expect(screen.getByLabelText('Kurum adı')).toHaveValue('Boreas Mühendislik A.Ş. Ltd.'); // the form was not reset
  });

  it('AC12_labels_keyboard_path_and_phone_class', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });

    const name = await screen.findByLabelText('Kurum adı');
    expect(screen.getByRole('heading', { level: 2, name: 'Kurum bilgileri' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 2, name: 'Kullanıcılar' })).toBeInTheDocument();
    // Tab order: name → month → the read-only facts (focusable) → buttons.
    name.focus();
    await user.tab();
    expect(screen.getByRole('button', { name: /Mali yıl başlangıcı/ })).toHaveFocus();
    await user.tab();
    expect(screen.getByLabelText('Saat dilimi')).toHaveFocus();
    await user.tab();
    expect(screen.getByLabelText('Para birimi')).toHaveFocus();
    // The e-mail column is hidden on a phone by the page's own CSS class (one column, no horizontal scroll).
    expect(screen.getByRole('table', { name: 'Kurumun kullanıcıları' }).closest('.card')).toHaveClass('sec');
    expect(document.querySelector('.set-layout')).not.toBeNull();
  });

  it.each([
    ['Viewer', 'GÖRÜNTÜLEYİCİ'],
    ['Sales', 'SATIŞ'],
    ['Finance', 'FİNANS'],
  ])('AC6_non_owner_%s_sees_no_permission_with_their_role', async (role, pill) => {
    mockFetch({
      'GET /api/me': () => json(200, { ...OWNER_ME, userName: 'Ayşe Demir', role }),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/ayarlar', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Ayarlar yalnız kurum sahibine açık\./)).toHaveTextContent(`Rolün: ${pill}`);
    expect(screen.queryByText('Ayarlar yakında')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: "Karne'ye dön" }));
    expect(window.location.pathname).toBe('/karne');
    expect(await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
  });

  it('AC6_api_403_shows_no_permission', async () => {
    mockFetch({ 'GET /api/me': () => problem(403, 'Forbidden') });
    renderApp('/ayarlar', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/403|Forbidden/)).not.toBeInTheDocument();
  });

  it('M1_L1_two_columns_form_and_categories_left_users_right_with_the_mockup_subtitle', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });
    await screen.findByLabelText('Kurum adı');

    const layout = document.querySelector('.set-layout');
    expect(layout?.children).toHaveLength(2);
    const left = layout?.children[0] as HTMLElement;
    const right = layout?.children[1] as HTMLElement;
    expect(left).toHaveClass('set-col');
    expect(left.querySelector('h2')).toHaveTextContent('Kurum bilgileri');
    expect(left.querySelectorAll('h2')[1]).toHaveTextContent('Gider kategorileri');
    expect(right.querySelector('h2')).toHaveTextContent('Kullanıcılar');
    expect(
      screen.getByText('Kurum bilgileri, kullanıcılar ve gider kategorileri · Yalnız Kurum Sahibi görür'),
    ).toBeInTheDocument();
  });

  it('L4_loading_skeleton_has_card_titles_in_the_same_layout', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => deferred<Response>().promise,
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });
    await screen.findByRole('status');

    const layout = document.querySelector('.set-layout');
    expect(layout?.children).toHaveLength(2);
    expect(layout?.children[0]).toHaveClass('set-col');
    const titles = Array.from(layout?.querySelectorAll('.ch') ?? []).map((node) => node.textContent);
    expect(titles).toEqual(['Kurum bilgileri', 'Gider kategorileri', 'Kullanıcılar']);
    expect(layout?.querySelectorAll('.sk').length).toBeGreaterThanOrEqual(8); // label/field pairs and list rows
    expect(
      screen.getByText('Kurum bilgileri, kullanıcılar ve gider kategorileri · Yalnız Kurum Sahibi görür'),
    ).toBeInTheDocument();
  });

  it('L7_load_error_shows_the_page_subtitle', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [SETTINGS_URL]: () => problem(500, 'Boom'),
      [USERS_URL]: () => json(200, ORG_USERS),
    });
    renderApp('/ayarlar', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 2, name: 'Ayarlar şu an yüklenemedi' })).toBeInTheDocument();
    expect(
      screen.getByText('Kurum bilgileri, kullanıcılar ve gider kategorileri · Yalnız Kurum Sahibi görür'),
    ).toBeInTheDocument();
  });

  it('AC7_self_change_warns_then_sign_in_oturumun_sona_erdi', async () => {
    const refreshed = usersChanged(
      [orgUser({ id: 'u-selim', role: 'Finance', version: 2, isCurrentUser: true }), ...ORG_USER_ITEMS.slice(1)],
      'u-selim',
    );
    const { user } = await openSettings(ownerRoutes({ [userRoleUrl('u-selim')]: () => json(200, refreshed) }));
    await user.click(screen.getByRole('button', { name: 'Selim Boreas için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Rolü değiştir' }));
    const dialog = await screen.findByRole('dialog', { name: 'Rolü değiştir — Selim Boreas' });
    expect(dialog).toHaveTextContent('Kendi rolünü değiştiriyorsun: kaydedince oturumun kapanır');
    await user.click(within(dialog).getByRole('radio', { name: /Finans/ }));

    await user.click(within(dialog).getByRole('button', { name: 'Rolü değiştir' }));

    expect(await screen.findByText(/Oturumun sona erdi/)).toBeInTheDocument();
    expect(screen.queryByRole('table', { name: 'Kurumun kullanıcıları' })).not.toBeInTheDocument();
  });

  it('AC9_conflict_listeyi_yenile_closes_and_reloads', async () => {
    const { user } = await openSettings(
      ownerRoutes({
        [userDeactivateUrl('u-ayse')]: () =>
          json(409, { type: 'about:blank', title: 'Conflict', status: 409, detail: 'Kullanıcı bu arada değişti.' }),
      }),
    );
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    const dialog = await screen.findByRole('dialog', { name: 'Ayşe Kara pasife alınsın mı?' });
    await user.click(within(dialog).getByRole('button', { name: 'Pasife al' }));

    await user.click(await within(dialog).findByRole('button', { name: 'Listeyi yenile' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.getByRole('table', { name: 'Kurumun kullanıcıları' })).toBeInTheDocument();
  });

  it('AC14_banners_four_texts', async () => {
    const mk = (id: string, patch: Partial<OrganizationUser>) =>
      usersChanged(
        ORG_USER_ITEMS.map((u) => (u.id === id ? orgUser({ ...u, ...patch }) : u)),
        id,
      );
    const { user } = await openSettings(
      ownerRoutes({
        [userRoleUrl('u-ayse')]: () => json(200, mk('u-ayse', { role: 'Sales', version: 2 })),
        [userDeactivateUrl('u-mert')]: () => json(200, mk('u-mert', { status: 'Deactivated', version: 2 })),
        [userReactivateUrl('u-mert')]: () => json(200, mk('u-mert', { status: 'Active', version: 3 })),
      }),
    );
    await user.click(screen.getByRole('button', { name: 'Ayşe Kara için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Rolü değiştir' }));
    await user.click(screen.getByRole('radio', { name: /Satış/ }));
    await user.click(screen.getByRole('button', { name: 'Rolü değiştir' }));
    expect(await screen.findByText('Ayşe Kara artık Satış.')).toBeInTheDocument();
    // Only an addition carries the line about signing in.
    expect(screen.getByText('Ayşe Kara artık Satış.').closest('.alert')).toHaveTextContent(
      /^Ayşe Kara artık Satış\. Değişiklik olay kaydına yazıldı\.$/,
    );

    await user.click(screen.getByRole('button', { name: 'Mert Aydın için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Pasife al' }));
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Pasife al' }));
    expect(await screen.findByText('Mert Aydın pasife alındı.')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Mert Aydın için işlemler' }));
    await user.click(screen.getByRole('menuitem', { name: 'Yeniden etkinleştir' }));
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Yeniden etkinleştir' }));
    expect(await screen.findByText('Mert Aydın yeniden etkinleştirildi.')).toBeInTheDocument();
    expect(screen.getByText('Değişiklik olay kaydına yazıldı.')).toBeInTheDocument();
  });
});
