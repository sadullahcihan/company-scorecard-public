import { useEffect, useRef, useState } from 'react';
import { SessionExpiredError } from '../api/client';
import { getKarne } from '../api/karne';
import type { KarnePeriodKey, KarneResponse } from '../api/types';
import { canWriteQuotes } from '../auth/roles';
import { clearWelcome, peekWelcome } from '../auth/session';
import { useMe } from '../me/MeContext';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { BarChart } from '../ui/BarChart';
import { EmptyPanel } from '../ui/EmptyPanel';
import { ErrorPanel } from '../ui/ErrorPanel';
import { welcomeBanner } from './account/accountLabels';
import { AgingCard } from './karne/AgingCard';
import { DEFAULT_PERIOD, chartMonths, periodChipLabel } from './karne/karneFormat';
import { KarneHeading, KarneHeadingSkeleton } from './karne/KarneHeading';
import { PeriodChip } from './karne/PeriodChip';
import { PipelineCards, PipelineCardsEmpty, PipelineCardsSkeleton } from './karne/PipelineCards';
import { KarneV2Row } from './karne/KarneV2Row';
import { TargetBand, TargetBandSkeleton } from './karne/TargetBand';
import './karne/karne.css';

type LoadState =
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'ready'; readonly karne: KarneResponse };

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

function BodySkeleton() {
  return (
    <div aria-busy="true">
      <span className="sr-only" role="status">
        Karne yükleniyor
      </span>
      <PipelineCardsSkeleton />
      <div className="row2">
        <div className="card sk-panel">
          {[0, 1, 2, 3].map((key) => (
            <div key={key} className="sk" />
          ))}
        </div>
        <div className="card sk-panel">
          {[0, 1, 2].map((key) => (
            <div key={key} className="sk" />
          ))}
        </div>
      </div>
    </div>
  );
}

/**
 * Karne — the scorecard filled from quote data (spec 0008): the period chip, the target band (spec 0016), the four cards, the
 * monthly chart of won amounts, the aging split and the Gelir − gider / Geciken tahsilat row (spec 0015). Every figure comes from one request per period; this page
 * only formats (the front end adds, divides and counts nothing).
 */
export function KarnePage() {
  const { state: meState } = useMe();
  const role = meState.status === 'ready' ? meState.me.role : null;
  const [period, setPeriod] = useState<KarnePeriodKey>(DEFAULT_PERIOD);
  const [reloadKey, setReloadKey] = useState(0);
  const [load, setLoad] = useState<LoadState>({ status: 'loading' });
  // The heading of the last answer for the selected period, so an error keeps naming it.
  const lastKarne = useRef<KarneResponse | null>(null);
  // Spec 0017, requirement 7: once, right after "Şifreni belirle" — read on the first render, cleared after it.
  const [welcome] = useState(peekWelcome);
  useEffect(() => clearWelcome(), []);

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ status: 'loading' });
    getKarne(period, controller.signal).then(
      (karne) => {
        lastKarne.current = karne;
        setLoad({ status: 'ready', karne });
      },
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setLoad({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [period, reloadKey]);

  const known = lastKarne.current?.period.key === period ? lastKarne.current.period : null;

  let heading;
  let body;
  if (load.status === 'ready') {
    const { karne } = load;
    heading = <KarneHeading label={karne.period.label} from={karne.period.from} to={karne.period.to} />;
    // The band is first under the Dönem chip, for TargetReaders only (Sales gets null), also on Karne Boş (spec 0016, requirement 9).
    const band = karne.target ? <TargetBand target={karne.target} period={karne.period} /> : null;
    body =
      karne.quoteCount === 0 ? (
        <>
          {band}
          <PipelineCardsEmpty />
          <div className="karne-empty">
            <EmptyPanel
              title="Karne henüz boş"
              action={
                canWriteQuotes(role)
                  ? { label: "Teklif Hattı'na git", onClick: () => navigate(ROUTES.quotes) }
                  : undefined
              }
            >
              İlk teklifi açtığında kartlar dolmaya başlar.
            </EmptyPanel>
          </div>
          <KarneV2Row karne={karne} />
        </>
      ) : (
        <>
          {band}
          <PipelineCards karne={karne} />
          <div className="row2">
            <BarChart
              title={`Kazanılan tutar — ${karne.year.year}, aylık`}
              months={chartMonths(karne.year)}
              showTarget={false}
              actualLabel="Kazanılan"
              footnote="Kapanış tarihine göre · KDV hariç"
              empty={{
                title: 'Bu yıl kazanılan teklif yok',
                message: 'Bir teklif kazanıldı olarak kapatıldığında grafik dolar.',
              }}
            />
            <AgingCard open={karne.open} />
          </div>
          <KarneV2Row karne={karne} />
        </>
      );
  } else if (load.status === 'error') {
    heading = known ? (
      <KarneHeading label={known.label} from={known.from} to={known.to} />
    ) : (
      <KarneHeading label={periodChipLabel(period)} />
    );
    body = (
      <>
        <ErrorPanel
          title="Karne şu an yüklenemedi"
          message="Biraz sonra yeniden dene."
          onRetry={() => setReloadKey((key) => key + 1)}
        />
      </>
    );
  } else {
    heading = <KarneHeadingSkeleton />;
    body = (
      <>
        {role !== 'Sales' && <TargetBandSkeleton />}
        <BodySkeleton />
        <KarneV2Row loading withCashFlow={role !== 'Sales'} />
      </>
    );
  }

  const greeting = welcome === null ? null : welcomeBanner(welcome);
  return (
    <>
      {greeting !== null && (
        <div className="alert ok karne-welcome" role="status">
          <b>{greeting.title}</b> {greeting.body}
        </div>
      )}
      {heading}
      <PeriodChip value={period} onChange={setPeriod} />
      {body}
    </>
  );
}
