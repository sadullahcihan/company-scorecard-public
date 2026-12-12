import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { Me } from '../api/types';
import { getToken } from '../auth/session';
import { KARNE_QUARTER, SALES_ME, deferred, json, mockFetch, renderApp } from '../test/helpers';

const ELIF: Me = {
  ...SALES_ME,
  userName: 'Elif Şahin',
  email: 'elif.sahin@boreas.example',
  passwordChangeRequired: true,
};
const ELIF_DONE: Me = { ...ELIF, passwordChangeRequired: false };
const NEW_TOKEN = 'header.replacement.signature';

const initial = () => screen.getByLabelText('Kurum sahibinin verdiği şifre');
const fresh = () => screen.getByLabelText('Yeni şifre');
const repeat = () => screen.getByLabelText('Yeni şifre (tekrar)');
const submit = () => screen.getByRole('button', { name: /Şifremi belirle|Kaydediliyor/ });

async function openForced(path: string, routes: Parameters<typeof mockFetch>[0] = {}) {
  const fetchMock = mockFetch({ 'GET /api/me': () => json(200, ELIF), ...routes });
  const user = userEvent.setup();
  renderApp(path, { signedIn: true });
  await screen.findByRole('heading', { level: 1, name: 'Şifreni belirle' });
  return { fetchMock, user };
}

async function fill(user: ReturnType<typeof userEvent.setup>) {
  await user.type(initial(), 'ilk-sifre-12345');
  await user.type(fresh(), 'elifin-kendi-sifresi');
  await user.type(repeat(), 'elifin-kendi-sifresi');
}

