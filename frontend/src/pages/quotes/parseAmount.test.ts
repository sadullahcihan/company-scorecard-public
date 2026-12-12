import { describe, expect, it } from 'vitest';
import { parseAmount } from './parseAmount';

describe('parseAmount', () => {
  it.each([
    ['310.000', 310000],
    ['310000', 310000],
    ['1.250,75', 1250.75],
    ['12,5', 12.5],
    ['₺ 2.000', 2000],
    ['0', 0],
    ['-5', -5],
    ['1.234.567,89', 1234567.89],
    ['310,555', 310.555],
  ])('reads %s as %d', (text, expected) => {
    expect(parseAmount(text)).toBe(expected);
  });

  it.each(['', '   ', 'abc', '12.5', '1,2,3', '1.00', '12a', ',5', '1.2345.678', '--1'])('refuses %j', (text) => {
    expect(parseAmount(text)).toBeNull();
  });
});
