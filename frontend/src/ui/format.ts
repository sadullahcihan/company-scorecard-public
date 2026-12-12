// Display formatters (tr-TR). They only format values the API sends; they never compute business
// values (spec 0007, Requirement 9; docs/conventions.md, Data rules).

export const MISSING = '—';
const MINUS = '−';
const CURRENCY = '₺';
const DEFAULT_TIME_ZONE = 'Europe/Istanbul';

const wholeNumber = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0, useGrouping: true });

type Amount = number | null | undefined;

/** Absolute value rounded to whole units, halves away from zero; null when there is no value. */
function wholeUnits(value: Amount): number | null {
  if (value === null || value === undefined || !Number.isFinite(value)) return null;
  return Math.round(Math.abs(value));
}

function signed(value: number, units: number, text: string): string {
  return value < 0 && units > 0 ? `${MINUS}${text}` : text;
}

/** `₺395.000`, `−₺226.000`, `₺0`, `—`. */
export function formatMoney(value: Amount): string {
  const units = wholeUnits(value);
  if (units === null) return MISSING;
  return signed(value as number, units, `${CURRENCY}${wholeNumber.format(units)}`);
}

/**
 * Summary format: below 1.000 in full, then whole K, then M with two decimals. The unit is chosen
 * on the rounded value (999.600 → `₺1,00M`); integer arithmetic, halves away from zero.
 */
export function formatMoneyShort(value: Amount): string {
  const units = wholeUnits(value);
  if (units === null) return MISSING;
  let text: string;
  const thousands = Math.floor((units + 500) / 1000);
  if (units < 1000) {
    text = `${CURRENCY}${units}`;
  } else if (thousands < 1000) {
    text = `${CURRENCY}${thousands}K`;
  } else {
    const hundredthsOfMillion = Math.floor((units + 5000) / 10000);
    const whole = Math.floor(hundredthsOfMillion / 100);
    const fraction = String(hundredthsOfMillion % 100).padStart(2, '0');
    text = `${CURRENCY}${wholeNumber.format(whole)},${fraction}M`;
  }
  return signed(value as number, units, text);
}

/** Business date `YYYY-MM-DD` → `DD.MM.YYYY`, split as text (no time zone can shift it). */
export function formatDate(value: string | null | undefined): string {
  const match = value ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(value) : null;
  if (match === null) return MISSING;
  const [, year, month, day] = match;
  return `${day}.${month}.${year}`;
}

/** UTC timestamp → `DD.MM.YYYY HH:mm` in the organization's time zone (default Europe/Istanbul). */
export function formatDateTime(value: string | null | undefined, timeZone: string = DEFAULT_TIME_ZONE): string {
  if (!value) return MISSING;
  const instant = new Date(value);
  if (Number.isNaN(instant.getTime())) return MISSING;
  const parts = new Intl.DateTimeFormat('tr-TR', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(instant);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? '';
  return `${part('day')}.${part('month')}.${part('year')} ${part('hour')}:${part('minute')}`;
}
