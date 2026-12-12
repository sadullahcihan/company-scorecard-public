import { describe, expect, it } from 'vitest';
import {
  expenseDateInputValue,
  formatAmountInput,
  formatExpenseMoney,
  formatJobNumber,
  formatShortDate,
} from './expenseFormat';

describe('expenseFormat', () => {
  it('AC16_formats_12500_and_148250_50', () => {
    expect(formatExpenseMoney(12500)).toBe('₺12.500');
    expect(formatExpenseMoney(148250.5)).toBe('₺148.250,50');
    expect(formatExpenseMoney(86500)).toBe('₺86.500');
    expect(formatExpenseMoney(247250.5)).toBe('₺247.250,50');
  });

  it.each([
    [0, '₺0'],
    [0.1, '₺0,10'],
    [0.01, '₺0,01'],
    [999999999.99, '₺999.999.999,99'],
    [7820, '₺7.820'],
    [1234.05, '₺1.234,05'],
  ])('AC16_shows_kurus_only_when_present_%s', (value, text) => {
    expect(formatExpenseMoney(value)).toBe(text);
  });

  it('AC16_shows_a_dash_where_there_is_no_value', () => {
    expect(formatExpenseMoney(null)).toBe('—');
    expect(formatExpenseMoney(undefined)).toBe('—');
  });

  it('AC16_amount_input_keeps_cents_and_parses_back_unchanged', () => {
    expect(formatAmountInput(148250.5)).toBe('148.250,50');
    expect(formatAmountInput(7820)).toBe('7.820');
    expect(formatAmountInput(0.3)).toBe('0,30');
  });

  it('formats_short_dates_and_job_numbers', () => {
    expect(formatShortDate('2026-12-03')).toBe('03.12');
    expect(formatShortDate(null)).toBe('—');
    expect(formatJobNumber('IS-014')).toBe('İŞ-014');
    expect(formatJobNumber('IS-1000')).toBe('İŞ-1000');
  });

  it('builds_the_date_input_value_of_today_in_the_organizations_zone', () => {
    // 2026-12-05T21:30:00Z is already 06.12 in Europe/Istanbul (UTC+3)
    expect(expenseDateInputValue(new Date('2026-12-05T21:30:00Z'), 'Europe/Istanbul')).toBe('2026-12-06');
    expect(expenseDateInputValue(new Date('2026-12-05T20:59:59Z'), 'Europe/Istanbul')).toBe('2026-12-05');
  });
});
