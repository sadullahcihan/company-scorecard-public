import type { ExpenseItem } from '../../api/types';
import { paymentLabel } from './expenseLabels';

/** ÖDENDİ / ÖDENECEK / GECİKTİ: green, sky, red tokens; the text is always written. */
export function PaymentPill({ item }: { item: Pick<ExpenseItem, 'paymentStatus' | 'isOverdue'> }) {
  const { text, tone } = paymentLabel(item);
  return <span className={`pill p-${tone}`}>{text}</span>;
}
