import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { DEACTIVATED_USER, orgUser } from '../../../test/settingsFixtures';
import { UserActionsMenu } from './UserActionsMenu';

describe('UserActionsMenu', () => {
  it('AC15_arrows_enter_esc_items_by_status', async () => {
    const user = userEvent.setup();
    const onSelect = vi.fn();
    render(
      <UserActionsMenu
        user={orgUser({ id: 'u-ceren', fullName: 'Ceren Aksoy', role: 'Finance' })}
        onSelect={onSelect}
      />,
    );

    const button = screen.getByRole('button', { name: 'Ceren Aksoy için işlemler' });
    expect(button).toHaveAttribute('aria-haspopup', 'menu');
    expect(button).toHaveAttribute('aria-expanded', 'false');

    // An active user other than the caller: three items (spec 0019); the first one takes focus.
    await user.click(button);
    expect(button).toHaveAttribute('aria-expanded', 'true');
    expect(screen.getAllByRole('menuitem').map((item) => item.textContent)).toEqual([
      'Rolü değiştir',
      'Şifreyi sıfırla',
      'Pasife al',
    ]);
    expect(screen.getByRole('menuitem', { name: 'Rolü değiştir' })).toHaveFocus();

    // Arrow keys move (and wrap); Esc closes and focus returns to the button.
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('menuitem', { name: 'Şifreyi sıfırla' })).toHaveFocus();
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('menuitem', { name: 'Pasife al' })).toHaveFocus();
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('menuitem', { name: 'Rolü değiştir' })).toHaveFocus();
    await user.keyboard('{ArrowUp}');
    expect(screen.getByRole('menuitem', { name: 'Pasife al' })).toHaveFocus();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('menu')).not.toBeInTheDocument();
    expect(button).toHaveFocus();
    expect(onSelect).not.toHaveBeenCalled();

    // The arrow key opens it too; Enter chooses, closes the menu and leaves focus on the button.
    await user.keyboard('{ArrowDown}');
    expect(screen.getByRole('menuitem', { name: 'Rolü değiştir' })).toHaveFocus();
    await user.keyboard('{Enter}');
    expect(onSelect).toHaveBeenCalledWith('role');
    expect(screen.queryByRole('menu')).not.toBeInTheDocument();
    expect(button).toHaveFocus();
  });

  it('AC15_deactivated_user_offers_only_yeniden_etkinlestir', async () => {
    const user = userEvent.setup();
    const onSelect = vi.fn();
    render(<UserActionsMenu user={DEACTIVATED_USER} onSelect={onSelect} />);

    await user.click(screen.getByRole('button', { name: 'Cem Eski için işlemler' }));

    expect(screen.getAllByRole('menuitem').map((item) => item.textContent)).toEqual(['Yeniden etkinleştir']);
    await user.click(screen.getByRole('menuitem', { name: 'Yeniden etkinleştir' }));
    expect(onSelect).toHaveBeenCalledWith('reactivate');
  });

  it('AC2_active_row_three_items_in_order', async () => {
    const user = userEvent.setup();
    const onSelect = vi.fn();
    render(
      <UserActionsMenu user={orgUser({ id: 'u-mert', fullName: 'Mert Aydın', role: 'Sales' })} onSelect={onSelect} />,
    );

    await user.click(screen.getByRole('button', { name: 'Mert Aydın için işlemler' }));

    expect(screen.getAllByRole('menuitem').map((item) => item.textContent)).toEqual([
      'Rolü değiştir',
      'Şifreyi sıfırla',
      'Pasife al',
    ]);
    await user.click(screen.getByRole('menuitem', { name: 'Şifreyi sıfırla' }));
    expect(onSelect).toHaveBeenCalledWith('reset');
  });

  it('AC5_no_item_on_self_or_deactivated_row', async () => {
    const user = userEvent.setup();
    const { rerender } = render(
      <UserActionsMenu user={orgUser({ fullName: 'Selim Boreas', isCurrentUser: true })} onSelect={vi.fn()} />,
    );

    await user.click(screen.getByRole('button', { name: 'Selim Boreas için işlemler' }));
    expect(screen.getAllByRole('menuitem').map((item) => item.textContent)).toEqual(['Rolü değiştir', 'Pasife al']);

    rerender(<UserActionsMenu user={DEACTIVATED_USER} onSelect={vi.fn()} />);
    await user.click(screen.getByRole('button', { name: 'Cem Eski için işlemler' }));
    expect(screen.queryByRole('menuitem', { name: 'Şifreyi sıfırla' })).not.toBeInTheDocument();
  });
});
