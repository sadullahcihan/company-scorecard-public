import { useEffect, useRef, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { QUOTE_PAGE_SIZE, getQuote, listQuotes, listResponsibles, sendQuote } from '../../api/quotes';
import type { CloseOutcome, PersonRef, QuoteDetail, QuoteFilterStatus, QuoteList } from '../../api/types';
import { canWriteQuotes } from '../../auth/roles';
import { useMe } from '../../me/MeContext';
import { EmptyPanel } from '../../ui/EmptyPanel';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { FilterBar } from '../../ui/FilterBar';
import { FilterChip } from '../../ui/FilterChip';
import { formatMoneyShort } from '../../ui/format';
import { CloseQuoteDialog } from './CloseQuoteDialog';
import { ConflictDialog } from './ConflictDialog';
import { toFormProblem } from './formErrors';
import { QuoteActions } from './QuoteActions';
import { QuoteFormDialog } from './QuoteFormDialog';
import { QuoteSidePanel, type DetailState } from './QuoteSidePanel';
import { QuoteTable } from './QuoteTable';
import { RevisionDialog } from './RevisionDialog';
import './quotes.css';
import { useDebouncedSearch } from '../../hooks/useDebouncedSearch';

type ListState =
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'ready'; readonly list: QuoteList };

const STATUS_OPTIONS = [
  { value: 'open', label: 'Açık' },
  { value: 'closed', label: 'Kapanan' },
  { value: 'all', label: 'Tümü' },
];

const TITLES: Readonly<Record<QuoteFilterStatus, string>> = {
  open: 'Açık teklifler',
  closed: 'Kapanan teklifler',
  all: 'Tüm teklifler',
};

type DialogState =
  | { readonly kind: 'new' }
  | { readonly kind: 'edit' }
  | { readonly kind: 'revision' }
  | { readonly kind: 'close'; readonly outcome: CloseOutcome }
  | { readonly kind: 'conflict' };

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

