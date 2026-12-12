import type { JobTotals as Totals } from '../../api/types';
import { HeroCard } from '../../ui/HeroCard';
import { formatMoneyShort } from '../../ui/format';

/**
 * Four hero cards over every matching job (not the page): contract, invoiced, collected, overdue, in the compact money format of the
 * Karne (spec 0018, CB-8); the overdue card's line counts the matching jobs with an overdue invoice.
 */
export function JobTotals({ totals, loading }: { totals: Totals | null; loading: boolean }) {
  const state = loading || totals === null ? 'loading' : 'filled';
  return (
    <div className="grid4 jobs-heroes">
      <HeroCard label="Sözleşme" state={state} figure={formatMoneyShort(totals?.contractAmount)} sub="KDV hariç" />
      <HeroCard
        label="Faturalanan"
        state={state}
        figure={formatMoneyShort(totals?.invoicedAmount)}
        sub="kesilen faturalar"
      />
      <HeroCard
        label="Tahsil edilen"
        state={state}
        figure={formatMoneyShort(totals?.collectedAmount)}
        sub="kayıtlı tahsilat"
      />
      <HeroCard
        label="Geciken tahsilat"
        state={state}
        figure={formatMoneyShort(totals?.overdueAmount)}
        alarm={(totals?.overdueAmount ?? 0) > 0}
        sub={(totals?.overdueAmount ?? 0) > 0 ? `${totals?.overdueJobCount ?? 0} iş` : 'geciken yok'}
      />
    </div>
  );
}
