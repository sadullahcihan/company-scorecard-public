import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { getToken } from '../auth/session';
import { APP_VERSION } from '../version';
import {
  EXPIRES_AT,
  KARNE_QUARTER,
  OWNER_ME,
  TOKEN,
  bodyOf,
  deferred,
  json,
  mockFetch,
  problem,
  renderApp,
} from '../test/helpers';

const email = () => screen.getByLabelText('E-posta');
const password = () => screen.getByLabelText('Şifre');
const submit = () => screen.getByRole('button', { name: /Giriş yap/ });

describe('Login', () => {
  it('V1_3_left_panel_shows_the_latest_app_version', () => {
    mockFetch({});
    renderApp('/giris');
    expect(screen.getByText(APP_VERSION)).toBeInTheDocument();
    expect(screen.queryByText(/walking skeleton/)).not.toBeInTheDocument();
  });

  it('AC2_empty_state_focuses_email_and_keyboard_path_is_email_password_submit', async () => {
    mockFetch({});
    const user = userEvent.setup();
    renderApp('/giris');

    expect(screen.getByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(email()).toHaveFocus();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();

    await user.tab();
    expect(password()).toHaveFocus();
    await user.tab();
    expect(submit()).toHaveFocus();
  });

  it('AC1_success_sends_email_exactly_as_typed_stores_token_and_lands_on_karne', async () => {
    const fetchMock = mockFetch({
      'POST /api/auth/login': () => json(200, { accessToken: TOKEN, expiresAt: EXPIRES_AT }),
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(200, KARNE_QUARTER),
    });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'Selim@Boreas.com.tr');
    await user.type(password(), 'dogru-sifre-123');
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('heading', { level: 1, name: '2026 4. çeyrek' })).toBeInTheDocument();
    expect(window.location.pathname).toBe('/karne');
    expect(bodyOf(fetchMock, 0)).toEqual({ email: 'Selim@Boreas.com.tr', password: 'dogru-sifre-123' });
    expect(getToken()).toBe(TOKEN);
    const meInit = fetchMock.mock.calls[1]?.[1] as RequestInit;
    expect((meInit.headers as Record<string, string>).Authorization).toBe(`Bearer ${TOKEN}`);
  });

  it('AC2_invalid_credentials_show_generic_message_focus_it_and_keep_the_password', async () => {
    mockFetch({ 'POST /api/auth/login': () => problem(401, 'Unauthorized') });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'selim@boreas.com.tr');
    await user.type(password(), 'yanlis-sifre-1');
    await user.click(submit());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('E-posta veya şifre hatalı.');
    expect(alert).toHaveFocus();
    expect(password()).toHaveValue('yanlis-sifre-1');
    expect(email()).toHaveValue('selim@boreas.com.tr');
    expect(email()).toHaveAttribute('aria-invalid', 'true');
    expect(password()).toHaveAccessibleDescription('E-posta veya şifre hatalı.');
    expect(getToken()).toBeNull();
    expect(window.location.pathname).toBe('/giris');
    expect(screen.queryByText(/401|Unauthorized/)).not.toBeInTheDocument();
  });

  it.each([
    ['a 5xx response', () => problem(500, 'Internal Server Error')],
    ['a network failure', () => Promise.reject(new TypeError('Failed to fetch'))],
  ])('AC2_server_error_on_%s_shows_unavailable_message_without_detail', async (_case, handler) => {
    mockFetch({ 'POST /api/auth/login': handler });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'selim@boreas.com.tr');
    await user.type(password(), 'dogru-sifre-123');
    await user.click(submit());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Şu an giriş yapılamıyor. Biraz sonra yeniden dene.');
    expect(screen.queryByText(/500|Internal|Failed to fetch/)).not.toBeInTheDocument();
    expect(email()).not.toHaveAttribute('aria-invalid');
    expect(getToken()).toBeNull();
  });

  it('AC2_loading_disables_fields_and_button_while_the_request_is_in_flight', async () => {
    const pending = deferred<Response>();
    mockFetch({
      'POST /api/auth/login': () => pending.promise,
      'GET /api/me': () => json(200, OWNER_ME),
    });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'selim@boreas.com.tr');
    await user.type(password(), 'dogru-sifre-123');
    await user.click(submit());

    const busy = await screen.findByRole('button', { name: 'Giriş yapılıyor…' });
    expect(busy).toBeDisabled();
    expect(busy).toHaveAttribute('aria-busy', 'true');
    expect(email()).toBeDisabled();
    expect(password()).toBeDisabled();

    pending.resolve(json(200, { accessToken: TOKEN, expiresAt: EXPIRES_AT }));
    await waitFor(() => expect(window.location.pathname).toBe('/karne'));
  });

  it('AC7_lock_alert_focused', async () => {
    mockFetch({
      'POST /api/auth/login': () =>
        json(429, { title: 'Too many failed attempts', status: 429, code: 'SIGN_IN_LOCKED', detail: 'x' }),
    });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'ceren@boreas.example');
    await user.type(password(), 'dogru-sifre-123');
    await user.click(submit());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent(
      'Çok fazla hatalı deneme. Bu e-posta adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni hatırlamıyorsan kurum sahibine başvur.',
    );
    expect(alert).toHaveClass('err');
    expect(alert).toHaveFocus();
    expect(email()).toHaveAttribute('aria-invalid', 'true');
    expect(getToken()).toBeNull();
  });

  it('AC10_amber_alert', async () => {
    mockFetch({
      'POST /api/auth/login': () => json(429, { title: 'Too many requests', status: 429, code: 'RATE_LIMITED' }),
    });
    const user = userEvent.setup();
    renderApp('/giris');

    await user.type(email(), 'ayse@boreas.example');
    await user.type(password(), 'dogru-sifre-123');
    await user.click(submit());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Çok fazla giriş denemesi. Bir dakika sonra yeniden dene.');
    expect(alert).toHaveClass('warn');
    expect(alert).toHaveFocus();
    expect(email()).not.toHaveAttribute('aria-invalid');
    expect(getToken()).toBeNull();
  });
});
