import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ORG_USER_ITEMS_WITH_DEACTIVATED, ORG_USERS, orgUsers, orgUser } from '../../test/settingsFixtures';
import { UsersCard, type UsersState } from './UsersCard';

function renderCard(state: UsersState, onRetry = vi.fn()) {
  return render(<UsersCard state={state} onRetry={onRetry} onChanged={vi.fn()} onReload={vi.fn()} />);
}

describe('UsersCard', () => {
  it('CB7_email_is_no_tab_stop_and_keeps_title_and_text', () => {
    renderCard({ status: 'ready', users: orgUsers(ORG_USER_ITEMS_WITH_DEACTIVATED) });

    for (const user of ORG_USER_ITEMS_WITH_DEACTIVATED) {
      const email = screen.getByText(user.email);
      expect(email).not.toHaveAttribute('tabindex');
      expect(email).toHaveAttribute('title', user.email);
    }
  });

  it('AC1_rows_email_under_name_siz_pasif_actions_count_no_yakinda', () => {
    renderCard({ status: 'ready', users: orgUsers(ORG_USER_ITEMS_WITH_DEACTIVATED) });

    expect(screen.getByRole('heading', { level: 2, name: 'Kullanıcılar' })).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('7 kullanıcı · 2 etkin kurum sahibi · 1 pasif');
    expect(screen.getByRole('button', { name: '+ Kullanıcı ekle' })).toBeEnabled();

    const table = screen.getByRole('table', { name: 'Kurumun kullanıcıları' });
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual(['Kullanıcı', 'Rol', 'İşlemler']);
    const rows = within(table).getAllByRole('row').slice(1);
    // The API's order is kept as sent; the e-mail sits under the name, in the same cell.
    expect(
      rows.map((row) => {
        const [name, role] = within(row).getAllByRole('cell');
        return [
          name!.querySelector('.usr-name')!.textContent,
          name!.querySelector('.usr-email')!.textContent,
          role!.textContent,
        ];
      }),
    ).toEqual([
      ['Selim Boreassiz', 'selim@boreas.example', 'KURUM SAHİBİ'],
      ['Derya Yıldız', 'derya@boreas.example', 'KURUM SAHİBİ'],
      ['Mert Aydın', 'mert@boreas.example', 'SATIŞ'],
      ['Burak Çelik', 'burak@boreas.example', 'SATIŞ'],
      ['Ceren Aksoy', 'ceren@boreas.example', 'FİNANS'],
      ['Ayşe Kara', 'ayse@boreas.example', 'GÖRÜNTÜLEYİCİ'],
      ['Cem Eski', 'cem@boreas.example', 'GÖRÜNTÜLEYİCİPASİF'],
    ]);

    // "siz" only on the caller's own row; PASİF and the muted class only on the deactivated one.
    expect(screen.getAllByText('siz')).toHaveLength(1);
    expect(within(rows[0]!).getByText('siz')).toBeInTheDocument();
    expect(screen.getAllByText('PASİF')).toHaveLength(1);
    expect(rows[6]).toHaveClass('usr-row-off');
    expect(rows.filter((row) => row.classList.contains('usr-row-off'))).toHaveLength(1);

    // An actions button on every row (the caller's own included), named after the user; no "Yakında" note.
    for (const user of ORG_USER_ITEMS_WITH_DEACTIVATED) {
      expect(screen.getByRole('button', { name: `${user.fullName} için işlemler` })).toHaveAttribute(
        'aria-haspopup',
        'menu',
      );
    }
    expect(screen.queryByText('YAKINDA')).not.toBeInTheDocument();
    expect(screen.queryByText(/Yakında|sonraki sürümde|salt okunur/i)).not.toBeInTheDocument();
  });

  it('AC1_count_line_comes_from_the_api_not_from_the_rows', () => {
    renderCard({
      status: 'ready',
      users: { ...orgUsers([orgUser({ isCurrentUser: true })]), count: 41, ownerCount: 3, deactivatedCount: 0 },
    });
    expect(screen.getByRole('status')).toHaveTextContent('41 kullanıcı · 3 etkin kurum sahibi');
    expect(screen.getByRole('status')).not.toHaveTextContent('pasif');
  });

  it('AC11_loading_is_a_busy_skeleton_with_the_heading', () => {
    const { container } = renderCard({ status: 'loading' });
    expect(screen.getByRole('heading', { name: 'Kullanıcılar' })).toBeInTheDocument();
    expect(container.querySelector('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('AC11_error_stays_in_the_card_with_its_own_retry', async () => {
    const onRetry = vi.fn();
    const user = userEvent.setup();
    renderCard({ status: 'error' }, onRetry);

    const alert = screen.getByRole('alert');
    expect(alert).toHaveTextContent('Kullanıcılar yüklenemedi');
    expect(alert).toHaveTextContent('Kurum bilgileri etkilenmedi. Biraz sonra yeniden dene.');
    expect(screen.queryByText(/40\d|50\d|Error/)).not.toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));
    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it('AC15_loading_skeleton_add_disabled', () => {
    const { container } = renderCard({ status: 'loading' });
    expect(screen.getByRole('button', { name: '+ Kullanıcı ekle' })).toBeDisabled();
    expect(container.querySelectorAll('[aria-busy="true"] .sk')).toHaveLength(6);
  });

  it('AC15_error_retry_add_disabled_form_usable', () => {
    renderCard({ status: 'error' });
    expect(screen.getByRole('button', { name: '+ Kullanıcı ekle' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Yeniden dene' })).toBeEnabled();
  });

  it('AC1_ready_list_uses_the_fixture_without_a_banner_or_dialog', () => {
    renderCard({ status: 'ready', users: ORG_USERS });
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.queryByText('Değişiklik olay kaydına yazıldı.')).not.toBeInTheDocument();
  });
});