/** Teklif Hattı — the open pipeline with the selected quote's revision chain (spec 0006). */
export function QuotePipelinePage() {
  const { state: meState } = useMe();
  const me = meState.status === 'ready' ? meState.me : null;
  const canWrite = canWriteQuotes(me?.role);
  const [status, setStatus] = useState<QuoteFilterStatus>('open');
  const [responsibleId, setResponsibleId] = useState('');
  const [searchText, setSearchText] = useState('');
  const [search, setSearch] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const [reloadKey, setReloadKey] = useState(0);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [pinnedId, setPinnedId] = useState<string | null>(null);
  const [dialog, setDialog] = useState<DialogState | null>(null);
  const [sending, setSending] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const silentRefresh = useRef(false);
  const [listState, setListState] = useState<ListState>({ status: 'loading' });
  const [detail, setDetail] = useState<DetailState>({ status: 'idle' });
  const [detailKey, setDetailKey] = useState(0);
  const [responsibles, setResponsibles] = useState<readonly PersonRef[]>([]);
  const loadedDetailId = useRef<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    listResponsibles(controller.signal).then(setResponsibles, () => undefined);
    return () => controller.abort();
  }, []);

  useDebouncedSearch(searchText, search, setSearch, () => setPageIndex(0));

  useEffect(() => {
    const controller = new AbortController();
    // After a write the table stays on screen while the list reloads (no skeleton flash).
    if (!silentRefresh.current) setListState({ status: 'loading' });
    silentRefresh.current = false;
    listQuotes({ status, responsibleId, search, pageIndex }, controller.signal).then(
      (list) => {
        setPinnedId(null);
        setListState({ status: 'ready', list });
      },
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setListState({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [status, responsibleId, search, pageIndex, reloadKey]);

  const items = listState.status === 'ready' ? listState.list.items : [];
  // The selection follows the list: a quote that left it (filter, closed) hands over to the first row.
  const effectiveId = items.some((quote) => quote.id === selectedId) ? selectedId : (pinnedId ?? items[0]?.id ?? null);

  useEffect(() => {
    if (effectiveId === null) {
      loadedDetailId.current = null;
      setDetail({ status: 'idle' });
      return;
    }
    if (loadedDetailId.current === effectiveId) return;
    const controller = new AbortController();
    setDetail({ status: 'loading' });
    getQuote(effectiveId, controller.signal).then(
      (quote) => {
        loadedDetailId.current = effectiveId;
        setDetail({ status: 'ready', quote });
      },
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setDetail({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [effectiveId, detailKey]);

  useEffect(() => setActionError(null), [effectiveId]);

  /** A write succeeded: show its answer at once, select it, reload the list quietly. */
  const applyWrite = (quote: QuoteDetail, options: { clearFilters?: boolean } = {}) => {
    loadedDetailId.current = quote.id;
    setDetail({ status: 'ready', quote });
    setSelectedId(quote.id);
    setPinnedId(quote.id);
    setDialog(null);
    silentRefresh.current = true;
    if (options.clearFilters) clearFilters();
    setReloadKey((key) => key + 1);
  };

  const refreshAfterConflict = () => {
    setDialog(null);
    loadedDetailId.current = null;
    setDetailKey((key) => key + 1);
    silentRefresh.current = true;
    setReloadKey((key) => key + 1);
  };

  const send = async (quote: QuoteDetail) => {
    setSending(true);
    setActionError(null);
    try {
      applyWrite(await sendQuote(quote.id, quote.version));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const problem = toFormProblem(error, []);
      if (problem.conflict) setDialog({ kind: 'conflict' });
      else setActionError(problem.summary);
    } finally {
      setSending(false);
    }
  };

  const retryDetail = () => {
    loadedDetailId.current = null;
    setDetailKey((key) => key + 1);
  };

  const defaultFilters = status === 'open' && responsibleId === '' && search === '';
  const clearFilters = () => {
    setStatus('open');
    setResponsibleId('');
    setSearchText('');
    setSearch('');
    setPageIndex(0);
  };
  const changeStatus = (value: string) => {
    setStatus(value as QuoteFilterStatus);
    setPageIndex(0);
  };
  const changeResponsible = (value: string) => {
    setResponsibleId(value);
    setPageIndex(0);
  };

  const ready = listState.status === 'ready' ? listState.list : null;
  const noRows = ready !== null && ready.count === 0;
  const showEmpty = noRows && defaultFilters;

  let heading = TITLES[status];
  let subtitle = 'Tüm tutarlar KDV hariç';
  if (ready !== null && !showEmpty) {
    heading = `${TITLES[status]} — ${formatMoneyShort(ready.totalAmount)}`;
    const noun = status === 'open' && responsibleId === '' && search === '' ? 'açık teklif' : 'teklif';
    subtitle = `${ready.count} ${noun} · Tüm tutarlar KDV hariç`;
  }

  return (
    <>
      {listState.status === 'loading' ? (
        <>
          <span className="sr-only" role="status">
            Teklifler yükleniyor
          </span>
          <div className="sk" style={{ width: 340, height: 30 }} />
          <div className="sk" style={{ width: 220 }} />
        </>
      ) : (
        <>
          <h1 className="page-title">{heading}</h1>
          <p className="psub">{subtitle}</p>
        </>
      )}

      <FilterBar
        action={canWrite ? { label: '+ Yeni Teklif', onClick: () => setDialog({ kind: 'new' }) } : undefined}
        search={{
          label: 'Ara',
          value: searchText,
          onChange: setSearchText,
          placeholder: 'Teklif, no veya müşteri ara',
        }}
      >
        <FilterChip label="Durum" options={STATUS_OPTIONS} value={status} onChange={changeStatus} />
        <FilterChip
          label="Sorumlu"
          options={[{ value: '', label: 'Tümü' }, ...responsibles.map((p) => ({ value: p.id, label: p.fullName }))]}
          value={responsibleId}
          onChange={changeResponsible}
        />
      </FilterBar>

      {listState.status === 'error' && (
        <ErrorPanel title="Teklifler şu an yüklenemedi" onRetry={() => setReloadKey((key) => key + 1)} />
      )}

      {showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          title="Henüz teklif yok"
          action={canWrite ? { label: '+ Yeni Teklif', onClick: () => setDialog({ kind: 'new' }) } : undefined}
        >
          {canWrite
            ? 'İlk teklifini aç; müşteriyi aynı formdan ekleyebilirsin.'
            : 'Satış ekibi teklif açınca burada görünür.'}
        </EmptyPanel>
      )}

      {noRows && !showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          secondaryAction
          title="Bu filtreyle teklif bulunamadı"
          action={{ label: 'Filtreleri temizle', onClick: clearFilters }}
        >
          Filtreleri değiştir ya da temizle.
        </EmptyPanel>
      )}

      {(listState.status === 'loading' || (ready !== null && !noRows)) && (
        <div className="two">
          <div>
            <QuoteTable
              rows={items}
              loading={listState.status === 'loading'}
              selectedId={effectiveId}
              onSelect={(quote) => setSelectedId(quote.id)}
            />
            {ready !== null && ready.count > QUOTE_PAGE_SIZE && (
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
          </div>
          {listState.status === 'loading' ? (
            <aside aria-hidden="true">
              <div className="card side pad">
                {[0, 1, 2].map((key) => (
                  <div key={key} className="sk" />
                ))}
              </div>
            </aside>
          ) : (
            <QuoteSidePanel
              state={detail}
              onRetry={retryDetail}
              actions={
                canWrite && detail.status === 'ready' ? (
                  <QuoteActions
                    quote={detail.quote}
                    busy={sending}
                    error={actionError}
                    onEdit={() => setDialog({ kind: 'edit' })}
                    onSend={() => void send(detail.quote)}
                    onRevise={() => setDialog({ kind: 'revision' })}
                    onClose={(outcome) => setDialog({ kind: 'close', outcome })}
                  />
                ) : undefined
              }
            />
          )}
        </div>
      )}

      {dialog?.kind === 'new' && (
        <QuoteFormDialog
          responsibleName={me?.userName ?? ''}
          onClose={() => setDialog(null)}
          onSaved={(quote) => applyWrite(quote, { clearFilters: true })}
          onConflict={() => setDialog({ kind: 'conflict' })}
        />
      )}
      {dialog?.kind === 'edit' && detail.status === 'ready' && (
        <QuoteFormDialog
          draft={detail.quote}
          responsibleName={me?.userName ?? ''}
          onClose={() => setDialog(null)}
          onSaved={applyWrite}
          onConflict={() => setDialog({ kind: 'conflict' })}
        />
      )}
      {dialog?.kind === 'revision' && detail.status === 'ready' && (
        <RevisionDialog
          quote={detail.quote}
          onClose={() => setDialog(null)}
          onSaved={applyWrite}
          onConflict={() => setDialog({ kind: 'conflict' })}
        />
      )}
      {dialog?.kind === 'close' && detail.status === 'ready' && (
        <CloseQuoteDialog
          quote={detail.quote}
          outcome={dialog.outcome}
          onClose={() => setDialog(null)}
          onSaved={applyWrite}
          onConflict={() => setDialog({ kind: 'conflict' })}
        />
      )}
      {dialog?.kind === 'conflict' && <ConflictDialog onRefresh={refreshAfterConflict} />}
    </>
  );
}
