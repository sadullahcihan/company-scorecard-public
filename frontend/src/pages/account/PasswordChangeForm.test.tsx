import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { getToken } from '../../auth/session';
import { FINANCE_ME, TOKEN, bodyOf, deferred, json, mockFetch, renderApp } from '../../test/helpers';

const NEW_TOKEN = 'header.replacement.signature';
const NEW_EXPIRES = '2026-12-06T06:30:00Z';

const current = () => screen.getByLabelText('Mevcut şifre');
const fresh = () => screen.getByLabelText('Yeni şifre');
const repeat = () => screen.getByLabelText('Yeni şifre (tekrar)');
const submit = () => screen.getByRole('button', { name: /Şifreyi değiştir|Kaydediliyor/ });

async function openAccount(routes: Parameters<typeof mockFetch>[0] = {}) {
  const fetchMock = mockFetch({ 'GET /api/me': () => json(200, FINANCE_ME), ...routes });
  const user = userEvent.setup();
  renderApp('/hesabim', { signedIn: true });
  await screen.findByRole('heading', { level: 2, name: 'Şifre değiştir' });
  return { fetchMock, user };
}

async function fill(user: ReturnType<typeof userEvent.setup>, values: [string, string, string]) {
  if (values[0] !== '') await user.type(current(), values[0]);
  if (values[1] !== '') await user.type(fresh(), values[1]);
  if (values[2] !== '') await user.type(repeat(), values[2]);
}

const putCalls = (fetchMock: ReturnType<typeof mockFetch>) =>
  fetchMock.mock.calls.filter(([, init]) => (init as RequestInit | undefined)?.method === 'PUT');

