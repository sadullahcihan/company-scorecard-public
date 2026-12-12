import type { TargetYear } from '../../api/types';
import { HeroCard } from '../../ui/HeroCard';
import { formatMoneyShort } from '../../ui/format';
import { formatPercent, monthName } from './targetsLabels';

/** The three figures over the table (requirement 2): the year target, the year's Tahsil edilen with its percentage, last year's Tahsil edilen. */
export function TargetFigures({ data }: { data: TargetYear }) {
  const { totals, year } = data;
  const running = data.months.find((month) => month.inProgress);
  const collectedSub =
    totals.collected === null
      ? 'yıl henüz başlamadı'
      : `${formatPercent(totals.percent)} gerçekleşme${running ? ` · ${monthName(running.month)} devam ediyor` : ''}`;
  return (
    <div className="hstrip">
      <HeroCard
        label={`${year} hedefi`}
        figure={formatMoneyShort(totals.target)}
        sub={`${data.monthsWithTarget} ayın toplamı`}
      />
      <HeroCard label="Tahsil edilen" figure={formatMoneyShort(totals.collected)} sub={collectedSub} />
      <HeroCard
        label={`Geçen yıl (${year - 1}) tahsil edilen`}
        figure={formatMoneyShort(totals.previousYearCollected)}
        sub="aynı aylar, tahsilat tarihine göre"
      />
    </div>
  );
}

export function TargetFiguresSkeleton({ year }: { year: number | null }) {
  return (
    <div className="hstrip">
      <HeroCard label={year === null ? 'Hedef' : `${year} hedefi`} state="loading" />
      <HeroCard label="Tahsil edilen" state="loading" />
      <HeroCard
        label={year === null ? 'Geçen yıl tahsil edilen' : `Geçen yıl (${year - 1}) tahsil edilen`}
        state="loading"
      />
    </div>
  );
}
