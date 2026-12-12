import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import { ApiError, SessionExpiredError } from '../api/client';
import { getTargets } from '../api/targets';
import type { TargetYear } from '../api/types';
import { RolePill } from '../components/RolePill';
import { StateCard } from '../components/StateCard';
import { useMe } from '../me/MeContext';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { BarChart, type ChartMonth } from '../ui/BarChart';
import { ErrorPanel } from '../ui/ErrorPanel';
import { FormBanner } from './settings/FormBanner';
import { TargetEditForm } from './targets/TargetEditForm';
import { TargetFigures, TargetFiguresSkeleton } from './targets/TargetFigures';
import { TargetHistory } from './targets/TargetHistory';
import { TargetNote } from './targets/TargetNote';
import { TargetTable } from './targets/TargetTable';
import {
  MONTH_NAMES,
  MONTH_SHORT,
  NO_PERMISSION_TEXT,
  READ_ONLY_LINE,
  SUBTITLE_NO_YEAR,
  monthList,
  monthName,
  pageSubtitle,
} from './targets/targetsLabels';
import { YearChip } from './targets/YearChip';
import './targets/targets.css';

type LoadState =
  | { readonly status: 'loading' }
  | { readonly status: 'error'; readonly httpStatus: number }
  | { readonly status: 'ready'; readonly data: TargetYear };

type Saved = { readonly year: number; readonly changedMonths: readonly number[] };

function NoPermission({ role }: { role: string | null }) {
  return (
    <StateCard
      icon="🔒"
      tone="slate"
      title="Bu sayfayı görüntüleme yetkin yok"
      headingLevel={1}
      action={
        <button className="btn btn-auto btn-sm" type="button" onClick={() => navigate(ROUTES.karne)}>
          Karne&apos;ye dön
        </button>
      }
    >
      {NO_PERMISSION_TEXT}
      {role !== null && (
        <>
          {' Rolün: '}
          <RolePill role={role} />
        </>
      )}
    </StateCard>
  );
}

function chartMonths(data: TargetYear): ChartMonth[] {
  return data.months.map((month) => ({
    label: MONTH_SHORT[month.month - 1] ?? String(month.month),
    name: MONTH_NAMES[month.month - 1] ?? String(month.month),
    target: month.target,
    actual: month.collected,
  }));
}

function Toolbar({
  years,
  year,
  onYear,
  action,
}: {
  years: readonly number[] | null;
  year: number | null;
  onYear: (year: number) => void;
  action: ReactNode;
}) {
  return (
    <div className="fbar">
      <div className="chips">
        {years !== null && year !== null && <YearChip years={years} value={year} onChange={onYear} />}
      </div>
      {action}
    </div>
  );
}

const editButton = (onClick: () => void, disabled = false) => (
  <button className="btn btn-auto btn-sm" type="button" disabled={disabled} onClick={onClick}>
    Hedefleri düzenle
  </button>
);

/**
 * Hedefler (spec 0016): monthly collected-revenue targets of one calendar year beside the year's and last year's Tahsil edilen, the
 * change history and, for the Owner, the edit form. Every figure comes from the server; the page formats. Sales has no access.
 */
