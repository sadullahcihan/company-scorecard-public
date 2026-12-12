import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { OWNER_ME, json, mockFetch, renderApp } from '../../test/helpers';
import { TARGETS_2026, TARGETS_2026_SAVED, TARGETS_CURRENT_URL, targetsSaveUrl } from '../../test/targetsFixtures';

async function openForm() {
  const user = userEvent.setup();
  renderApp('/hedefler', { signedIn: true });
  await screen.findByRole('table', { name: '2026 aylık hedef ve tahsil edilen' });
  await user.click(screen.getByRole('button', { name: 'Hedefleri düzenle' }));
  return user;
}

const puts = (fetchMock: ReturnType<typeof mockFetch>) =>
  fetchMock.mock.calls.filter((call) => (call[1] as RequestInit | undefined)?.method === 'PUT');

describe('TargetEditForm (spec 0016)', () => {
  it('AC4_banner_names_months_vazgec_sends_nothing', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: () => json(200, TARGETS_2026_SAVED),
    });
    const user = await openForm();

    // Vazgeç leaves without a request.
    await user.clear(screen.getByLabelText('Kasım'));
    await user.type(screen.getByLabelText('Kasım'), '1');
    await user.click(screen.getByRole('button', { name: 'Vazgeç' }));
    expect(screen.getByRole('table', { name: '2026 aylık hedef ve tahsil edilen' })).toBeInTheDocument();
    expect(puts(fetchMock)).toHaveLength(0);

    await user.click(screen.getByRole('button', { name: 'Hedefleri düzenle' }));
    expect(screen.getByLabelText('Kasım')).toHaveValue('280.000');
    expect(screen.getByLabelText('Kasım')).toHaveAttribute('inputmode', 'numeric');
    await user.clear(screen.getByLabelText('Kasım'));
    await user.type(screen.getByLabelText('Kasım'), '260.000');
    await user.clear(screen.getByLabelText('Aralık'));
    await user.type(screen.getByLabelText('Aralık'), '360000');
    expect(screen.getAllByText('değişti')).toHaveLength(2);
    expect(screen.getByText(/Girilen toplam/)).toHaveTextContent('Girilen toplam: ₺2.690.000 · kaydedilmedi');

    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const status = await screen.findByRole('status');
    expect(status).toHaveTextContent(
      '2026 hedefleri kaydedildi. 2 ay değişti: Kasım, Aralık. Değişiklik olay kaydına yazıldı.',
    );
    expect(puts(fetchMock)).toHaveLength(1);
    const body = JSON.parse(String((puts(fetchMock)[0]![1] as RequestInit).body)) as {
      version: number;
      months: { month: number; amount: number | null }[];
    };
    expect(body.version).toBe(7);
    expect(body.months).toHaveLength(12);
    expect(body.months[10]).toEqual({ month: 11, amount: 260000 });
    expect(body.months[11]).toEqual({ month: 12, amount: 360000 });
    expect(body.months[0]).toEqual({ month: 1, amount: 180000 });
    // The read view shows the server's figures.
    expect(screen.getByRole('row', { name: /^Yıl toplamı/ })).toHaveTextContent('₺2.690.000');
  });

  it('AC4_nothing_changed_says_degisiklik_yok', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: () => json(200, { ...TARGETS_2026, changedMonths: [] }),
    });
    const user = await openForm();

    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByRole('status')).toHaveTextContent('Değişiklik yok.');
  });

  it('AC4_empty_field_sends_null_and_zero_sends_zero', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: () => json(200, TARGETS_2026),
    });
    const user = await openForm();

    await user.clear(screen.getByLabelText('Ağustos'));
    await user.clear(screen.getByLabelText('Eylül'));
    await user.type(screen.getByLabelText('Eylül'), ' 0 ');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    await waitFor(() => expect(puts(fetchMock)).toHaveLength(1));
    const body = JSON.parse(String((puts(fetchMock)[0]![1] as RequestInit).body)) as {
      months: { month: number; amount: number | null }[];
    };
    expect(body.months[7]).toEqual({ month: 8, amount: null });
    expect(body.months[8]).toEqual({ month: 9, amount: 0 });
  });

  it('AC5_errors_focus_first_total_dash', async () => {
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
    });
    const user = await openForm();

    await user.clear(screen.getByLabelText('Mart'));
    await user.type(screen.getByLabelText('Mart'), '200.000,50');
    await user.clear(screen.getByLabelText('Nisan'));
    await user.type(screen.getByLabelText('Nisan'), '-50.000');
    await user.clear(screen.getByLabelText('Mayıs'));
    await user.type(screen.getByLabelText('Mayıs'), '1.000.000.000');
    await user.clear(screen.getByLabelText('Haziran'));
    await user.type(screen.getByLabelText('Haziran'), '12a');
    expect(screen.getByText(/Girilen toplam/)).toHaveTextContent('Girilen toplam: — · kaydedilmedi');

    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(screen.getByRole('alert')).toHaveTextContent('4 ayda hata var. Hiçbir şey kaydedilmedi.');
    expect(screen.getByLabelText('Mart')).toHaveFocus();
    expect(screen.getByLabelText('Mart')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText('Mart')).toHaveAccessibleDescription('Kuruş girilmez; tam lira yaz.');
    expect(screen.getByLabelText('Nisan')).toHaveAccessibleDescription('Tutar 0 veya daha büyük olmalı.');
    expect(screen.getByLabelText('Mayıs')).toHaveAccessibleDescription('Tutar en çok 999.999.999 olabilir.');
    expect(screen.getByLabelText('Haziran')).toHaveAccessibleDescription('Geçerli bir tutar yaz.');
    expect(screen.getByLabelText('Ocak')).not.toHaveAttribute('aria-invalid');
    expect(puts(fetchMock)).toHaveLength(0);
  });

  it('AC5_server_400_names_the_month', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      [TARGETS_CURRENT_URL]: () => json(200, TARGETS_2026),
      [targetsSaveUrl(2026)]: () =>
        json(400, {
          status: 400,
          errors: [{ property: 'Months[4].Amount', errors: ['Tutar en çok 999.999.999 olabilir.'] }],
        }),
    });
    const user = await openForm();

    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('1 ayda hata var. Hiçbir şey kaydedilmedi.');
    expect(screen.getByLabelText('Mayıs')).toHaveAccessibleDescription('Tutar en çok 999.999.999 olabilir.');
    expect(screen.getByLabelText('Mayıs')).toHaveFocus();
  });
});
