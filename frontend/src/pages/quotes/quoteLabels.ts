import type { LostReason } from '../../api/types';
import { formatDateTime } from '../../ui/format';

export const LOST_REASON_LABELS: Readonly<Record<LostReason, string>> = {
  PRICE: 'Fiyat',
  COMPETITOR: 'Rakip',
  TIMING: 'Zamanlama',
  OTHER: 'Diğer',
};

export const LOST_REASONS: readonly LostReason[] = ['PRICE', 'COMPETITOR', 'TIMING', 'OTHER'];

/** `DD.MM.YYYY` of a UTC timestamp in the organization's time zone. */
export function formatLocalDate(value: string | null | undefined, timeZone?: string): string {
  return formatDateTime(value, timeZone).slice(0, 10);
}

/** Age column: whole days, "—" once the quote is closed. */
export function formatAge(ageDays: number | null): string {
  return ageDays === null ? '—' : `${ageDays} g`;
}

/** Turkish amount for an input: `310.000`, `1.250,5` — the display rule is whole units unless kuruş exist. */
export function formatAmountInput(amount: number): string {
  return new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2, useGrouping: true }).format(amount);
}
