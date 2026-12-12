import { describe, expect, it } from 'vitest';
import { formatDate, formatDateTime, formatMoney, formatMoneyShort } from './format';

const MINUS = '−';

describe('display formatters (tr-TR)', () => {
  it('AC8_money_full', () => {
    expect(formatMoney(395000)).toBe('₺395.000');
    expect(formatMoney(1420000)).toBe('₺1.420.000');
    expect(formatMoney(999)).toBe('₺999');
    expect(formatMoney(12500.0)).toBe('₺12.500');
    expect(formatMoney(12500.5)).toBe('₺12.501');
    expect(formatMoney(12500.49)).toBe('₺12.500');
  });

  it('AC8_money_short_boundaries', () => {
    const cases: Array<[number, string]> = [
      [999, '₺999'],
      [1000, '₺1K'],
      [1499, '₺1K'],
      [1500, '₺2K'],
      [395000, '₺395K'],
      [999499, '₺999K'],
      [999600, '₺1,00M'],
      [1000000, '₺1,00M'],
      [1005000, '₺1,01M'],
      [1100000, '₺1,10M'],
      [2140000, '₺2,14M'],
      [1234560000, '₺1.234,56M'],
    ];
    for (const [input, expected] of cases) expect([input, formatMoneyShort(input)]).toEqual([input, expected]);
  });

  it('AC8_negative_zero_and_null', () => {
    expect(formatMoney(-226000)).toBe(`${MINUS}₺226.000`);
    expect(formatMoneyShort(-226000)).toBe(`${MINUS}₺226K`);
    expect(formatMoneyShort(-1005000)).toBe(`${MINUS}₺1,01M`);
    expect(formatMoneyShort(-1500)).toBe(`${MINUS}₺2K`);
    expect(formatMoney(-0.5)).toBe(`${MINUS}₺1`);
    expect(formatMoney(0)).toBe('₺0');
    expect(formatMoney(-0)).toBe('₺0');
    expect(formatMoney(-0.4)).toBe('₺0');
    expect(formatMoneyShort(0)).toBe('₺0');
    expect(formatMoney(null)).toBe('—');
    expect(formatMoney(undefined)).toBe('—');
    expect(formatMoneyShort(null)).toBe('—');
    expect(formatMoney(Number.NaN)).toBe('—');
  });

  it('AC8_date_and_datetime_cross_midnight_in_istanbul', () => {
    expect(formatDate('2026-11-28')).toBe('28.11.2026');
    expect(formatDate('2026-01-05')).toBe('05.01.2026');
    expect(formatDate(null)).toBe('—');
    expect(formatDate('28/11/2026')).toBe('—');
    expect(formatDateTime('2026-11-28T09:05:00Z')).toBe('28.11.2026 12:05');
    expect(formatDateTime('2026-11-28T22:30:00Z')).toBe('29.11.2026 01:30');
    expect(formatDateTime('2026-11-28T22:30:00Z', 'UTC')).toBe('28.11.2026 22:30');
    expect(formatDateTime('2026-12-31T21:00:00Z')).toBe('01.01.2027 00:00');
    expect(formatDateTime(null)).toBe('—');
    expect(formatDateTime('not a date')).toBe('—');
  });
});
