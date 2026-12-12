/**
 * Parses a Turkish amount typed by the user (T-4): `.` groups thousands, `,` is the decimal mark.
 * Returns null when the text is not a number (the form reports it; the API never sees it).
 * `310.000` → 310000, `1.250,75` → 1250.75, `₺ 2.000` → 2000. A lone `12.5` is refused, not read as 12,5.
 */
export function parseAmount(text: string): number | null {
  const cleaned = text.replace(/[₺\s]/g, '');
  if (cleaned === '') return null;
  const match = /^(-?)(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d+))?$/.exec(cleaned);
  if (match === null) return null;
  const [, sign, integer, fraction] = match;
  const value = Number(`${sign}${(integer ?? '').replace(/\./g, '')}${fraction ? `.${fraction}` : ''}`);
  return Number.isFinite(value) ? value : null;
}
