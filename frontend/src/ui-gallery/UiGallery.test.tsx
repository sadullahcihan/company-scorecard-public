import { act, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { mockFetch, renderApp } from '../test/helpers';

// The 18 tabs of the approved mockup (spec 0007, User experience → States) plus "Düğmeler" (spec 0014).
const STATES: Array<[hash: string, component: string, state: string]> = [
  ['tablo/dolu', 'Tablo', 'Dolu'],
  ['tablo/yukleniyor', 'Tablo', 'Yükleniyor'],
  ['tablo/bos', 'Tablo', 'Boş'],
  ['durum-etiketi/tumu', 'Durum etiketi', 'Tümü'],
  ['filtre-cubugu/varsayilan', 'Filtre çubuğu', 'Varsayılan'],
  ['filtre-cubugu/acik-secim', 'Filtre çubuğu', 'Açık seçim'],
  ['kahraman-kart/dolu', 'Kahraman kart', 'Dolu'],
  ['kahraman-kart/yukleniyor', 'Kahraman kart', 'Yükleniyor'],
  ['kahraman-kart/bos', 'Kahraman kart', 'Boş'],
  ['bar-grafik/dolu', 'Bar grafik', 'Dolu'],
  ['bar-grafik/bos', 'Bar grafik', 'Boş'],
  ['not-kartlari/not', 'Not kartları', 'Not ve olumlu açıklama'],
  ['durum-ekranlari/hata', 'Durum ekranları', 'Hata'],
  ['durum-ekranlari/yetki-yok', 'Durum ekranları', 'Yetki yok'],
  ['durum-ekranlari/bos', 'Durum ekranları', 'Boş'],
  ['diyalog/form', 'Diyalog', 'Form'],
  ['diyalog/onay', 'Diyalog', 'Onay'],
  ['bicimleyiciler/tutar-ve-tarih', 'Biçimleyiciler', 'Tutar ve tarih'],
  ['dugmeler/durumlar', 'Düğmeler', 'Durumlar'],
];

/** One thing each state must show, so a state that renders the wrong content fails. */
function assertStateContent(hash: string) {
  const main = screen.getByRole('main');
  const q = within(main);
  switch (hash) {
    case 'tablo/dolu':
      expect(q.getByRole('row', { selected: true })).toHaveTextContent('Depo Otomasyon Sistemi');
      expect(q.getByText('₺1.420.000')).toBeInTheDocument();
      break;
    case 'tablo/yukleniyor':
      expect(q.getByRole('table')).toHaveAttribute('aria-busy', 'true');
      break;
    case 'tablo/bos':
      expect(q.getByRole('heading', { name: 'Kayıt yok' })).toBeInTheDocument();
      break;
    case 'durum-etiketi/tumu':
      expect(main.querySelectorAll('.pill')).toHaveLength(12);
      expect(q.getByText('süresi geçti')).toHaveClass('info-tag');
      break;
    case 'filtre-cubugu/varsayilan':
      expect(q.queryByRole('listbox')).not.toBeInTheDocument();
      expect(q.getByRole('button', { name: '+ Yeni Teklif' })).toBeInTheDocument();
      break;
    case 'filtre-cubugu/acik-secim':
      expect(q.getByRole('listbox', { name: 'Durum' })).toBeInTheDocument();
      break;
    case 'kahraman-kart/dolu':
      expect(q.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '69');
      expect(q.getByText('₺94K')).toHaveClass('red');
      break;
    case 'kahraman-kart/yukleniyor':
      expect(main.querySelectorAll('.hero[aria-busy="true"]')).toHaveLength(4);
      break;
    case 'kahraman-kart/bos':
      expect(q.getAllByText('henüz veri yok')).toHaveLength(4);
      break;
    case 'bar-grafik/dolu':
      expect(q.getByRole('img', { name: 'Hedef ve gerçekleşen, aylık' })).toBeInTheDocument();
      break;
    case 'bar-grafik/bos':
      expect(q.getByRole('heading', { name: 'Bu dönem için veri yok' })).toBeInTheDocument();
      break;
    case 'not-kartlari/not':
      expect(q.getAllByRole('note')).toHaveLength(2);
      break;
    case 'durum-ekranlari/hata':
      expect(q.getByRole('alert')).toHaveTextContent('Veriler şu an yüklenemedi');
      break;
    case 'durum-ekranlari/yetki-yok':
      expect(q.getByText('GÖRÜNTÜLEYİCİ')).toBeInTheDocument();
      break;
    case 'durum-ekranlari/bos':
      expect(q.getByRole('heading', { name: 'Henüz kayıt yok' })).toBeInTheDocument();
      break;
    case 'diyalog/form':
      expect(q.getByRole('dialog', { name: 'Yeni kayıt' })).toBeInTheDocument();
      expect(q.getByLabelText('Tutar (₺, KDV hariç)')).toHaveAccessibleDescription('Tutar sıfırdan büyük olmalı.');
      break;
    case 'diyalog/onay':
      expect(q.getByRole('alertdialog', { name: 'Teklif kaybedildi olarak kapatılsın mı?' })).toBeInTheDocument();
      break;
    case 'bicimleyiciler/tutar-ve-tarih':
      expect(q.getByRole('row', { name: /2140000 kısa ₺2,14M/ })).toBeInTheDocument();
      expect(q.getByRole('row', { name: /999600 kısa ₺1,00M/ })).toBeInTheDocument();
      expect(q.getByRole('row', { name: /2026-11-28T22:30:00Z .* 29\.11\.2026 01:30/ })).toBeInTheDocument();
      break;
    case 'dugmeler/durumlar':
      expect(q.getByRole('button', { name: 'Kaydet' })).toBeEnabled();
      expect(q.getByRole('button', { name: 'Kaydediliyor' })).toBeDisabled();
      expect(q.getByRole('button', { name: 'Vazgeç' })).toBeEnabled();
      expect(q.getByRole('button', { name: 'Sil' })).toBeDisabled();
      break;
    default:
      throw new Error(`no assertion for ${hash}`);
  }
}

describe('/_ui gallery', () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it('AC9_gallery_renders_in_development_without_sign_in', async () => {
    const fetchMock = mockFetch({});
    renderApp('/_ui');

    expect(await screen.findByRole('heading', { level: 1, name: 'Tablo' })).toBeInTheDocument();
    expect(document.querySelector('[data-ui-gallery]')).not.toBeNull();
    expect(screen.getByRole('navigation', { name: 'UI kiti bileşenleri' })).toHaveTextContent('UI KİTİ');
    expect(screen.getByText('Örnek veri')).toBeInTheDocument();
    expect(window.location.pathname).toBe('/_ui');
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('AC9_gallery_route_is_not_matched_outside_development', async () => {
    vi.stubEnv('DEV', false);
    renderApp('/_ui');

    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument();
    expect(window.location.pathname).toBe('/giris');
    expect(document.querySelector('[data-ui-gallery]')).toBeNull();
  });

  it('AC9_every_mockup_state_is_reachable', async () => {
    const user = userEvent.setup();
    renderApp('/_ui');
    await screen.findByRole('heading', { level: 1, name: 'Tablo' });

    expect(STATES).toHaveLength(19);
    const components = screen.getByRole('navigation', { name: 'UI kiti bileşenleri' });
    for (const [hash, component, state] of STATES) {
      await user.click(within(components).getByRole('link', { name: component }));
      const strip = screen.getByRole('navigation', { name: 'Durumlar' });
      await user.click(within(strip).getByRole('link', { name: state }));

      expect(window.location.hash).toBe(`#${hash}`);
      expect(screen.getByRole('heading', { level: 1, name: component })).toBeInTheDocument();
      expect(within(components).getByRole('link', { name: component })).toHaveAttribute('aria-current', 'page');
      expect(within(strip).getByRole('link', { name: state })).toHaveAttribute('aria-current', 'true');
      assertStateContent(hash);
    }

    // A state is also reachable straight from its address (the VERIFY screenshot URLs).
    act(() => {
      window.location.hash = '#diyalog/onay';
      window.dispatchEvent(new HashChangeEvent('hashchange'));
    });
    expect(screen.getByRole('heading', { level: 1, name: 'Diyalog' })).toBeInTheDocument();
    assertStateContent('diyalog/onay');
  }, 20_000); // 19 user-event navigations: the 5 s default flakes when the full suite loads the machine (verify 0007 R1 V-2)

  it('CB2_gallery_shows_ghost_enabled_and_disabled_side_by_side', async () => {
    renderApp('/_ui#dugmeler/durumlar');
    const main = within(await screen.findByRole('main'));

    const ghost = main.getByRole('button', { name: 'Vazgeç' });
    const disabledGhost = main.getByRole('button', { name: 'Sil' });
    expect(ghost).toHaveClass('btn-ghost');
    expect(ghost).toBeEnabled();
    expect(disabledGhost).toHaveClass('btn-ghost');
    expect(disabledGhost).toBeDisabled();
    expect(ghost.parentElement).toBe(disabledGhost.parentElement);

    const busy = main.getByRole('button', { name: 'Kaydediliyor' });
    expect(busy).toHaveAttribute('aria-busy', 'true');
    expect(busy).not.toHaveClass('btn-ghost');
  });

  it('CB4_gallery_shows_disabled_not_busy_primary_and_danger_beside_the_busy_ones', async () => {
    renderApp('/_ui#dugmeler/durumlar');
    const main = within(await screen.findByRole('main'));

    const disabledPrimary = main.getByRole('button', { name: 'Planı kaydet' });
    expect(disabledPrimary).toBeDisabled();
    expect(disabledPrimary).not.toHaveAttribute('aria-busy');
    const disabledDanger = main.getByRole('button', { name: 'Pasife al (kullanılamaz)' });
    expect(disabledDanger).toBeDisabled();
    expect(disabledDanger).toHaveClass('btn-danger');
    expect(disabledDanger).not.toHaveAttribute('aria-busy');
    expect(main.getByRole('button', { name: 'Pasife alınıyor' })).toHaveAttribute('aria-busy', 'true');
    expect(main.getByRole('button', { name: 'Pasife al' })).toBeEnabled();
  });
});
