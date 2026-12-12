import type { ExpenseItem, ExpensePaymentFilter, ExpensePeriodKey } from '../../api/types';
import type { FilterOption } from '../../ui/FilterChip';
import { formatDate } from '../../ui/format';

/** The Dönem chip's list: the Karne's three periods plus "Tümü" (spec 0010, requirement 5). */
export const PERIOD_OPTIONS: readonly (FilterOption & { value: ExpensePeriodKey })[] = [
  { value: 'month', label: 'Bu ay' },
  { value: 'quarter', label: 'Bu çeyrek' },
  { value: 'year', label: 'Bu yıl' },
  { value: 'all', label: 'Tümü' },
];

export const DEFAULT_PERIOD: ExpensePeriodKey = 'month';

export const PAYMENT_OPTIONS: readonly (FilterOption & { value: ExpensePaymentFilter })[] = [
  { value: 'all', label: 'Tümü' },
  { value: 'paid', label: 'Ödendi' },
  { value: 'toPay', label: 'Ödenecek' },
  { value: 'overdue', label: 'Geciken' },
];

export const GENERAL_JOB = 'general';

export type PaymentLabel = { readonly text: 'ÖDENDİ' | 'ÖDENECEK' | 'GECİKTİ'; readonly tone: 'green' | 'sky' | 'red' };

/** Pill text and tone: the colours of collected / pending / overdue (spec 0010, User experience). */
export function paymentLabel(item: Pick<ExpenseItem, 'paymentStatus' | 'isOverdue'>): PaymentLabel {
  if (item.paymentStatus === 'PAID') return { text: 'ÖDENDİ', tone: 'green' };
  return item.isOverdue ? { text: 'GECİKTİ', tone: 'red' } : { text: 'ÖDENECEK', tone: 'sky' };
}

/** The line under the pill: `ödeme 01.12.2026`, `vade 20.12.2026`, `vade 05.12.2026 · 2 gün geçti`. */
export function paymentDetail(item: ExpenseItem): string {
  if (item.paymentStatus === 'PAID') return `ödeme ${formatDate(item.paidOn)}`;
  const due = `vade ${formatDate(item.dueOn)}`;
  return item.isOverdue && item.overdueDays !== null ? `${due} · ${item.overdueDays} gün geçti` : due;
}

/** The bold line of a row and the panel title: the note, else the supplier, else the category. */
export function expenseTitle(item: ExpenseItem): string {
  return item.note ?? item.supplier ?? item.categoryName;
}

/** The small line of a row: `Supplier · Category` (the supplier only when there is one). */
export function expenseMeta(item: ExpenseItem): string {
  return item.supplier === null ? item.categoryName : `${item.supplier} · ${item.categoryName}`;
}