export function TargetsPage() {
  const { state: meState, reload: reloadMe } = useMe();
  const role = meState.status === 'ready' ? meState.me.role : null;
  const timeZone = meState.status === 'ready' ? meState.me.organization.timeZone : undefined;
  // The year asked for ('current' until the first answer names it) and the year shown.
  const [requested, setRequested] = useState<number | 'current'>('current');
  const [year, setYear] = useState<number | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [load, setLoad] = useState<LoadState>({ status: 'loading' });
  const [editing, setEditing] = useState(false);
  const [formKey, setFormKey] = useState(0);
  const [saved, setSaved] = useState<Saved | null>(null);
  const years = useRef<readonly number[] | null>(null);
  const savedBanner = useRef<HTMLDivElement>(null);

  const sales = role === 'Sales';

  useEffect(() => {
    if (sales || meState.status !== 'ready') return;
    const controller = new AbortController();
    setLoad({ status: 'loading' });
    getTargets(requested, controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return;
        years.current = data.years;
        setYear(data.year);
        setLoad({ status: 'ready', data });
      },
      (error: unknown) => {
        if (controller.signal.aborted || error instanceof SessionExpiredError) return;
        setLoad({ status: 'error', httpStatus: error instanceof ApiError ? error.status : 0 });
      },
    );
    return () => controller.abort();
  }, [requested, attempt, sales, meState.status]);

  useEffect(() => {
    if (saved !== null) savedBanner.current?.focus();
  }, [saved]);

  const chooseYear = useCallback((next: number) => {
    setEditing(false);
    setSaved(null);
    setYear(next);
    setRequested(next);
  }, []);

  const reloadCurrent = useCallback(() => {
    if (year === null) return;
    getTargets(year).then(
      (data) => {
        setLoad({ status: 'ready', data });
        setFormKey((key) => key + 1);
      },
      (error: unknown) => {
        if (error instanceof SessionExpiredError) return;
        setEditing(false);
        setLoad({ status: 'error', httpStatus: error instanceof ApiError ? error.status : 0 });
      },
    );
  }, [year]);

  if (meState.status === 'loading') return <TargetsSkeleton years={null} year={null} />;
  if (meState.status === 'error') {
    return meState.httpStatus === 403 ? (
      <NoPermission role={null} />
    ) : (
      <LoadError years={null} year={null} onYear={chooseYear} onRetry={reloadMe} />
    );
  }
  if (sales) return <NoPermission role={role} />;

  if (load.status === 'loading') return <TargetsSkeleton years={years.current} year={year} />;
  if (load.status === 'error') {
    if (load.httpStatus === 403) return <NoPermission role={role} />;
    return <LoadError years={years.current} year={year} onYear={chooseYear} onRetry={() => setAttempt((n) => n + 1)} />;
  }

  const { data } = load;
  const heading = (
    <>
      <h1 className="page-title">Hedefler — {data.year}</h1>
      <p className="psub">{pageSubtitle(data.year)}</p>
    </>
  );

  if (editing) {
    return (
      <>
        {heading}
        <Toolbar years={data.years} year={data.year} onYear={chooseYear} action={null} />
        <div className="two2">
          <TargetEditForm
            key={formKey}
            data={data}
            onCancel={() => setEditing(false)}
            onReload={reloadCurrent}
            onSaved={(result) => {
              setLoad({ status: 'ready', data: result });
              setEditing(false);
              setSaved({ year: result.year, changedMonths: result.changedMonths });
            }}
          />
          <div>
            <TargetHistory year={data.year} history={data.history} timeZone={timeZone} />
            <TargetNote />
          </div>
        </div>
      </>
    );
  }

  const startEditing = () => {
    setSaved(null);
    setFormKey((key) => key + 1);
    setEditing(true);
  };
  const action = data.canEdit ? (
    data.monthsWithTarget > 0 ? (
      editButton(startEditing)
    ) : null
  ) : (
    <span className="small t-readonly">{READ_ONLY_LINE}</span>
  );
  const savedHere = saved !== null && saved.year === data.year ? saved : null;
  const running = data.months.find((month) => month.inProgress);

  return (
    <>
      {heading}
      <Toolbar years={data.years} year={data.year} onYear={chooseYear} action={action} />
      {savedHere !== null &&
        (savedHere.changedMonths.length === 0 ? (
          <FormBanner ref={savedBanner} variant="ok" title="Değişiklik yok.">
            Hiçbir ay değişmediği için kayıt yapılmadı.
          </FormBanner>
        ) : (
          <FormBanner ref={savedBanner} variant="ok" title={`${data.year} hedefleri kaydedildi.`}>
            {savedHere.changedMonths.length} ay değişti: {monthList(savedHere.changedMonths)}. Değişiklik olay kaydına
            yazıldı.
          </FormBanner>
        ))}
      {data.monthsWithTarget === 0 ? (
        <div className="card wide">
          <h2>{data.year} için hedef girilmedi</h2>
          <p>
            Aylık tahsilat hedeflerini gir; Karne&apos;deki &quot;Hedefe göre durum&quot; bu hedeflerle dolar. Geçen
            yılın ({data.year - 1}) aylık tahsilatı giriş ekranında yanında görünür.
          </p>
          {data.canEdit ? (
            <button className="btn btn-auto" type="button" onClick={startEditing}>
              Hedefleri gir
            </button>
          ) : (
            <p className="small">Hedefleri kurum sahibi girer.</p>
          )}
        </div>
      ) : (
        <>
          <TargetFigures data={data} />
          <div className="two2">
            <div>
              <TargetTable data={data} />
              <div className="mt">
                <BarChart
                  title={`Hedef ve tahsil edilen — ${data.year}, aylık`}
                  months={chartMonths(data)}
                  actualLabel="Tahsil edilen"
                  footnote={running ? `${monthName(running.month)} devam ediyor · KDV hariç` : 'KDV hariç'}
                  empty={{
                    title: 'Bu yıl hedef ve tahsilat yok',
                    message: 'Hedef girildiğinde ya da tahsilat kaydedildiğinde grafik dolar.',
                  }}
                />
              </div>
            </div>
            <div>
              <TargetHistory
                year={data.year}
                history={data.history}
                timeZone={timeZone}
                newestIsNew={savedHere !== null && savedHere.changedMonths.length > 0}
              />
              <TargetNote />
            </div>
          </div>
        </>
      )}
    </>
  );
}

function TargetsSkeleton({ years, year }: { years: readonly number[] | null; year: number | null }) {
  return (
    <div aria-busy="true">
      <div className="sk t-sk-title" />
      <div className="sk t-sk-range" />
      <Toolbar years={years} year={year} onYear={() => undefined} action={editButton(() => undefined, true)} />
      <span className="sr-only" role="status">
        Hedefler yükleniyor
      </span>
      <TargetFiguresSkeleton year={year} />
      <div className="two2">
        <div className="card t-sk-panel">
          {Array.from({ length: 10 }, (_, index) => (
            <div key={index} className="sk" />
          ))}
        </div>
        <div className="card t-sk-panel">
          {[0, 1, 2].map((key) => (
            <div key={key} className="sk" />
          ))}
        </div>
      </div>
    </div>
  );
}

function LoadError({
  years,
  year,
  onYear,
  onRetry,
}: {
  years: readonly number[] | null;
  year: number | null;
  onYear: (year: number) => void;
  onRetry: () => void;
}) {
  return (
    <>
      <h1 className="page-title">Hedefler</h1>
      <p className="psub">{SUBTITLE_NO_YEAR}</p>
      <Toolbar years={years} year={year} onYear={onYear} action={editButton(() => undefined, true)} />
      <ErrorPanel title="Hedefler şu an yüklenemedi" message="Biraz sonra yeniden dene." onRetry={onRetry} />
    </>
  );
}
