import type { JobHistoryEntry, PlanItemState, PlanItemType } from '../../api/types';
import type { Tone } from '../../ui/statusTokens';

/** Item state → pill text and tone. Page-local: the amber KISMEN TAHSİL pill is not in the kit (plan 0009, Risks). */
export const ITEM_STATE_PILLS: Readonly<Record<PlanItemState, { label: string; tone: Tone }>> = {
  PLANNED: { label: 'PLANLANDI', tone: 'slate' },
  INVOICED: { label: 'FATURALANDI', tone: 'sky' },
  PARTIALLY_COLLECTED: { label: 'KISMEN TAHSİL', tone: 'amber' },
  COLLECTED: { label: 'TAHSİL EDİLDİ', tone: 'green' },
};

export const ITEM_TYPE_LABELS: Readonly<Record<PlanItemType, string>> = {
  INSTALLMENT: 'Taksit',
  PROGRESS_PAYMENT: 'Hakediş',
};

export const ITEM_TYPES: readonly PlanItemType[] = ['INSTALLMENT', 'PROGRESS_PAYMENT'];

/** The API stores `IS-007`; people read `İŞ-007`. */
export function displayJobNumber(number: string): string {
  return number.startsWith('IS-') ? `İŞ-${number.slice(3)}` : number;
}

const EVENT_LABELS: Readonly<Record<string, string>> = {
  JobCreated: 'İş açıldı',
  PlanSaved: 'Plan kaydedildi',
  InvoiceRecorded: 'Fatura işlendi',
  CollectionRecorded: 'Tahsilat işlendi',
  InvoiceCancelled: 'Fatura iptal edildi',
  CollectionCancelled: 'Tahsilat iptal edildi',
  PaymentTermChanged: 'Vade değişti',
};

/** A readable line for a history event; the stored `key=value` detail is never shown raw. */
export function describeEvent(entry: JobHistoryEntry): string {
  const label = EVENT_LABELS[entry.event] ?? 'Değişiklik';
  const items = /(?:^|; )items=(\d+)/.exec(entry.detail ?? '')?.[1];
  return entry.event === 'PlanSaved' && items !== undefined ? `${label} · ${items} kalem` : label;
}
