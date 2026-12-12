import { MISSING, formatDate } from '../../ui/format';

// Display only: formats what the API sends, never adds or divides (spec 0010, AC-7, AC-16).
// Page-local because the kit's formatMoney rounds to whole liras (plan 0010, Risks: front end).

const CURRENCY = '₺';
const whole = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0, useGrouping: true });
const withKurus = new Intl.NumberFormat('tr-TR', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  useGrouping: true,
});

/** `₺12.500`, `₺148.250,50`: whole liras, kuruş only when the amount has them (spec 0010, requirement 13). */
export function formatExpenseMoney(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return MISSING;
  const cents = Math.round(Math.abs(value) * 100);
  const sign = value < 0 && cents > 0 ? '−' : '';
  const text = cents % 100 === 0 ? whole.format(cents / 100) : withKurus.format(cents / 100);
  return `${sign}${CURRENCY}${text}`;
}

/** An amount for an input: `7.820`, `148.250,50` — the form's parser reads it back unchanged. */
export function formatAmountInput(amount: number): string {
  const cents = Math.round(Math.abs(amount) * 100);
  return cents % 100 === 0 ? whole.format(cents / 100) : withKurus.format(cents / 100);
}

/** `DD.MM` of a business date (the list shows the year only for "Tümü"). */
export function formatShortDate(value: string | null | undefined): string {
  return formatDate(value).slice(0, 5);
}

/** The stored job number `IS-014` is shown as `İŞ-014` (docs/conventions.md, Naming: Ids). */
export function formatJobNumber(number: string): string {
  return number.replace(/^IS-/, 'İŞ-');
}

/** `YYYY-MM-DD` of an instant in the organization's zone — a default for date inputs; the API decides what is valid. */
export function expenseDateInputValue(now: Date, timeZone: string): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(now);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? '';
  return `${part('year')}-${part('month')}-${part('day')}`;
}
