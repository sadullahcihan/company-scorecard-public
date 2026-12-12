import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { EmptyPanel } from './EmptyPanel';
import { ErrorPanel } from './ErrorPanel';
import { NoPermissionPanel } from './NoPermissionPanel';

describe('state panels', () => {
  it('AC6_error_panel_is_an_alert_with_retry', async () => {
    const onRetry = vi.fn();
    const user = userEvent.setup();
    render(<ErrorPanel onRetry={onRetry} />);

    const alert = screen.getByRole('alert');
    expect(alert).toHaveTextContent('Veriler şu an yüklenemedi');
    expect(alert).toHaveTextContent('Biraz sonra yeniden dene.');
    expect(screen.getByRole('heading', { name: 'Veriler şu an yüklenemedi' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));
    expect(onRetry).toHaveBeenCalledOnce();
  });

  it('AC6_no_permission_panel_shows_role', async () => {
    const onBack = vi.fn();
    const user = userEvent.setup();
    render(<NoPermissionPanel role="Viewer" action={{ label: "Karne'ye dön", onClick: onBack }} />);

    expect(screen.getByRole('heading', { name: 'Bu sayfayı görüntüleme yetkin yok' })).toBeInTheDocument();
    expect(screen.getByText(/Rolün:/)).toHaveTextContent('Rolün: GÖRÜNTÜLEYİCİ');
    expect(screen.getByText('GÖRÜNTÜLEYİCİ')).toHaveClass('pill', 'p-slate');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: "Karne'ye dön" }));
    expect(onBack).toHaveBeenCalledOnce();
  });

  it('AC6_empty_panel_shows_message_and_action', async () => {
    const onAdd = vi.fn();
    const user = userEvent.setup();
    render(
      <EmptyPanel title="Henüz kayıt yok" action={{ label: '+ Yeni kayıt', onClick: onAdd }}>
        İlk kaydını ekle.
      </EmptyPanel>,
    );

    expect(screen.getByRole('heading', { name: 'Henüz kayıt yok' })).toBeInTheDocument();
    expect(screen.getByText('İlk kaydını ekle.')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: '+ Yeni kayıt' }));
    expect(onAdd).toHaveBeenCalledOnce();
  });

  it('CB3_wide_empty_panel_has_no_icon_and_a_ghost_action', async () => {
    const onClear = vi.fn();
    const user = userEvent.setup();
    render(
      <EmptyPanel
        title="Bu filtreyle teklif bulunamadı"
        icon={null}
        wide
        secondaryAction
        action={{ label: 'Filtreleri temizle', onClick: onClear }}
      >
        Filtreleri değiştir ya da temizle.
      </EmptyPanel>,
    );

    const card = screen.getByRole('heading', { name: 'Bu filtreyle teklif bulunamadı' }).closest('.state');
    expect(card).toHaveClass('card', 'state', 'state-wide');
    expect(card?.querySelector('.ico')).toBeNull();
    const button = screen.getByRole('button', { name: 'Filtreleri temizle' });
    expect(button).toHaveClass('btn-ghost');
    await user.click(button);
    expect(onClear).toHaveBeenCalledOnce();
  });

  it('CB4_wide_empty_panel_keeps_a_primary_action', () => {
    render(
      <EmptyPanel title="Henüz teklif yok" icon={null} wide action={{ label: '+ Yeni Teklif', onClick: vi.fn() }}>
        İlk teklifini aç.
      </EmptyPanel>,
    );

    expect(screen.getByRole('button', { name: '+ Yeni Teklif' })).not.toHaveClass('btn-ghost');
  });

  it('PB2_state_cards_keep_icon_and_centred_layout_by_default', () => {
    render(
      <>
        <ErrorPanel onRetry={vi.fn()} />
        <NoPermissionPanel role="Viewer" action={{ label: "Karne'ye dön", onClick: vi.fn() }} />
        <EmptyPanel title="Henüz kayıt yok">İlk kaydını ekle.</EmptyPanel>
      </>,
    );

    const cards = document.querySelectorAll('.state');
    expect(cards).toHaveLength(3);
    for (const card of cards) {
      expect(card).not.toHaveClass('state-wide');
      expect(card.querySelector('.ico')).not.toBeNull();
    }
    const css = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8');
    expect(css).toMatch(/\.state\s*\{[^}]*margin:\s*60px auto 0;[^}]*max-width:\s*520px;/);
    expect(css).toMatch(/\.state\.state-wide\s*\{[^}]*max-width:\s*none;/);
  });
});
