import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { HeroCard } from './HeroCard';

function card(label: string): HTMLElement {
  const element = screen.getByText(label).closest('.hero');
  if (!(element instanceof HTMLElement)) throw new Error(`card ${label} not found`);
  return element;
}

describe('HeroCard', () => {
  it('AC4_filled_cards_render_and_alarm_is_red', () => {
    render(
      <div>
        <HeroCard
          dark
          label="Q4 hedefi → gerçekleşen"
          figure="₺1,10M"
          sub="hedef ₺1,60M · %69"
          progress={{ value: 69, label: 'Hedef gerçekleşme' }}
        />
        <HeroCard label="Açık teklif hattı" figure="₺2,14M" sub="9 açık teklif" />
        <HeroCard label="Geciken tahsilat" figure="₺94K" sub="3 satır" alarm />
      </div>,
    );

    const target = card('Q4 hedefi → gerçekleşen');
    expect(target).toHaveClass('card', 'hero', 'dark');
    expect(within(target).getByText('₺1,10M')).toHaveClass('fig', 'v');
    expect(within(target).getByText('hedef ₺1,60M · %69')).toHaveClass('subn');

    const pipeline = card('Açık teklif hattı');
    expect(pipeline).not.toHaveClass('dark');
    expect(within(pipeline).getByText('₺2,14M')).not.toHaveClass('red');
    expect(within(pipeline).queryByRole('progressbar')).not.toBeInTheDocument();

    expect(within(card('Geciken tahsilat')).getByText('₺94K')).toHaveClass('fig', 'v', 'red');
  });

  it('AC4_progress_bar_exposes_its_value', () => {
    const { rerender } = render(
      <HeroCard dark label="Hedef" figure="₺1,10M" sub="%69" progress={{ value: 69, label: 'Hedef gerçekleşme' }} />,
    );
    const bar = screen.getByRole('progressbar', { name: 'Hedef gerçekleşme %69' });
    expect(bar).toHaveAttribute('aria-valuenow', '69');
    expect(bar).toHaveAttribute('aria-valuemin', '0');
    expect(bar).toHaveAttribute('aria-valuemax', '100');
    expect(bar).toHaveAttribute('aria-valuetext', '%69');
    expect(bar.firstElementChild).toHaveStyle({ width: '69%' });

    rerender(
      <HeroCard dark label="Hedef" figure="₺610K" sub="%113" progress={{ value: 113, label: 'Hedef gerçekleşme' }} />,
    );
    const over = screen.getByRole('progressbar', { name: 'Hedef gerçekleşme %113' });
    expect(over).toHaveAttribute('aria-valuenow', '100');
    expect(over).toHaveAttribute('aria-valuetext', '%113');
    expect(over.firstElementChild).toHaveStyle({ width: '100%' });
  });

  it('AC4_loading_and_empty_states', () => {
    const { container, rerender } = render(
      <HeroCard dark state="loading" label="Q4 hedefi → gerçekleşen" progress={{ value: 69, label: 'Hedef' }} />,
    );
    const loading = card('Q4 hedefi → gerçekleşen');
    expect(loading).toHaveAttribute('aria-busy', 'true');
    expect(container.querySelectorAll('.sk')).toHaveLength(2);
    expect(screen.queryByRole('progressbar')).not.toBeInTheDocument();
    expect(screen.queryByText('—')).not.toBeInTheDocument();

    rerender(
      <HeroCard
        dark
        state="empty"
        label="Q4 hedefi → gerçekleşen"
        figure="₺1"
        progress={{ value: 1, label: 'Hedef' }}
      />,
    );
    const empty = card('Q4 hedefi → gerçekleşen');
    expect(empty).not.toHaveAttribute('aria-busy');
    expect(within(empty).getByText('—')).toHaveClass('fig');
    expect(within(empty).getByText('—')).not.toHaveClass('v');
    expect(within(empty).getByText('henüz veri yok')).toHaveClass('subn');
    expect(screen.queryByText('₺1')).not.toBeInTheDocument();
    expect(screen.queryByRole('progressbar')).not.toBeInTheDocument();
  });
});
