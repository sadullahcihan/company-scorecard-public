import type { KarneOverdue } from '../../api/types';
import { formatMoneyShort } from '../../ui/format';
import { OVERDUE_NOTES, OVERDUE_POINTER } from './karneFormat';

/**
 * Geciken tahsilat (spec 0015): today's overdue amount, red only while it is above zero (the label carries the meaning
 * too), the counts and the oldest age as the server sent them, and a text pointer (no link) to İşler ve Gelir.
 */
export function OverdueCard({ overdue }: { overdue: KarneOverdue }) {
  const late = overdue.amount > 0;
  return (
    <div className="card hero v2c">
      <div className="lbl">
        Geciken tahsilat
        {overdue.scope === 'OWN_JOBS' && <span className="scope">Senin işlerin</span>}
      </div>
      <div className={`fig v${late ? ' red' : ''}`}>{formatMoneyShort(overdue.amount)}</div>
      <div className="v2ln">
        {overdue.note
          ? OVERDUE_NOTES[overdue.note]
          : `${overdue.invoiceCount} fatura · ${overdue.jobCount} iş${overdue.oldestDays !== null ? ` · en eski ${overdue.oldestDays} gün` : ''}`}
      </div>
      <div className="v2gap" />
      <div className="v2bn">{OVERDUE_POINTER}</div>
    </div>
  );
}
