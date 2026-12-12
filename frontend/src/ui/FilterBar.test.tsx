import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { FilterBar } from './FilterBar';
import { FilterChip } from './FilterChip';

const STATUS_OPTIONS = [
  { value: 'open', label: 'Açık' },
  { value: 'closed', label: 'Kapanan' },
  { value: 'all', label: 'Tümü' },
];

function renderBar(onChange = vi.fn(), onSearch = vi.fn(), onAction = vi.fn()) {
  render(
    <FilterBar
      search={{ label: 'Ara', value: '', onChange: onSearch }}
      action={{ label: '+ Yeni Teklif', onClick: onAction }}
    >
      <FilterChip label="Durum" options={STATUS_OPTIONS} defaultValue="open" onChange={onChange} />
      <FilterChip
        label="Sorumlu"
        options={[
          { value: 'all', label: 'Tümü' },
          { value: 'me', label: 'Ben' },
        ]}
        defaultValue="all"
      />
    </FilterBar>,
  );
  return { onChange, onSearch, onAction };
}

const chip = (name: RegExp) => screen.getByRole('button', { name });
const activeOption = () => {
  const listbox = screen.getByRole('listbox');
  const id = listbox.getAttribute('aria-activedescendant');
  return id === null ? null : document.getElementById(id);
};

describe('FilterBar and FilterChip', () => {
  it('AC3_chip_opens_list_and_arrow_keys_move', async () => {
    const user = userEvent.setup();
    renderBar();
    const status = chip(/^Durum: Açık/);
    expect(status).toHaveAttribute('aria-haspopup', 'listbox');
    expect(status).toHaveAttribute('aria-expanded', 'false');
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();

    await user.click(status);
    expect(status).toHaveAttribute('aria-expanded', 'true');
    const listbox = screen.getByRole('listbox', { name: 'Durum' });
    expect(listbox).toHaveFocus();
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual(['✓ Açık', 'Kapanan', 'Tümü']);
    expect(screen.getByRole('option', { name: /Açık/ })).toHaveAttribute('aria-selected', 'true');
    expect(activeOption()).toHaveTextContent('Açık');

    await user.keyboard('{ArrowDown}');
    expect(activeOption()).toHaveTextContent('Kapanan');
    await user.keyboard('{ArrowDown}{ArrowDown}');
    expect(activeOption()).toHaveTextContent('Tümü'); // stops at the last option
    await user.keyboard('{ArrowUp}');
    expect(activeOption()).toHaveTextContent('Kapanan');
  });

  it('AC3_enter_selects_closes_and_shows_value_on_chip', async () => {
    const user = userEvent.setup();
    const { onChange } = renderBar();

    chip(/^Durum: Açık/).focus();
    await user.keyboard('{Enter}');
    expect(screen.getByRole('listbox')).toHaveFocus();
    await user.keyboard('{ArrowDown}{Enter}');

    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    const status = chip(/^Durum: Kapanan/);
    expect(status).toHaveAttribute('aria-expanded', 'false');
    expect(status).toHaveFocus();
    expect(onChange).toHaveBeenCalledWith('closed');

    await user.click(status);
    expect(screen.getByRole('option', { name: /Kapanan/ })).toHaveAttribute('aria-selected', 'true');
  });

  it('AC3_escape_closes_without_change_and_returns_focus', async () => {
    const user = userEvent.setup();
    const { onChange } = renderBar();

    await user.click(chip(/^Durum: Açık/));
    await user.keyboard('{ArrowDown}{ArrowDown}{Escape}');

    expect(screen.queryByRole('listbox')).not.toBeInTheDocument();
    expect(chip(/^Durum: Açık/)).toHaveFocus();
    expect(onChange).not.toHaveBeenCalled();
  });

  it('AC3_search_and_primary_action_are_labelled', async () => {
    const user = userEvent.setup();
    const { onSearch, onAction } = renderBar();

    const search = screen.getByRole('searchbox', { name: 'Ara' });
    await user.type(search, 'V');
    expect(onSearch).toHaveBeenCalledWith('V');
    await user.click(screen.getByRole('button', { name: '+ Yeni Teklif' }));
    expect(onAction).toHaveBeenCalledOnce();
    expect(chip(/^Sorumlu: Tümü/)).toBeInTheDocument();
  });
});
