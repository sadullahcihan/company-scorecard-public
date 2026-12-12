import { describe, expect, it } from 'vitest';
import { differenceKurus, formatKurus, sumKurus } from './planMath';

describe('planMath', () => {
  it('AC4_sum_in_whole_kurus', () => {
    expect(sumKurus([0.1, 0.2])).toBe(30);
    expect(sumKurus([33333.33, 33333.33, 33333.33])).toBe(9999999);
    expect(sumKurus([100, null, 0.01])).toBe(10001);
    expect(differenceKurus(100000, [50000, 49999.99])).toBe(1);
    expect(differenceKurus(100000, [50000, 50000.01])).toBe(-1);
    expect(differenceKurus(100000, [50000, 50000])).toBe(0);
  });

  it('formats a difference without sign and keeps the kuruş', () => {
    expect(formatKurus(4000000)).toBe('₺40.000');
    expect(formatKurus(-1)).toBe('₺0,01');
    expect(formatKurus(1050)).toBe('₺10,50');
  });
});
