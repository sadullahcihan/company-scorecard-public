import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { KARNE_QUARTER, KARNE_V2_NONE_OVERDUE, KARNE_V2_SALES } from '../../test/helpers';
import { OverdueCard } from './OverdueCard';

describe('OverdueCard', () => {
  it('AC5_figure_red_counts_oldest_and_pointer_text', () => {
    const { container } = render(<OverdueCard overdue={KARNE_QUARTER.overdue} />);

    expect(screen.getByText('Geciken tahsilat')).toBeInTheDocument();
    expect(container.querySelector('.fig')).toHaveTextContent('₺342K');
    expect(container.querySelector('.fig')).toHaveClass('red');
    expect(screen.getByText(/3 fatura · 3 iş · en eski 40 gün/)).toBeInTheDocument();
    expect(screen.getByText('Bugünkü durum · Ayrıntı: İşler ve Gelir → Tahsilat: Geciken')).toBeInTheDocument();
    expect(container.querySelector('a, button')).toBeNull();
    expect(screen.queryByText('Senin işlerin')).not.toBeInTheDocument();
  });

  it('AC7_zero_not_red_with_note', () => {
    const none = render(<OverdueCard overdue={KARNE_V2_NONE_OVERDUE.overdue} />);
    expect(none.container.querySelector('.fig')).toHaveTextContent(/^₺0$/);
    expect(none.container.querySelector('.fig')).not.toHaveClass('red');
    expect(screen.getByText('Geciken fatura yok')).toBeInTheDocument();
    none.unmount();

    render(<OverdueCard overdue={{ ...KARNE_V2_NONE_OVERDUE.overdue, note: 'NO_INVOICE_YET' }} />);
    expect(screen.getByText('Henüz fatura kesilmedi')).toBeInTheDocument();
  });

  it('AC9_scope_tag_for_sales', () => {
    const { container } = render(<OverdueCard overdue={KARNE_V2_SALES.overdue} />);

    expect(screen.getByText('Senin işlerin')).toBeInTheDocument();
    expect(container.querySelector('.fig')).toHaveTextContent('₺180K');
    expect(screen.getByText(/1 fatura · 1 iş · en eski 20 gün/)).toBeInTheDocument();
  });
});
