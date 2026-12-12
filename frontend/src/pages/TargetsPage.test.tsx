import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  FINANCE_ME,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  deferred,
  json,
  mockFetch,
  problem,
  renderApp,
} from '../test/helpers';
import {
  TARGETS_2026,
  TARGETS_2027,
  TARGETS_CURRENT_URL,
  targetYear,
  targetsSaveUrl,
  targetsUrl,
} from '../test/targetsFixtures';

const TABLE = '2026 aylık hedef ve tahsil edilen';

const puts = (fetchMock: ReturnType<typeof mockFetch>) =>
  fetchMock.mock.calls.filter((call) => (call[1] as RequestInit | undefined)?.method === 'PUT');

async function openForm() {
  const user = userEvent.setup();
  renderApp('/hedefler', { signedIn: true });
  await screen.findByRole('table', { name: TABLE });
  await user.click(screen.getByRole('button', { name: 'Hedefleri düzenle' }));
  return user;
}

describe('TargetsPage (spec 0016)', () => {
  it('AC1_owner_list_heading_subtitle_chart_history_and_note', async () => {
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME), [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026) });
    renderApp('/hedefler', { signedIn: true });

    expect(await screen.findByRole('heading', { level: 1, name: 'Hedefler — 2026' })).toBeInTheDocument();
    expect(
      screen.getByText('Tahsil edilen gelir hedefi · aylık · 2026 takvim yılı · Tüm tutarlar KDV hariç'),
    ).toBeInTheDocument();
    expect(screen.getByRole('banner')).toHaveTextContent('Hedefler');
    expect(screen.getByRole('img', { name: 'Hedef ve gerçekleşen, aylık' })).toBeInTheDocument();
    expect(screen.getByText('Tablo olarak göster')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Değişiklik geçmişi — 2026' })).toBeInTheDocument();
    expect(screen.getByRole('note')).toHaveTextContent('Hedef beslemesi.');
    expect(screen.getByRole('button', { name: 'Hedefleri düzenle' })).toBeEnabled();
  });

  it('AC14_year_chip_offers_three_years_and_loads_the_chosen_one', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsUrl(2027)]: () => json(200, TARGETS_2027),
    });
    const user = userEvent.setup();
    renderApp('/hedefler', { signedIn: true });
    await screen.findByRole('table', { name: TABLE });

    const chip = screen.getByRole('button', { name: /Yıl: 2026/ });
    await user.click(chip);
    const options = within(screen.getByRole('listbox', { name: 'Yıl' })).getAllByRole('option');
    expect(options.map((option) => option.textContent?.replace('✓', '').trim())).toEqual(['2025', '2026', '2027']);
    await user.keyboard('{ArrowDown}{Enter}');

    expect(await screen.findByRole('heading', { level: 1, name: 'Hedefler — 2027' })).toBeInTheDocument();
    expect(fetchMock.mock.calls.map((call) => String(call[0])).filter((url) => url.startsWith('/api/targets'))).toEqual(
      ['/api/targets?year=current', '/api/targets?year=2027'],
    );
  });

  it('AC15_loading_skeleton_announced_edit_disabled', async () => {
    const pending = deferred<Response>();
    mockFetch({ 'GET /api/me': () => json(200, OWNER_ME), [TARGETS_CURRENT_URL]: () => pending.promise });
    renderApp('/hedefler', { signedIn: true });

    expect(await screen.findByRole('status')).toHaveTextContent('Hedefler yükleniyor');
    expect(screen.getByRole('button', { name: 'Hedefleri düzenle' })).toBeDisabled();
    pending.resolve(json(200, TARGETS_2026));
    expect(await screen.findByRole('table', { name: TABLE })).toBeInTheDocument();
  });

  it('AC15_load_error_has_no_figures_and_retries', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: [() => problem(500, 'Server error'), () => json(200, TARGETS_2026)],
    });
    const user = userEvent.setup();
    renderApp('/hedefler', { signedIn: true });

    expect(await screen.findByRole('alert')).toHaveTextContent('Hedefler şu an yüklenemedi');
    expect(screen.queryByText(/500|Server error|₺/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Hedefleri düzenle' })).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));
    expect(await screen.findByRole('table', { name: TABLE })).toBeInTheDocument();
  });

  it('AC7_amber_banner_yeniden_yukle_reopens_with_current', async () => {
    const current = targetYear({
      targets: TARGETS_2026.months.map((m, i) => (i === 10 ? 250000 : m.target)),
      version: 9,
    });
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: [() => problem(409, 'Conflict'), () => json(200, { ...current, changedMonths: [12] })],
      [targetsUrl(2026)]: () => json(200, current),
    });
    const user = await openForm();
    await user.clear(screen.getByLabelText('Aralık'));
    await user.type(screen.getByLabelText('Aralık'), '360.000');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('2026 hedefleri bu arada değişti.');
    expect(alert).toHaveTextContent('Hiçbir şey kaydedilmedi.');
    expect(alert).toHaveTextContent('yazdıkların silinir');
    expect(alert.className).toMatch(/warn/);
    await user.click(within(alert).getByRole('button', { name: 'Yeniden yükle' }));

    await waitFor(() => expect(screen.getByLabelText('Kasım')).toHaveValue('250.000'));
    expect(screen.getByLabelText('Aralık')).toHaveValue('320.000');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();

    await user.clear(screen.getByLabelText('Aralık'));
    await user.type(screen.getByLabelText('Aralık'), '360.000');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));
    expect(await screen.findByRole('status')).toHaveTextContent('2026 hedefleri kaydedildi.');
    const second = JSON.parse(String((puts(fetchMock)[1]![1] as RequestInit).body)) as { version: number };
    expect(second.version).toBe(9);
  });

  it('AC8_saving_disabled_one_request', async () => {
    const pending = deferred<Response>();
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: () => pending.promise,
    });
    const user = await openForm();
    const save = screen.getByRole('button', { name: 'Kaydet' });

    await user.dblClick(save);

    const busy = screen.getByRole('button', { name: 'Kaydediliyor…' });
    expect(busy).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(screen.getByLabelText('Ocak')).toBeDisabled();
    expect(puts(fetchMock)).toHaveLength(1);
    pending.resolve(json(200, TARGETS_2026));
    expect(await screen.findByRole('status')).toBeInTheDocument();
    expect(puts(fetchMock)).toHaveLength(1);
  });

  it.each([
    ['500', () => problem(500, 'Internal Server Error')],
    ['network', () => Promise.reject(new TypeError('Failed to fetch'))],
  ])('AC8_network_500_keeps_values_kaydedilemedi_%s', async (_kind, failure) => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: failure,
    });
    const user = await openForm();
    await user.clear(screen.getByLabelText('Kasım'));
    await user.type(screen.getByLabelText('Kasım'), '260.000');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Kaydedilemedi.');
    expect(alert).not.toHaveTextContent(/500|Internal|fetch/);
    expect(screen.getByLabelText('Kasım')).toHaveValue('260.000');
    expect(screen.getByRole('button', { name: 'Kaydet' })).toBeEnabled();
  });

  it.each([
    ['Finance', FINANCE_ME],
    ['Viewer', VIEWER_ME],
  ])('AC12_read_only_line_and_yetki_yok_%s', async (_role, me) => {
    mockFetch({
      'GET /api/me': () => json(200, me),
      [TARGETS_CURRENT_URL]: () => json(200, { ...TARGETS_2026, canEdit: false }),
    });
    renderApp('/hedefler', { signedIn: true });

    expect(await screen.findByRole('table', { name: TABLE })).toBeInTheDocument();
    expect(screen.getByText('Hedefleri yalnız kurum sahibi değiştirir.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Hedefleri düzenle' })).not.toBeInTheDocument();
  });

  it('AC12_sales_sees_yetki_yok_and_calls_no_target_endpoint', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, SALES_ME),
      'GET /api/scorecard/karne?period=quarter': () => json(500, {}),
    });
    const user = userEvent.setup();
    renderApp('/hedefler', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Hedefler kurum sahibi, finans ve görüntüleyiciye açık\. Rolün:/)).toHaveTextContent(
      'SATIŞ',
    );
    expect(fetchMock.mock.calls.map((call) => String(call[0])).filter((url) => url.includes('/api/targets'))).toEqual(
      [],
    );
    await user.click(screen.getByRole('button', { name: "Karne'ye dön" }));
    expect(window.location.pathname).toBe('/karne');
  });

  it('AC12_api_403_shows_yetki_yok', async () => {
    mockFetch({ 'GET /api/me': () => json(200, VIEWER_ME), [TARGETS_CURRENT_URL]: () => problem(403, 'Forbidden') });
    renderApp('/hedefler', { signedIn: true });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkin yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/403|Forbidden/)).not.toBeInTheDocument();
  });
});
