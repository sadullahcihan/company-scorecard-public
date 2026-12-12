import { describe, expect, it } from 'vitest';
import { AMOUNT_MESSAGES, parseAmount } from './parseAmount';

describe('parseAmount (spec 0016, requirement 5)', () => {
  it.each([
    ['250000', 250000],
    ['250.000', 250000],
    [' 250.000 ', 250000],
    ['0', 0],
    ['999.999.999', 999999999],
    ['999999999', 999999999],
    ['1.000', 1000],
  ])('AC5_accepts_%s', (text, amount) => {
    expect(parseAmount(text)).toEqual({ ok: true, amount });
  });

  it('AC5_empty_means_no_target', () => {
    expect(parseAmount('')).toEqual({ ok: true, amount: null });
    expect(parseAmount('   ')).toEqual({ ok: true, amount: null });
  });

  it.each([
    ['1.000.000.000', AMOUNT_MESSAGES.tooLarge],
    ['1000000000', AMOUNT_MESSAGES.tooLarge],
    ['200.000,50', AMOUNT_MESSAGES.fraction],
    ['250000,5', AMOUNT_MESSAGES.fraction],
    ['-50.000', AMOUNT_MESSAGES.negative],
    ['−50.000', AMOUNT_MESSAGES.negative],
    ['12a', AMOUNT_MESSAGES.invalid],
    ['25.00', AMOUNT_MESSAGES.invalid],
    ['250 000', AMOUNT_MESSAGES.invalid],
    ['₺250.000', AMOUNT_MESSAGES.invalid],
    ['1e5', AMOUNT_MESSAGES.invalid],
  ])('AC5_refuses_%s', (text, message) => {
    expect(parseAmount(text)).toEqual({ ok: false, message });
  });

  it('AC5_the_four_messages_are_the_spec_texts', () => {
    expect(AMOUNT_MESSAGES).toEqual({
      fraction: 'Kuruş girilmez; tam lira yaz.',
      negative: 'Tutar 0 veya daha büyük olmalı.',
      tooLarge: 'Tutar en çok 999.999.999 olabilir.',
      invalid: 'Geçerli bir tutar yaz.',
    });
  });
});