describe('ForcedPasswordPage', () => {
  it('AC10_neutral_intro_line', async () => {
    await openForced('/karne');
    expect(
      screen.getByText('Kurum sahibinin verdiği şifreyle giriş yaptın. Devam etmek için onu kendi şifrenle değiştir.'),
    ).toBeInTheDocument();
    expect(screen.queryByText(/İlk kez giriş yaptın/)).not.toBeInTheDocument();
  });

  it.each(['/karne', '/ayarlar', '/hesabim', '/teklifler'])('AC4_any_path_opens_sifreni_belirle (%s)', async (path) => {
    await openForced(path);
    expect(window.location.pathname).toBe('/sifre-belirle');
    expect(screen.queryByRole('navigation', { name: 'Ana menü' })).not.toBeInTheDocument();
    expect(
      screen.getByText('Kurum sahibinin verdiği şifreyle giriş yaptın. Devam etmek için onu kendi şifrenle değiştir.'),
    ).toBeInTheDocument();
    expect(screen.getByText('Elif Şahin · elif.sahin@boreas.example')).toBeInTheDocument();
    await waitFor(() => expect(initial()).toHaveFocus());
    expect(screen.getByRole('button', { name: 'Çıkış yap' })).toBeInTheDocument();
  });

  it('AC4_karne_banner_after_change', async () => {
    const { user } = await openForced('/sifre-belirle', {
      'GET /api/me': [() => json(200, ELIF), () => json(200, ELIF_DONE)],
      'PUT /api/me/password': () => json(200, { accessToken: NEW_TOKEN, expiresAt: '2026-12-06T06:30:00Z' }),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    await fill(user);
    await user.click(submit());

    const banner = await screen.findByText('Şifren belirlendi.');
    expect(banner.closest('.alert')).toHaveAttribute('role', 'status');
    expect(banner.closest('.alert')).toHaveTextContent(
      'Şifren belirlendi. Hoş geldin, Elif. Bundan sonra kendi şifrenle giriş yaparsın.',
    );
    expect(window.location.pathname).toBe('/karne');
    expect(getToken()).toBe(NEW_TOKEN);
    expect(screen.getByRole('navigation', { name: 'Ana menü' })).toBeInTheDocument();
  });

  it('R6_restricted_any_path_fires_no_data_request', async () => {
    const { fetchMock } = await openForced('/karne');
    const requests = fetchMock.mock.calls.map(
      ([url, init]) => `${((init as RequestInit | undefined)?.method ?? 'GET').toUpperCase()} ${String(url)}`,
    );
    expect(requests).toEqual(['GET /api/me']);
  });

  it('R6_after_change_never_back_to_sifre_belirle', async () => {
    const { fetchMock, user } = await openForced('/sifre-belirle', {
      'GET /api/me': [() => json(200, ELIF), () => json(200, ELIF_DONE)],
      'PUT /api/me/password': () => json(200, { accessToken: NEW_TOKEN, expiresAt: '2026-12-06T06:30:00Z' }),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    await fill(user);
    const replace = vi.spyOn(window.history, 'replaceState');
    const push = vi.spyOn(window.history, 'pushState');
    try {
      await user.click(submit());
      await screen.findByText('Şifren belirlendi.');
      const visited = [...replace.mock.calls, ...push.mock.calls].map((call) => String(call[2]));
      expect(visited).not.toContain('/sifre-belirle');
      expect(window.location.pathname).toBe('/karne');
      const identityReads = fetchMock.mock.calls.filter(([url]) => String(url) === '/api/me');
      expect(identityReads).toHaveLength(1);
    } finally {
      replace.mockRestore();
      push.mockRestore();
    }
  });

  it('AC2_errors_focus_first', async () => {
    const { fetchMock, user } = await openForced('/sifre-belirle');
    await user.type(initial(), 'ilk-sifre-12345');
    await user.type(fresh(), 'ilk-sifre-12345');
    await user.type(repeat(), 'baska');
    await user.click(submit());

    expect(fresh()).toHaveFocus();
    expect(fresh()).toHaveAccessibleDescription('Yeni şifre mevcut şifreyle aynı olamaz.');
    expect(repeat()).toHaveAccessibleDescription('Şifreler aynı değil.');
    expect(fetchMock.mock.calls.some(([, init]) => (init as RequestInit | undefined)?.method === 'PUT')).toBe(false);
  });

  it('AC5_wrong_initial_emptied_and_focused', async () => {
    const { user } = await openForced('/sifre-belirle', {
      'PUT /api/me/password': () =>
        json(400, { errors: [{ property: 'CurrentPassword', errors: ['Kurum sahibinin verdiği şifre hatalı.'] }] }),
    });
    await fill(user);
    await user.click(submit());

    await waitFor(() => expect(initial()).toHaveAccessibleDescription('Kurum sahibinin verdiği şifre hatalı.'));
    expect(initial()).toHaveValue('');
    expect(initial()).toHaveFocus();
    expect(fresh()).toHaveValue('elifin-kendi-sifresi');
    expect(window.location.pathname).toBe('/sifre-belirle');
  });

  it('AC16_saving_disabled_one_request', async () => {
    const pending = deferred<Response>();
    const { fetchMock, user } = await openForced('/sifre-belirle', { 'PUT /api/me/password': () => pending.promise });
    await fill(user);
    await user.dblClick(submit());

    expect(submit()).toBeDisabled();
    expect(submit()).toHaveTextContent('Kaydediliyor…');
    expect(initial()).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Çıkış yap' })).toBeDisabled();
    expect(fetchMock.mock.calls.filter(([, init]) => (init as RequestInit | undefined)?.method === 'PUT')).toHaveLength(
      1,
    );
    pending.resolve(json(500, { status: 500 }));
    await screen.findByRole('alert');
  });

  it('AC16_network_500_keeps_values_kaydedilemedi', async () => {
    const { user } = await openForced('/sifre-belirle', { 'PUT /api/me/password': () => json(500, { status: 500 }) });
    await fill(user);
    await user.click(submit());

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Kaydedilemedi. Bir sorun oluştu, şifren değişmedi. Yeniden dene.',
    );
    expect(initial()).toHaveValue('ilk-sifre-12345');
    expect(repeat()).toHaveValue('elifin-kendi-sifresi');
    expect(submit()).toBeEnabled();
    expect(window.location.pathname).toBe('/sifre-belirle');
  });

  it('AC15_autocomplete_never_prefilled', async () => {
    await openForced('/sifre-belirle');
    expect(initial()).toHaveAttribute('autocomplete', 'current-password');
    expect(fresh()).toHaveAttribute('autocomplete', 'new-password');
    expect(repeat()).toHaveAttribute('autocomplete', 'new-password');
    for (const field of [initial(), fresh(), repeat()]) expect(field).toHaveValue('');
  });

  it('AC6_sign_out_ends_the_session', async () => {
    const { user } = await openForced('/sifre-belirle');
    await user.click(screen.getByRole('button', { name: 'Çıkış yap' }));
    expect(getToken()).toBeNull();
    expect(window.location.pathname).toBe('/giris');
  });
});
