import type { KarneCashFlowNote, KarneOverdueNote, KarneResponse, KarnePeriodKey } from '../../api/types';
import type { ChartMonth } from '../../ui/BarChart';
import type { FilterOption } from '../../ui/FilterChip';

// Display only: names and formats of what the API sends. Nothing here adds, divides or counts (spec 0008, AC-7).

/** The Dönem chip's list, in the order of the mockup. */
export const PERIOD_OPTIONS: readonly (FilterOption & { value: KarnePeriodKey })[] = [
  { value: 'month', label: 'Bu ay' },
  { value: 'quarter', label: 'Bu çeyrek' },
  { value: 'year', label: 'Bu yıl' },
];

export const DEFAULT_PERIOD: KarnePeriodKey = 'quarter';

export const periodChipLabel = (period: KarnePeriodKey): string =>
  PERIOD_OPTIONS.find((option) => option.value === period)?.label ?? '';

const MONTH_SHORT = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'] as const;
const MONTH_NAMES = [
  'Ocak',
  'Şubat',
  'Mart',
  'Nisan',
  'Mayıs',
  'Haziran',
  'Temmuz',
  'Ağustos',
  'Eylül',
  'Ekim',
  'Kasım',
  'Aralık',
] as const;

/** The bucket names of the aging split as the mockup writes them (en dash). */
const BUCKET_LABELS: Readonly<Record<string, string>> = {
  '0-30': '0–30 gün',
  '31-60': '31–60 gün',
  '61+': '61+ gün',
};

export const bucketLabel = (bucket: string): string => BUCKET_LABELS[bucket] ?? bucket;

/**
 * The twelve months of the chart. With no won quote in the year (the API's `wonCount`) every month is
 * passed as "no value", so the chart shows its empty message instead of twelve zero bars.
 */
export function chartMonths(year: KarneResponse['year']): ChartMonth[] {
  return year.months.map((entry, index) => ({
    label: MONTH_SHORT[index] ?? String(entry.month),
    name: MONTH_NAMES[index] ?? String(entry.month),
    actual: year.wonCount === 0 ? null : entry.wonAmount,
  }));
}

/** The line each Gelir − gider note shows (spec 0015, requirements 2 and 3). */
export const CASH_FLOW_NOTES: Readonly<Record<KarneCashFlowNote, string>> = {
  NEGATIVE: 'Gider, tahsilatı aştı',
  NO_MOVEMENT: 'Bu dönemde tahsilat ve ödeme yok',
  NO_EXPENSE_YET: 'Henüz gider girilmedi — sonuç yalnız tahsilattır',
};

/** The line each Geciken tahsilat note shows (requirement 5). */
export const OVERDUE_NOTES: Readonly<Record<KarneOverdueNote, string>> = {
  NONE_OVERDUE: 'Geciken fatura yok',
  NO_INVOICE_YET: 'Henüz fatura kesilmedi',
};

export const CASH_FLOW_BASIS = 'Nakit esası: tahsilat ve ödeme tarihine göre · KDV hariç';
export const OVERDUE_POINTER = 'Bugünkü durum · Ayrıntı: İşler ve Gelir → Tahsilat: Geciken';

/** A formatted money text split at its minus sign, so the sign can carry the accessible name "eksi". */
export function splitMinus(text: string): { negative: boolean; rest: string } {
  return text.startsWith('−') ? { negative: true, rest: text.slice(1) } : { negative: false, rest: text };
}

// ---- Hedefe göre durum (spec 0016, requirement 9) ----

export const TARGET_BASIS = 'Tahsilat tarihine göre · iptal edilen tahsilatlar hariç · KDV hariç';

const monthName = (month: number): string => MONTH_NAMES[month - 1] ?? String(month);

/** "Bu çeyrek", "Aralık", "2026": the period's name in "<dönem> hedefi → tahsil edilen". */
export function bandLabel(period: KarnePeriodKey, from: string): string {
  if (period === 'quarter') return 'Bu çeyrek';
  if (period === 'year') return from.slice(0, 4);
  return monthName(Number(from.slice(5, 7)));
}

const MONTHS_IN: Readonly<Record<KarnePeriodKey, number>> = { month: 1, quarter: 3, year: 12 };

/** "Aralık için hedef yok — hedef 2 ayın toplamı" when some months of the period have no target; null when none is missing. */
export function missingMonthsLine(period: KarnePeriodKey, missing: readonly number[]): string | null {
  if (missing.length === 0) return null;
  return `${missing.map(monthName).join(', ')} için hedef yok — hedef ${MONTHS_IN[period] - missing.length} ayın toplamı`;
}
