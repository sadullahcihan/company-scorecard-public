import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { FormBanner } from './FormBanner';

describe('FormBanner', () => {
  it('the_saved_banner_is_a_polite_status', () => {
    render(
      <FormBanner variant="ok" title="Kurum bilgileri kaydedildi.">
        Kurum adı menüde güncellendi; değişiklik olay kaydına yazıldı.
      </FormBanner>,
    );
    const banner = screen.getByRole('status');
    expect(banner).toHaveClass('alert', 'ok');
    expect(banner).toHaveTextContent(
      'Kurum bilgileri kaydedildi. Kurum adı menüde güncellendi; değişiklik olay kaydına yazıldı.',
    );
  });

  it('the_conflict_banner_is_an_alert_with_its_action', () => {
    render(
      <FormBanner
        variant="warn"
        title="Kurum bilgileri bu arada değişti."
        actions={<button type="button">Güncel değerleri yükle</button>}
      >
        Hiçbir şey kaydedilmedi; yazdıkların burada duruyor.
      </FormBanner>,
    );
    const banner = screen.getByRole('alert');
    expect(banner).toHaveClass('alert', 'warn');
    expect(banner).toContainElement(screen.getByRole('button', { name: 'Güncel değerleri yükle' }));
  });

  it('the_error_banner_is_an_alert_without_actions', () => {
    const { container } = render(
      <FormBanner variant="err" title="Kaydedilemedi.">
        Yazdıkların burada duruyor; yeniden dene.
      </FormBanner>,
    );
    expect(screen.getByRole('alert')).toHaveClass('alert', 'err');
    expect(container.querySelector('.row')).toBeNull();
  });
});
