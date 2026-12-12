import { describe, expect, it } from 'vitest';
import { expenseListPath } from './expenses';

describe('expenses api paths', () => {
  it('requires_the_period_and_leaves_default_filters_out', () => {
    expect(
      expenseListPath({ period: 'month', categoryId: '', payment: 'all', jobId: '', search: '', pageIndex: 0 }),
    ).toBe('/api/expenses?period=month&pageIndex=0');
  });

  it('adds_every_active_filter_in_a_fixed_order', () => {
    expect(
      expenseListPath({
        period: 'year',
        categoryId: 'c-1',
        payment: 'overdue',
        jobId: 'general',
        search: ' ışık ',
        pageIndex: 2,
      }),
    ).toBe(
      '/api/expenses?period=year&categoryId=c-1&payment=overdue&jobId=general&search=%C4%B1%C5%9F%C4%B1k&pageIndex=2',
    );
  });
});
