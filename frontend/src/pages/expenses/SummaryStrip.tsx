import type { ExpenseTotals } from '../../api/types';
import { formatExpenseMoney } from './expenseFormat';

/** Toplam gider · Ödendi · Ödenecek · Geciken, exactly as the API sent them (spec 0010, AC-7). */
export function SummaryStrip({ totals }: { totals: ExpenseTotals }) {
  return (
    <section className="card x-strip" aria-label="Özet">
      <div>
        <span className="lbl">Toplam gider</span>
        <b className="x-sf">{formatExpenseMoney(totals.total)}</b>
      </div>
      <div>
        <span className="lbl">Ödendi</span>
        <b className="x-sf">{formatExpenseMoney(totals.paid)}</b>
      </div>
      <div>
        <span className="lbl">Ödenecek</span>
        <b className="x-sf">{formatExpenseMoney(totals.toPay)}</b>
      </div>
      <div>
        <span className="lbl">Geciken</span>
        <b className="x-sf red">{formatExpenseMoney(totals.overdueAmount)}</b>
        <span className="small">{totals.overdueCount} gider</span>
      </div>
    </section>
  );
}

export function SummaryStripSkeleton() {
  return (
    <div className="card x-strip x-strip-sk" aria-hidden="true">
      <div className="sk x-sk-cell" />
    </div>
  );
}
