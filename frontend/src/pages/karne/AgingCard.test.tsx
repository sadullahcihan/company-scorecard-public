import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { KARNE_EMPTY, KARNE_QUARTER } from '../../test/helpers';
import { AgingCard } from './AgingCard';

describe('AgingCard', () => {
  it('AC2_three_buckets_and_expired_line', () => {
    const { container } = render(<AgingCard open={KARNE_QUARTER.open} />);

    expect(screen.getByText('Açık hattın yaşı')).toHaveClass('ch');
    const rows = Array.from(container.querySelectorAll<HTMLElement>('.ar')).map((row) => row.textContent);
    expect(rows).toEqual(['0–30 gün₺890.000 · 3 teklif', '31–60 gün₺780.000 · 2 teklif', '61+ gün₺470.000 · 1 teklif']);

    // The bars are drawn by CSS from the amounts as sent (no ratio is computed in the component).
    const fills = Array.from(container.querySelectorAll<HTMLElement>('.tr > span'));
    expect(fills.map((fill) => [fill.style.getPropertyValue('--v'), fill.style.getPropertyValue('--t')])).toEqual([
      ['890000', '2140000'],
      ['780000', '2140000'],
      ['470000', '2140000'],
    ]);

    const expired = container.querySelector('.ex') as HTMLElement;
    expect(within(expired).getByText('Geçerlilik tarihi geçen açık teklif')).toBeInTheDocument();
    expect(within(expired).getByText('2')).toBeInTheDocument();
    expect(within(expired).getByText('süresi geçti')).toBeInTheDocument();
    expect(
      screen.getByText(
        'Yaş: ilk gönderimden bugüne gün. Yalnız Gönderildi ve Revizyonda teklifler; taslaklar sayılmaz.',
      ),
    ).toBeInTheDocument();
  });

  it('AC2_no_open_quote_says_so_and_keeps_the_expired_line', () => {
    const { container } = render(<AgingCard open={KARNE_EMPTY.open} />);

    expect(screen.getByText('Açık teklif yok.')).toBeInTheDocument();
    expect(container.querySelectorAll('.tr')).toHaveLength(0);
    expect(container.querySelector('.ex')).toHaveTextContent('0');
  });
});
