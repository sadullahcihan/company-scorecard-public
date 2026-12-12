import { useEffect, useRef, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import {
  EXPENSE_PAGE_SIZE,
  deleteExpense,
  listExpenseCategories,
  listExpenseJobs,
  listExpenses,
} from '../../api/expenses';
import type {
  ExpenseCategory,
  ExpenseItem,
  ExpenseJobRef,
  ExpenseList,
  ExpensePaymentFilter,
  ExpensePeriodKey,
} from '../../api/types';
import { canWriteExpenses } from '../../auth/roles';
import { useMe } from '../../me/MeContext';
import { ConfirmDialog } from '../../ui/ConfirmDialog';
import { EmptyPanel } from '../../ui/EmptyPanel';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { FilterBar } from '../../ui/FilterBar';
import { FilterChip } from '../../ui/FilterChip';
import { NoteCard } from '../../ui/NoteCard';
import '../quotes/quotes.css';
import { CategoriesDialog } from './CategoriesDialog';
import { CategoryCard } from './CategoryCard';
import { ExpenseActions } from './ExpenseActions';
import { ExpenseConflictDialog } from './ExpenseConflictDialog';
import { ExpenseFormDialog } from './ExpenseFormDialog';
import { ExpenseHeading, ExpenseHeadingSkeleton } from './ExpenseHeading';
import { ExpenseSidePanel } from './ExpenseSidePanel';
import { ExpenseTable } from './ExpenseTable';
import { expenseDateInputValue, formatExpenseMoney, formatJobNumber } from './expenseFormat';
import { toExpenseProblem } from './expenseProblem';
import {
  DEFAULT_PERIOD,
  GENERAL_JOB,
  PAYMENT_OPTIONS,
  PERIOD_OPTIONS,
  expenseTitle,
  paymentLabel,
} from './expenseLabels';
import { MarkPaidDialog } from './MarkPaidDialog';
import { SummaryStrip, SummaryStripSkeleton } from './SummaryStrip';
import { formatDate } from '../../ui/format';
import './expenses.css';
import { useDebouncedSearch } from '../../hooks/useDebouncedSearch';

type ListState =
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'ready'; readonly list: ExpenseList };

type DialogState =
  | { readonly kind: 'new' }
  | { readonly kind: 'edit' }
  | { readonly kind: 'pay' }
  | { readonly kind: 'delete' }
  | { readonly kind: 'conflict' }
  | { readonly kind: 'categories' };

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

/**
 * Giderler — the expense list with the period, category, payment and job filters, the summary strip, the
 * category totals and the selected expense's panel (spec 0010). Every figure comes from one request; this page only formats.
 */
