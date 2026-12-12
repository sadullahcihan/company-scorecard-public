const FALLBACK_ZONE = 'Europe/Istanbul';

/** Today's date (`YYYY-MM-DD`) in the organization's time zone: only the default of a date field, the server decides what is allowed. */
export function todayIso(timeZone: string = FALLBACK_ZONE, now: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now);
}

/** `iso` plus whole days, on the calendar (no time zone involved). */
export function addDaysIso(iso: string, days: number): string {
  const [year, month, day] = iso.split('-').map(Number);
  const moved = new Date(Date.UTC(year ?? 1970, (month ?? 1) - 1, (day ?? 1) + days));
  return moved.toISOString().slice(0, 10);
}
