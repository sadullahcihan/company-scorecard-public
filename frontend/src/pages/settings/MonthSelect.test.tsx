import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { MonthSelect } from './MonthSelect';

function setup(value = 1, onChange = vi.fn(), disabled = false) {
  render(
    <>
      <span id="fy-label">Mali yıl başlangıcı</span>
      <MonthSelect labelId="fy-label" value={value} onChange={onChange} disabled={disabled} />
    </>,
  );
  return { onChange, user: userEvent.setup() };
}

const trigger = () => screen.getByRole('button', { name: /Mali yıl başlangıcı/ });

describe('MonthSelect', () => {
  it('shows_the_current_month_and_is_named_by_label_and_value', () => {
    setup(4);
    expect(trigger()).toHaveAccessibleName('Mali yıl başlangıcı Nisan');
    expect(trigger()).toHaveAttribute('aria-haspopup', 'listbox');
    expect(trigger()).toHaveAttribute('aria-expanded', 'false');
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
  });

  it('AC3_arrows_enter_esc', async () => {
    const { onChange, user } = setup(1);

    // Arrow down on the button opens the twelve months, focus moves to the list, the saved month is marked.
    trigger().focus();
    await user.keyboard('{ArrowDown}');
    const list = screen.getByRole('listbox', { name: 'Mali yıl başlangıcı' });
    expect(list).toHaveFocus();
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual([
      '✓Ocak',
      'Şubat',
      'Mart',
      'Nisan',
      'Mayıs',
      'Haziran',
      'Temmuz',
      'Ağustos',
      'Eylül',
      'Ekim',
      'Kasım',
      'Aralık',
    ]);
    expect(screen.getByRole('option', { name: 'Ocak' })).toHaveAttribute('aria-selected', 'true');
    expect(trigger()).toHaveAttribute('aria-expanded', 'true');

    // Arrows move the active option, Enter chooses it, the list closes and focus returns to the button.
    await user.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}');
    expect(list).toHaveAttribute('aria-activedescendant', screen.getByRole('option', { name: 'Nisan' }).id);
    await user.keyboard('{Enter}');
    expect(onChange).toHaveBeenCalledExactlyOnceWith(4);
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    expect(trigger()).toHaveFocus();

    // Esc closes without a change.
    await user.keyboard('{ArrowDown}{ArrowDown}');
    expect(screen.getByRole('listbox')).toBeInTheDocument();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    expect(trigger()).toHaveFocus();
    expect(onChange).toHaveBeenCalledTimes(1);
  });

  it('AC3_home_end_and_choosing_the_current_month_changes_nothing', async () => {
    const { onChange, user } = setup(6);
    trigger().focus();
    await user.keyboard('{ArrowUp}');
    expect(screen.getByRole('listbox')).toHaveAttribute(
      'aria-activedescendant',
      screen.getByRole('option', { name: 'Haziran' }).id,
    );

    await user.keyboard('{End}{Enter}');
    expect(onChange).toHaveBeenLastCalledWith(12);

    await user.keyboard('{ArrowDown}{Home}');
    expect(screen.getByRole('listbox')).toHaveAttribute(
      'aria-activedescendant',
      screen.getByRole('option', { name: 'Ocak' }).id,
    );
    await user.keyboard('{Escape}');

    // Choosing the month that is already selected is not a change.
    await user.keyboard('{ArrowDown}');
    await user.keyboard('{Enter}');
    expect(onChange).toHaveBeenCalledTimes(1);
  });

  it('a_click_on_an_option_chooses_it', async () => {
    const { onChange, user } = setup(1);
    await user.click(trigger());
    await user.click(screen.getByRole('option', { name: 'Ekim' }));
    expect(onChange).toHaveBeenCalledExactlyOnceWith(10);
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
  });

  it('a_disabled_select_does_not_open', async () => {
    const { user } = setup(1, vi.fn(), true);
    expect(trigger()).toBeDisabled();
    await user.click(trigger());
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
  });

  it('L6_the_scrollable_list_is_itself_focusable_and_holds_focus', async () => {
    const { user } = setup(4);
    await user.click(trigger());

    const list = screen.getByRole('listbox');
    expect(list).toHaveAttribute('tabindex', '0'); // axe scrollable-region-focusable
    expect(list).toHaveFocus();
    expect(list).toHaveAttribute('aria-activedescendant', screen.getByRole('option', { name: /Nisan/ }).id);
  });
});
