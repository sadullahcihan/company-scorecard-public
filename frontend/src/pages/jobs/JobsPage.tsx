import { useEffect, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { JOB_PAGE_SIZE, listJobs } from '../../api/jobs';
import { listResponsibles } from '../../api/quotes';
import type { JobCollectionFilter, JobFilterStatus, JobList, PersonRef } from '../../api/types';
import { isSales } from '../../auth/roles';
import { useMe } from '../../me/MeContext';
import { navigate } from '../../router/router';
import { ROUTES } from '../../router/routes';
import { EmptyPanel } from '../../ui/EmptyPanel';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { formatMoneyShort } from '../../ui/format';
import { JobFilters } from './JobFilters';
import { JobTable } from './JobTable';
import { JobTotals } from './JobTotals';
import './jobs.css';
import { useDebouncedSearch } from '../../hooks/useDebouncedSearch';

type ListState =
  { readonly status: 'loading' } | { readonly status: 'error' } | { readonly status: 'ready'; readonly list: JobList };

const TITLES: Readonly<Record<JobFilterStatus, string>> = {
  open: 'Açık işler',
  closed: 'Kapalı işler',
  all: 'Tüm işler',
};

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

/** İşler ve Gelir — the jobs with contract, invoiced, collected and overdue figures (spec 0009). */
export function JobsPage() {
  const { state: meState } = useMe();
  const role = meState.status === 'ready' ? meState.me.role : null;
  const sales = isSales(role);
  const [status, setStatus] = useState<JobFilterStatus>('open');
  const [responsibleId, setResponsibleId] = useState('');
  const [collection, setCollection] = useState<JobCollectionFilter>('all');
  const [searchText, setSearchText] = useState('');
  const [search, setSearch] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const [reloadKey, setReloadKey] = useState(0);
  const [listState, setListState] = useState<ListState>({ status: 'loading' });
  const [responsibles, setResponsibles] = useState<readonly PersonRef[]>([]);

  useEffect(() => {
    if (role === null || sales) return;
    const controller = new AbortController();
    listResponsibles(controller.signal).then(setResponsibles, () => undefined);
    return () => controller.abort();
  }, [role, sales]);

  useDebouncedSearch(searchText, search, setSearch, () => setPageIndex(0));

  useEffect(() => {
    const controller = new AbortController();
    setListState({ status: 'loading' });
    listJobs({ status, responsibleId, collection, search, pageIndex }, controller.signal).then(
      (list) => setListState({ status: 'ready', list }),
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setListState({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [status, responsibleId, collection, search, pageIndex, reloadKey]);

  const defaultFilters = status === 'open' && responsibleId === '' && collection === 'all' && search === '';
  const clearFilters = () => {
    setStatus('open');
    setResponsibleId('');
    setCollection('all');
    setSearchText('');
    setSearch('');
    setPageIndex(0);
  };

  const ready = listState.status === 'ready' ? listState.list : null;
  const noRows = ready !== null && ready.count === 0;
  const showEmpty = noRows && defaultFilters;
  const loading = listState.status === 'loading';

  return (
    <>
      {loading ? (
        <>
          <span className="sr-only" role="status">
            İşler yükleniyor
          </span>
          <div className="sk" style={{ width: 340, height: 30 }} />
          <div className="sk" style={{ width: 220 }} />
        </>
      ) : (
        <>
          <h1 className="page-title">
            {TITLES[status]}
            {ready !== null && !showEmpty && ` — ${formatMoneyShort(noRows ? 0 : ready.totals.contractAmount)}`}
          </h1>
          <p className="psub">{ready !== null && !showEmpty ? `${ready.count} iş · ` : ''}Tüm tutarlar KDV hariç</p>
        </>
      )}

      {!showEmpty && !noRows && listState.status !== 'error' && (
        <JobTotals totals={ready?.totals ?? null} loading={loading} />
      )}

      <JobFilters
        status={status}
        responsibleId={responsibleId}
        collection={collection}
        searchText={searchText}
        responsibles={responsibles}
        showResponsible={!sales}
        onStatus={(value) => {
          setStatus(value);
          setPageIndex(0);
        }}
        onResponsible={(value) => {
          setResponsibleId(value);
          setPageIndex(0);
        }}
        onCollection={(value) => {
          setCollection(value);
          setPageIndex(0);
        }}
        onSearch={setSearchText}
      />

      {listState.status === 'error' && (
        <ErrorPanel title="İşler şu an yüklenemedi" onRetry={() => setReloadKey((key) => key + 1)} />
      )}

      {showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          secondaryAction
          title="Henüz iş yok"
          action={{ label: "Teklif Hattı'na git", onClick: () => navigate(ROUTES.quotes) }}
        >
          Bir teklif kazanıldı olarak kapatıldığında iş otomatik açılır. Önce Teklif Hattı&apos;ndan bir teklifi
          sonuçlandır.
        </EmptyPanel>
      )}

      {noRows && !showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          secondaryAction
          title="Bu filtreyle iş bulunamadı"
          action={{ label: 'Filtreleri temizle', onClick: clearFilters }}
        >
          Filtreleri değiştir ya da temizle.
        </EmptyPanel>
      )}

      {(loading || (ready !== null && !noRows)) && (
        <>
          <JobTable
            rows={ready?.items ?? []}
            loading={loading}
            onOpen={(job) => navigate(`${ROUTES.jobs}/${job.number}`)}
          />
          {ready !== null && ready.count > JOB_PAGE_SIZE && (
            <nav className="pager" aria-label="Sayfalama">
              <span>
                {ready.index * ready.size + 1}–{ready.index * ready.size + ready.items.length} / {ready.count}
              </span>
              <button
                className="btn btn-auto btn-sm btn-ghost"
                type="button"
                disabled={!ready.hasPrevious}
                onClick={() => setPageIndex((index) => index - 1)}
              >
                Önceki
              </button>
              <button
                className="btn btn-auto btn-sm btn-ghost"
                type="button"
                disabled={!ready.hasNext}
                onClick={() => setPageIndex((index) => index + 1)}
              >
                Sonraki
              </button>
            </nav>
          )}
        </>
      )}
    </>
  );
}
