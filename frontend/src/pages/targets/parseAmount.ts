// The Requirement 5 field rules (spec 0016): whole liras 0–999.999.999, digits with optional dot thousands separators,
// spaces trimmed, empty = no target. The page parses the typed text and sends a number (T-4); the server re-checks the numbers.

export const AMOUNT_MAX = 999_999_999;

export const AMOUNT_MESSAGES = {
  fraction: 'Kuruş girilmez; tam lira yaz.',
  negative: 'Tutar 0 veya daha büyük olmalı.',
  tooLarge: 'Tutar en çok 999.999.999 olabilir.',
  invalid: 'Geçerli bir tutar yaz.',
} as const;

export type ParsedAmount =
  { readonly ok: true; readonly amount: number | null } | { readonly ok: false; readonly message: string };

const WHOLE = /^(?:\d+|\d{1,3}(?:\.\d{3})+)$/;
const WITH_KURUS = /^(?:\d+|\d{1,3}(?:\.\d{3})+),\d+$/;

/** "250000" and "250.000" → 250000; " 250.000 " is trimmed; "" → null (no target); anything else is refused with its message. */
export function parseAmount(text: string): ParsedAmount {
  const trimmed = text.trim();
  if (trimmed === '') return { ok: true, amount: null };

  const negative = trimmed.startsWith('-') || trimmed.startsWith('−');
  const body = negative ? trimmed.slice(1).trim() : trimmed;

  if (WITH_KURUS.test(body)) {
    return { ok: false, message: negative ? AMOUNT_MESSAGES.negative : AMOUNT_MESSAGES.fraction };
  }
  if (!WHOLE.test(body)) return { ok: false, message: AMOUNT_MESSAGES.invalid };

  const digits = body.replaceAll('.', '');
  if (negative && /[1-9]/.test(digits)) return { ok: false, message: AMOUNT_MESSAGES.negative };
  if (digits.replace(/^0+(?=\d)/, '').length > 9) return { ok: false, message: AMOUNT_MESSAGES.tooLarge };

  const amount = Number(digits);
  if (amount > AMOUNT_MAX) return { ok: false, message: AMOUNT_MESSAGES.tooLarge };
  return { ok: true, amount };
}
