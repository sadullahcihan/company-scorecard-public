import type { ReactNode } from 'react';
import type { KarneResponse } from '../../api/types';
import { CashFlowCard } from './CashFlowCard';
import { OverdueCard } from './OverdueCard';

/** A loading card with the mockup's three bars (spec 0015, mockup tab Yükleniyor). */
function SkeletonCard({ label }: { label: string }) {
  return (
    <div className="card hero v2c" aria-busy="true">
      <div className="lbl">{label}</div>
      <div className="sk" style={{ width: '60%', height: 26 }} />
      <div className="sk" style={{ width: '85%' }} />
      <div className="sk" style={{ width: '70%' }} />
    </div>
  );
}

/**
 * The row under the Karne cards (spec 0015): Gelir − gider and Geciken tahsilat, two columns (spec 0016 moved Hedefe göre durum to the
 * band at the top, requirement 9). With `karne` it shows the figures (Gelir − gider only when the server sent it: Sales gets none);
 * `loading` shows the skeleton cards; with neither (error) the row is empty and not drawn.
 */
export function KarneV2Row({
  karne,
  loading = false,
  withCashFlow = true,
}: {
  karne?: KarneResponse;
  loading?: boolean;
  /** Loading only: false for Sales, which never gets the Gelir − gider card. */
  withCashFlow?: boolean;
}) {
  let cards: ReactNode[];
  if (karne) {
    cards = [
      karne.cashFlow ? <CashFlowCard key="cash" cashFlow={karne.cashFlow} /> : null,
      <OverdueCard key="overdue" overdue={karne.overdue} />,
    ];
  } else if (loading) {
    cards = [
      withCashFlow ? <SkeletonCard key="cash" label="Gelir − gider" /> : null,
      <SkeletonCard key="overdue" label="Geciken tahsilat" />,
    ];
  } else {
    cards = [];
  }
  const shown = cards.filter((card) => card !== null);
  if (shown.length === 0) return null;
  return <div className="soonrow">{shown}</div>;
}
