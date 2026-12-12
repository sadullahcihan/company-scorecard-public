import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { KARNE_QUARTER, KARNE_V2_NEGATIVE, KARNE_V2_NO_EXPENSE, KARNE_V2_NO_MOVEMENT } from '../../test/helpers';
import type { KarneCashFlow } from '../../api/types';
import { CashFlowCard } from './CashFlowCard';

const cash = (value: KarneCashFlow | null): KarneCashFlow => {
  if (value === null) throw new Error('fixture has no cash flow');
  return value;
};

describe('CashFlowCard', () => {
  it('AC3_shows_319K_with_breakdown_and_basis_line', () => {
    const { container } = render(<CashFlowCard cashFlow={cash(KARNE_QUARTER.cashFlow)} />);

    expect(container.querySelector('.fig')).toHaveTextContent('₺319K');
    const card = container.firstElementChild as HTMLElement;
    expect(within(card).getByText('Tahsil edilen').parentElement).toHaveTextContent('Tahsil edilen₺680K');
    expect(within(card).getByText('₺680K').tagName).toBe('B');
    expect(within(card).getByText('Ödenen gider').parentElement).toHaveTextContent('Ödenen gider₺361K');
    expect(screen.getByText('Nakit esası: tahsilat ve ödeme tarihine göre · KDV hariç')).toBeInTheDocument();
    expect(container.querySelector('.v2note')).toBeNull();
  });

  it('V1_2_order_is_figure_breakdown_note_then_basis_line_last', () => {
    const { container } = render(<CashFlowCard cashFlow={cash(KARNE_V2_NEGATIVE.cashFlow)} />);

    const order = Array.from(container.firstElementChild?.children ?? []).map((child) => child.className);
    expect(order).toEqual(['lbl', 'fig v', 'v2kl', 'v2ln', 'v2gap', 'v2bn']);
    expect(container.querySelector('.v2bn')).toHaveTextContent(
      'Nakit esası: tahsilat ve ödeme tarihine göre · KDV hariç',
    );
  });

  it('AC3_negative_in_ink_with_eksi_and_line', () => {
    const { container } = render(<CashFlowCard cashFlow={cash(KARNE_V2_NEGATIVE.cashFlow)} />);

    const figure = container.querySelector('.fig') as HTMLElement;
    expect(figure).toHaveTextContent('−eksi ₺120K');
    expect(figure).not.toHaveClass('red');
    // The visible minus carries no name of its own; "eksi" is the accessible one.
    expect(figure.querySelector('[aria-hidden="true"]')).toHaveTextContent('−');
    expect(figure.querySelector('.sr-only')).toHaveTextContent('eksi');
    expect(screen.getByText('Gider, tahsilatı aştı')).toBeInTheDocument();
  });

  it('AC3_zero_shows_0', () => {
    const { container } = render(
      <CashFlowCard cashFlow={{ collected: 500, paidExpenses: 500, result: 0, note: null }} />,
    );

    expect(container.querySelector('.fig')).toHaveTextContent(/^₺0$/);
    expect(container.querySelector('.sr-only')).toBeNull();
  });

  it('AC4_note_texts', () => {
    const noMovement = render(<CashFlowCard cashFlow={cash(KARNE_V2_NO_MOVEMENT.cashFlow)} />);
    expect(screen.getByText('Bu dönemde tahsilat ve ödeme yok')).toBeInTheDocument();
    expect(noMovement.container.querySelector('.fig')).toHaveTextContent(/^₺0$/);
    noMovement.unmount();

    render(<CashFlowCard cashFlow={cash(KARNE_V2_NO_EXPENSE.cashFlow)} />);
    expect(screen.getByText('Henüz gider girilmedi — sonuç yalnız tahsilattır')).toBeInTheDocument();
  });
});
