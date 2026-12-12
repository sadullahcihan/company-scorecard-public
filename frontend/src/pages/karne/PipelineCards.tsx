import type { KarneResponse } from '../../api/types';
import { HeroCard } from '../../ui/HeroCard';
import { MISSING, formatMoneyShort } from '../../ui/format';

const LABELS = {
  open: 'Açık teklif hattı',
  won: 'Kazanılan',
  lost: 'Kaybedilen / Vazgeçilen',
  rate: 'Kazanma oranı',
} as const;

/** The four hero cards of the Karne, every figure exactly as the API sends it (formatted, never computed). */
export function PipelineCards({ karne }: { karne: KarneResponse }) {
  const { open, won, lost, abandoned, winRatePercent } = karne;
  return (
    <div className="grid4">
      <HeroCard
        label={LABELS.open}
        figure={formatMoneyShort(open.amount)}
        sub={`${open.count} açık teklif · taslaklar hariç`}
      />
      <HeroCard label={LABELS.won} figure={formatMoneyShort(won.amount)} sub={`${won.count} teklif`} />
      <HeroCard
        label={LABELS.lost}
        figure={formatMoneyShort(lost.amount)}
        sub={`${lost.count} kaybedilen · ${abandoned.count} vazgeçilen ${formatMoneyShort(abandoned.amount)}`}
      />
      <HeroCard
        label={LABELS.rate}
        figure={winRatePercent === null ? MISSING : `%${winRatePercent}`}
        sub={
          winRatePercent === null
            ? 'sonuçlanan teklif yok'
            : `${won.count} kazanılan · ${lost.count} kaybedilen · vazgeçilenler hariç`
        }
      />
    </div>
  );
}

/** The same four cards while the figures load. */
export function PipelineCardsSkeleton() {
  return (
    <div className="grid4">
      {Object.values(LABELS).map((label) => (
        <HeroCard key={label} label={label} state="loading" />
      ))}
    </div>
  );
}

/** The same four cards when the organization has no quote at all. */
export function PipelineCardsEmpty() {
  return (
    <div className="grid4">
      {Object.values(LABELS).map((label) => (
        <HeroCard key={label} label={label} figure={MISSING} sub="henüz teklif yok" />
      ))}
    </div>
  );
}