describe('PasswordChangeForm (Hesabım)', () => {
  it('AC1_page_shows_identity_and_form_rail_marks_nothing', async () => {
    await openAccount();
    expect(screen.getByRole('heading', { level: 1, name: 'Hesabım' })).toBeInTheDocument();
    const info = screen.getByRole('region', { name: 'Hesap bilgileri' });
    expect(within(info).getByText('Fatma Yıldız')).toBeInTheDocument();
    expect(within(info).getByText('selim@boreas.example')).toBeInTheDocument();
    expect(within(info).getByText('FİNANS')).toBeInTheDocument();
    expect(within(info).getByText('Boreas Mühendislik A.Ş.')).toBeInTheDocument();
    expect(within(info).getByText('Ad, e-posta ve rolü kurum sahibi değiştirir.')).toBeInTheDocument();
    expect(
      screen.getByText('Şifreni değiştirince diğer cihaz ve sekmelerdeki oturumların kapanır; bu oturum açık kalır.'),
    ).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Ana menü' });
    expect(within(nav).queryByRole('link', { current: 'page' })).not.toBeInTheDocument();
  });

  it('AC1_success_banner_fields_empty', async () => {
    const { fetchMock, user } = await openAccount({
      'PUT /api/me/password': () => json(200, { accessToken: NEW_TOKEN, expiresAt: NEW_EXPIRES }),
    });
    await fill(user, ['eski-sifre-123', '  yeni sifre 12 ', '  yeni sifre 12 ']);
    await user.click(submit());

    await screen.findByText('Şifren değiştirildi.');
    const ok = screen.getByText('Şifren değiştirildi.').closest('.alert');
    expect(ok).toHaveAttribute('role', 'status');
    expect(ok).toHaveTextContent(
      'Şifren değiştirildi. Diğer cihaz ve sekmelerdeki oturumların kapandı. Değişiklik olay kaydına yazıldı.',
    );
    expect(current()).toHaveValue('');
    expect(fresh()).toHaveValue('');
    expect(repeat()).toHaveValue('');
    // Not trimmed; the caller's own password only (no id of any kind).
    const putIndex = fetchMock.mock.calls.findIndex(([, init]) => (init as RequestInit | undefined)?.method === 'PUT');
    expect(bodyOf(fetchMock, putIndex)).toEqual({
      currentPassword: 'eski-sifre-123',
      newPassword: '  yeni sifre 12 ',
      newPasswordRepeat: '  yeni sifre 12 ',
    });
    // The replacement token is kept; the page stays (no new sign-in).
    expect(getToken()).toBe(NEW_TOKEN);
    expect(window.location.pathname).toBe('/hesabim');
    expect(screen.getByRole('heading', { level: 1, name: 'Hesabım' })).toBeInTheDocument();
  });

  it('AC2_errors_focus_first', async () => {
    const { fetchMock, user } = await openAccount();
    await fill(user, ['', 'kisa12345', 'baska-12345']);
    await user.click(submit());

    expect(current()).toHaveFocus();
    expect(current()).toHaveAttribute('aria-invalid', 'true');
    expect(current()).toHaveAccessibleDescription('Mevcut şifreni yaz.');
    expect(fresh()).toHaveAccessibleDescription('Şifre en az 10 karakter olmalı.');
    expect(repeat()).toHaveAccessibleDescription('Şifreler aynı değil.');
    expect(putCalls(fetchMock)).toHaveLength(0);
  });

  it('AC3_wrong_current_emptied_focused_lock_banner', async () => {
    const { user } = await openAccount({
      'PUT /api/me/password': [
        () =>
          json(400, {
            detail: 'Validation',
            errors: [{ property: 'CurrentPassword', errors: ['Mevcut şifre hatalı.'] }],
          }),
        () => json(429, { title: 'Too many failed attempts', status: 429, code: 'SIGN_IN_LOCKED', detail: 'x' }),
      ],
    });
    await fill(user, ['yanlis-sifre-1', 'yeni-sifre-1234', 'yeni-sifre-1234']);
    await user.click(submit());

    await waitFor(() => expect(current()).toHaveAccessibleDescription('Mevcut şifre hatalı.'));
    expect(current()).toHaveValue('');
    expect(current()).toHaveFocus();
    expect(fresh()).toHaveValue('yeni-sifre-1234');
    expect(repeat()).toHaveValue('yeni-sifre-1234');

    await user.type(current(), 'dogru-sifre-12');
    await user.click(submit());
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent(
      'Çok fazla hatalı deneme. Şifre değişikliği ve bu e-posta adresiyle giriş 15 dakika kapalı. Bu oturum açık kalır; 15 dakika sonra yeniden dene.',
    );
    expect(alert).toHaveFocus();
    expect(getToken()).toBe(TOKEN);
    expect(window.location.pathname).toBe('/hesabim');
  });

  it('AC16_saving_disabled_one_request', async () => {
    const pending = deferred<Response>();
    const { fetchMock, user } = await openAccount({ 'PUT /api/me/password': () => pending.promise });
    await fill(user, ['eski-sifre-123', 'yeni-sifre-1234', 'yeni-sifre-1234']);
    await user.dblClick(submit());

    expect(submit()).toBeDisabled();
    expect(submit()).toHaveTextContent('Kaydediliyor…');
    expect(submit()).toHaveAttribute('aria-busy', 'true');
    expect(current()).toBeDisabled();
    expect(fresh()).toBeDisabled();
    expect(repeat()).toBeDisabled();
    for (const toggle of screen.getAllByRole('button', { name: /^Göster/ })) expect(toggle).toBeDisabled();
    expect(putCalls(fetchMock)).toHaveLength(1);
    pending.resolve(json(200, { accessToken: NEW_TOKEN, expiresAt: NEW_EXPIRES }));
    await screen.findByText('Şifren değiştirildi.');
  });

  it.each([
    ['network', () => Promise.reject(new TypeError('Failed to fetch'))],
    [
      '500',
      () => json(500, { title: 'Internal Server Error', status: 500, detail: 'NullReferenceException at line 42' }),
    ],
  ] as const)('AC16_network_500_keeps_values_kaydedilemedi (%s)', async (_, handler) => {
    const { user } = await openAccount({ 'PUT /api/me/password': handler as () => Response });
    await fill(user, ['eski-sifre-123', 'yeni-sifre-1234', 'yeni-sifre-1234']);
    await user.click(submit());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Kaydedilemedi. Bir sorun oluştu, şifren değişmedi. Yeniden dene.');
    expect(screen.queryByText(/500|NullReference|Failed to fetch/)).not.toBeInTheDocument();
    expect(current()).toHaveValue('eski-sifre-123');
    expect(fresh()).toHaveValue('yeni-sifre-1234');
    expect(submit()).toBeEnabled();
  });

  it('AC15_autocomplete_never_prefilled_and_toggles', async () => {
    const { user } = await openAccount();
    expect(current()).toHaveAttribute('autocomplete', 'current-password');
    expect(fresh()).toHaveAttribute('autocomplete', 'new-password');
    expect(repeat()).toHaveAttribute('autocomplete', 'new-password');
    for (const field of [current(), fresh(), repeat()]) {
      expect(field).toHaveValue('');
      expect(field).toHaveAttribute('type', 'password');
    }
    const toggle = screen.getByRole('button', { name: 'Göster: Yeni şifre' });
    expect(toggle).toHaveAttribute('aria-pressed', 'false');
    await user.click(toggle);
    expect(toggle).toHaveAttribute('aria-pressed', 'true');
    expect(fresh()).toHaveAttribute('type', 'text');
    expect(current()).toHaveAttribute('type', 'password');
  });
});