export function ExpensesPage() {
  const { state: meState } = useMe();
  const me = meState.status === 'ready' ? meState.me : null;
  const isSales = me?.role === 'Sales';
  const canWrite = canWriteExpenses(me?.role);
  const [period, setPeriod] = useState<ExpensePeriodKey>(DEFAULT_PERIOD);
  const [categoryId, setCategoryId] = useState('');
  const [payment, setPayment] = useState<ExpensePaymentFilter>('all');
  const [jobId, setJobId] = useState('');
  const [searchText, setSearchText] = useState('');
  const [search, setSearch] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const [reloadKey, setReloadKey] = useState(0);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [listState, setListState] = useState<ListState>({ status: 'loading' });
  const [categories, setCategories] = useState<readonly ExpenseCategory[]>([]);
  const [jobs, setJobs] = useState<readonly ExpenseJobRef[]>([]);
  const [dialog, setDialog] = useState<DialogState | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const silentRefresh = useRef(false);
  // The heading of the last answer, so an error keeps naming what was on screen.
  const lastList = useRef<ExpenseList | null>(null);

  const [categoriesKey, setCategoriesKey] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    listExpenseCategories(controller.signal).then(setCategories, () => undefined);
    return () => controller.abort();
  }, [categoriesKey]);
  useEffect(() => {
    const controller = new AbortController();
    listExpenseJobs(controller.signal).then(setJobs, () => undefined);
    return () => controller.abort();
  }, []);

  useDebouncedSearch(searchText, search, setSearch, () => setPageIndex(0));

  useEffect(() => {
    const controller = new AbortController();
    // After a write the table stays on screen while the list reloads (no skeleton flash).
    if (!silentRefresh.current) setListState({ status: 'loading' });
    silentRefresh.current = false;
    listExpenses({ period, categoryId, payment, jobId, search, pageIndex }, controller.signal).then(
      (list) => {
        lastList.current = list;
        setListState({ status: 'ready', list });
      },
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setListState({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [period, categoryId, payment, jobId, search, pageIndex, reloadKey]);

  const ready = listState.status === 'ready' ? listState.list : null;
  const items: readonly ExpenseItem[] = ready?.items ?? [];
  const selected = items.find((expense) => expense.id === selectedId) ?? items[0] ?? null;

  useEffect(() => setActionError(null), [selected?.id]);

  const timeZone = me?.organization.timeZone ?? 'Europe/Istanbul';
  const today = expenseDateInputValue(new Date(), timeZone);

  /** A write succeeded: select its answer, close the dialog, reload the list quietly. */
  const applyWrite = (expense: ExpenseItem, options: { clearFilters?: boolean } = {}) => {
    setSelectedId(expense.id);
    setDialog(null);
    silentRefresh.current = true;
    if (options.clearFilters) clearFilters();
    setReloadKey((key) => key + 1);
  };

  const refreshAfterConflict = () => {
    setDialog(null);
    silentRefresh.current = true;
    setReloadKey((key) => key + 1);
  };

  const categoriesChanged = () => {
    setCategoriesKey((key) => key + 1);
    silentRefresh.current = true;
    setReloadKey((key) => key + 1);
  };

  const confirmDelete = async (expense: ExpenseItem) => {
    setDialog(null);
    try {
      await deleteExpense(expense.id, expense.version);
      silentRefresh.current = true;
      setReloadKey((key) => key + 1);
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const problem = toExpenseProblem(error, []);
      if (problem.conflict) setDialog({ kind: 'conflict' });
      else setActionError(problem.summary);
    }
  };

  const defaultFilters =
    period === DEFAULT_PERIOD && categoryId === '' && payment === 'all' && jobId === '' && search === '';
  const clearFilters = () => {
    setPeriod(DEFAULT_PERIOD);
    setCategoryId('');
    setPayment('all');
    setJobId('');
    setSearchText('');
    setSearch('');
    setPageIndex(0);
  };
  const changing =
    <T,>(setter: (value: T) => void) =>
    (value: T) => {
      setter(value);
      setPageIndex(0);
    };

  const noRows = ready !== null && ready.totals.count === 0;
  const showEmpty = noRows && defaultFilters;

  let heading;
  if (ready !== null) {
    heading = (
      <ExpenseHeading
        label={ready.period.label}
        from={ready.period.from}
        to={ready.period.to}
        count={showEmpty ? undefined : ready.totals.count}
      />
    );
  } else if (listState.status === 'error') {
    heading = <ExpenseHeading />;
  } else {
    heading = <ExpenseHeadingSkeleton />;
  }

  const jobOptions = [
    { value: '', label: isSales ? 'Tümü (işlerim)' : 'Tümü' },
    ...(isSales ? [] : [{ value: GENERAL_JOB, label: 'Genel' }]),
    ...jobs.map((job) => ({ value: job.id, label: `${formatJobNumber(job.number)} · ${job.title}` })),
  ];

  return (
    <>
      {heading}
      {listState.status === 'loading' && (
        <span className="sr-only" role="status">
          Giderler yükleniyor
        </span>
      )}

      {listState.status === 'loading' && <SummaryStripSkeleton />}
      {ready !== null && !noRows && <SummaryStrip totals={ready.totals} />}

      <FilterBar
        action={canWrite ? { label: '+ Yeni Gider', onClick: () => setDialog({ kind: 'new' }) } : undefined}
        search={{
          label: 'Ara',
          value: searchText,
          onChange: setSearchText,
          placeholder: 'Ara: not, tedarikçi, kategori',
        }}
      >
        <FilterChip
          label="Dönem"
          options={[...PERIOD_OPTIONS]}
          value={period}
          onChange={changing((value) => setPeriod(value as ExpensePeriodKey))}
        />
        <FilterChip
          label="Kategori"
          options={[{ value: '', label: 'Tümü' }, ...categories.map((c) => ({ value: c.id, label: c.name }))]}
          value={categoryId}
          onChange={changing(setCategoryId)}
        />
        <FilterChip
          label="Ödeme"
          options={[...PAYMENT_OPTIONS]}
          value={payment}
          onChange={changing((value) => setPayment(value as ExpensePaymentFilter))}
        />
        <FilterChip label="İş" options={jobOptions} value={jobId} onChange={changing(setJobId)} />
      </FilterBar>

      {listState.status === 'error' && (
        <ErrorPanel title="Giderler şu an yüklenemedi" onRetry={() => setReloadKey((key) => key + 1)} />
      )}

      {showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          title={canWrite ? 'Henüz gider yok' : 'Henüz gider kaydı yok'}
          action={canWrite ? { label: '+ Yeni Gider', onClick: () => setDialog({ kind: 'new' }) } : undefined}
        >
          {canWrite
            ? 'İlk giderini ekle. İşe bağladığın gider o işin maliyeti olur; bağlamadığın gider genel gider sayılır.'
            : 'Gider kayıtlarını Sahip ve Finans rolleri ekler.'}
        </EmptyPanel>
      )}

      {noRows && !showEmpty && (
        <EmptyPanel
          icon={null}
          wide
          secondaryAction
          title="Bu filtreyle gider bulunamadı"
          action={{ label: 'Filtreleri temizle', onClick: clearFilters }}
        >
          Filtreleri değiştir ya da temizle.
        </EmptyPanel>
      )}

      {(listState.status === 'loading' || (ready !== null && !noRows)) && (
        <div className="x-two">
          <div>
            <ExpenseTable
              rows={items}
              period={ready?.period.key ?? period}
              loading={listState.status === 'loading'}
              selectedId={selected?.id ?? null}
              onSelect={(expense) => setSelectedId(expense.id)}
            />
            {ready !== null && ready.count > EXPENSE_PAGE_SIZE && (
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
          {ready === null ? (
            <aside aria-hidden="true">
              <div className="card side pad">
                {[0, 1, 2, 3].map((key) => (
                  <div key={key} className="sk" />
                ))}
              </div>
            </aside>
          ) : (
            <div>
              <CategoryCard
                totals={ready.totals}
                onManage={canWrite ? () => setDialog({ kind: 'categories' }) : undefined}
              />
              {isSales && (
                <NoteCard title="Kapsam:">
                  Yalnızca sorumlu olduğun işlere bağlı giderleri görürsün. Genel giderler ve diğer işlerin giderleri
                  gösterilmez; toplamlar da yalnız bu giderleri kapsar.
                </NoteCard>
              )}
              {selected !== null && (
                <ExpenseSidePanel
                  expense={selected}
                  actions={
                    canWrite ? (
                      <ExpenseActions
                        expense={selected}
                        error={actionError}
                        onEdit={() => setDialog({ kind: 'edit' })}
                        onPay={() => setDialog({ kind: 'pay' })}
                      />
                    ) : undefined
                  }
                />
              )}
            </div>
          )}
        </div>
      )}

      {dialog?.kind === 'new' && (
        <ExpenseFormDialog
          categories={categories}
          jobs={jobs}
          today={today}
          onClose={() => setDialog(null)}
          onSaved={(expense) => applyWrite(expense, { clearFilters: true })}
          onConflict={() => setDialog({ kind: 'conflict' })}
          onManageCategories={() => setDialog({ kind: 'categories' })}
        />
      )}
      {dialog?.kind === 'edit' && selected !== null && (
        <ExpenseFormDialog
          expense={selected}
          categories={categories}
          jobs={jobs}
          today={today}
          onClose={() => setDialog(null)}
          onSaved={applyWrite}
          onConflict={() => setDialog({ kind: 'conflict' })}
          onDelete={() => setDialog({ kind: 'delete' })}
        />
      )}
      {dialog?.kind === 'pay' && selected !== null && (
        <MarkPaidDialog
          expense={selected}
          today={today}
          onClose={() => setDialog(null)}
          onSaved={applyWrite}
          onConflict={() => setDialog({ kind: 'conflict' })}
        />
      )}
      {dialog?.kind === 'delete' && selected !== null && (
        <ConfirmDialog
          open
          title="Bu gider silinsin mi?"
          summary={
            <div className="card x-delcard">
              <b>{expenseTitle(selected)}</b>
              <div className="small x-meta">
                <span className="x-meta-item">{formatDate(selected.expenseDate)} ·</span>{' '}
                <span className="x-meta-item">{selected.categoryName} ·</span>{' '}
                <span className="x-meta-item">
                  {selected.job === null ? 'Genel' : formatJobNumber(selected.job.number)} ·
                </span>{' '}
                <span className="x-meta-item">
                  <b>{formatExpenseMoney(selected.amount)}</b> ·
                </span>{' '}
                <span className="x-meta-item">{paymentLabel(selected).text === 'ÖDENDİ' ? 'Ödendi' : 'Ödenecek'}</span>
              </div>
            </div>
          }
          message="Silinen gider geri getirilemez ve toplamlardan çıkar. Silme olay kaydına yazılır."
          confirmLabel="Gideri sil"
          onConfirm={() => void confirmDelete(selected)}
          onCancel={() => setDialog(null)}
        />
      )}
      {dialog?.kind === 'conflict' && <ExpenseConflictDialog onRefresh={refreshAfterConflict} />}
      {dialog?.kind === 'categories' && (
        <CategoriesDialog categories={categories} onChanged={categoriesChanged} onClose={() => setDialog(null)} />
      )}
    </>
  );
}
