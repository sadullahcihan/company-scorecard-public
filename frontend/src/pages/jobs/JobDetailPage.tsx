import { useEffect, useState } from 'react';
import { ApiError, SessionExpiredError } from '../../api/client';
import { getJobByNumber } from '../../api/jobs';
import type { JobCollection, JobDetail, JobInvoice, JobPlanItem } from '../../api/types';
import { canWriteJobs } from '../../auth/roles';
import { useMe } from '../../me/MeContext';
import { navigate } from '../../router/router';
import { ROUTES } from '../../router/routes';
import { StateCard } from '../../components/StateCard';
import { Dialog } from '../../ui/Dialog';
import { EmptyPanel } from '../../ui/EmptyPanel';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { HeroCard } from '../../ui/HeroCard';
import { StatusPill } from '../../ui/StatusPill';
import { formatMoney } from '../../ui/format';
import { CancelDialog, type CancelTarget } from './CancelDialog';
import { CollectionDialog } from './CollectionDialog';
import { HistoryList } from './HistoryList';
import { InvoiceDialog } from './InvoiceDialog';
import { displayJobNumber } from './jobLabels';
import { PlanEditor } from './PlanEditor';
import { PlanTable, type PlanActions } from './PlanTable';
import { TermDialog } from './TermDialog';
import './jobs.css';

type DetailState =
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'notfound' }
  | { readonly status: 'ready'; readonly job: JobDetail };

type DialogState =
  | { readonly kind: 'invoice'; readonly item: JobPlanItem }
  | { readonly kind: 'collection'; readonly item: JobPlanItem; readonly invoice: JobInvoice }
  | { readonly kind: 'cancel'; readonly target: CancelTarget }
  | { readonly kind: 'term' };

function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

function goToList(): void {
  navigate(ROUTES.jobs);
}

function BackLink() {
  return (
    <a
      href={ROUTES.jobs}
      onClick={(event) => {
        event.preventDefault();
        goToList();
      }}
    >
      ← İşler ve Gelir
    </a>
  );
}

function ConflictDialog({ onRefresh }: { onRefresh: () => void }) {
  return (
    <Dialog
      open
      role="alertdialog"
      title="İş bu arada değişti"
      onClose={onRefresh}
      footer={
        <button className="btn btn-auto btn-sm" type="button" onClick={onRefresh}>
          İşi yenile
        </button>
      }
    >
      <div className="alert err" role="alert">
        Bu iş sen formu açtıktan sonra başka biri tarafından güncellendi. Değişikliğin kaydedilmedi.
      </div>
      <p className="small">İşi yenileyip değişikliğini yeniden yap.</p>
    </Dialog>
  );
}

/** One job: figures, plan, history (spec 0009). Loaded by its number (`/isler/IS-007`). */
export function JobDetailPage({ number }: { number: string }) {
  const { state: meState } = useMe();
  const me = meState.status === 'ready' ? meState.me : null;
  const canWrite = canWriteJobs(me?.role);
  const [state, setState] = useState<DetailState>({ status: 'loading' });
  const [reloadKey, setReloadKey] = useState(0);
  const [editing, setEditing] = useState(false);
  const [conflict, setConflict] = useState(false);
  const [dialog, setDialog] = useState<DialogState | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setState({ status: 'loading' });
    getJobByNumber(number, controller.signal).then(
      (job) => setState({ status: 'ready', job }),
      (error: unknown) => {
        if (isAbort(error) || error instanceof SessionExpiredError) return;
        setState(error instanceof ApiError && error.status === 404 ? { status: 'notfound' } : { status: 'error' });
      },
    );
    return () => controller.abort();
  }, [number, reloadKey]);

  if (state.status === 'loading') {
    return (
      <>
        <span className="sr-only" role="status">
          İş yükleniyor
        </span>
        <div className="sk" style={{ width: 340, height: 30 }} />
        <div className="sk" style={{ width: 260 }} />
        <div className="grid4 jobs-heroes">
          {['Sözleşme', 'Faturalanan', 'Tahsil edilen', 'Geciken tahsilat'].map((label) => (
            <HeroCard key={label} label={label} state="loading" />
          ))}
        </div>
        <div className="card pad" aria-hidden="true">
          {[1, 2, 3].map((row) => (
            <div key={row} className="sk" style={{ height: 18, margin: '16px 0' }} />
          ))}
        </div>
      </>
    );
  }
  if (state.status === 'notfound') {
    return (
      <>
        <h1 className="page-title">İş</h1>
        <StateCard
          icon="?"
          tone="slate"
          title="İş bulunamadı"
          action={
            <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={goToList}>
              İşler ve Gelir&apos;e dön
            </button>
          }
        >
          Bu iş yok ya da bu işi görme yetkin yok.
        </StateCard>
      </>
    );
  }
  if (state.status === 'error') {
    return (
      <>
        <h1 className="page-title">İş</h1>
        <ErrorPanel title="İş şu an yüklenemedi" onRetry={() => setReloadKey((key) => key + 1)} />
      </>
    );
  }

  const { job } = state;
  const timeZone = me?.organization.timeZone;
  const closeDialog = () => setDialog(null);
  const saved = (next: JobDetail) => {
    setDialog(null);
    setState({ status: 'ready', job: next });
  };
  const conflicted = () => {
    setDialog(null);
    setConflict(true);
  };
  const actions: PlanActions | undefined = canWrite
    ? {
        onInvoice: (item: JobPlanItem) => setDialog({ kind: 'invoice', item }),
        onCollect: (item: JobPlanItem, invoice: JobInvoice) => setDialog({ kind: 'collection', item, invoice }),
        onCancelInvoice: (item: JobPlanItem, invoice: JobInvoice) =>
          setDialog({ kind: 'cancel', target: { kind: 'invoice', item, invoice } }),
        onCancelCollection: (item: JobPlanItem, invoice: JobInvoice, collection: JobCollection) =>
          setDialog({ kind: 'cancel', target: { kind: 'collection', item, invoice, collection } }),
      }
    : undefined;
  return (
    <>
      <h1 className="page-title">
        {displayJobNumber(job.number)} · {job.title}
      </h1>
      <p className="psub">
        {job.customer.title} · Teklif{' '}
        <a
          href={ROUTES.quotes}
          onClick={(event) => {
            event.preventDefault();
            navigate(ROUTES.quotes);
          }}
        >
          {job.quote.number}
        </a>{' '}
        · Sorumlu: {job.responsible.fullName} · <StatusPill status={job.status} /> · Tüm tutarlar KDV hariç ·{' '}
        <BackLink />
      </p>

      <div className="grid4 jobs-heroes">
        <HeroCard label="Sözleşme" figure={formatMoney(job.contractAmount)} sub="KDV hariç" />
        <HeroCard label="Faturalanan" figure={formatMoney(job.invoicedAmount)} sub="kesilen faturalar" />
        <HeroCard
          label="Tahsil edilen"
          figure={formatMoney(job.collectedAmount)}
          sub={`kalan ${formatMoney(job.remainingAmount)}`}
        />
        <HeroCard
          label="Geciken tahsilat"
          figure={formatMoney(job.overdueAmount)}
          alarm={job.overdueAmount > 0}
          sub={job.overdueAmount > 0 ? 'vadesi geçmiş' : 'geciken yok'}
        />
      </div>

      <p className="term-line">
        <span>
          Vade günü: <b>{job.paymentTermDays} gün</b> (fatura tarihi + {job.paymentTermDays} gün)
        </span>
        {canWrite && (
          <button
            className="btn btn-auto btn-ghost plan-act"
            type="button"
            aria-label="Vade gününü değiştir"
            onClick={() => setDialog({ kind: 'term' })}
          >
            Değiştir
          </button>
        )}
      </p>

      {editing ? (
        <PlanEditor
          job={job}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            setEditing(false);
            setState({ status: 'ready', job: saved });
          }}
          onConflict={() => setConflict(true)}
        />
      ) : job.hasPlan ? (
        <>
          <div className="plan-head">
            <h2 className="h2">Gelir planı</h2>
            {canWrite && (
              <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={() => setEditing(true)}>
                Planı düzenle
              </button>
            )}
          </div>
          <PlanTable job={job} actions={actions} timeZone={timeZone} />
        </>
      ) : (
        <EmptyPanel
          icon={null}
          wide
          title="Bu iş için gelir planı yok"
          action={canWrite ? { label: 'Plan oluştur', onClick: () => setEditing(true) } : undefined}
        >
          {canWrite
            ? 'Sözleşme tutarını taksitlere veya hakedişlere böl; toplam sözleşmeye eşit olmalı.'
            : 'Plan, kurum sahibi veya finans tarafından oluşturulur.'}
        </EmptyPanel>
      )}

      <HistoryList entries={job.history} timeZone={timeZone} />

      {dialog?.kind === 'invoice' && (
        <InvoiceDialog
          job={job}
          item={dialog.item}
          timeZone={timeZone}
          onClose={closeDialog}
          onSaved={saved}
          onConflict={conflicted}
        />
      )}
      {dialog?.kind === 'collection' && (
        <CollectionDialog
          job={job}
          item={dialog.item}
          invoice={dialog.invoice}
          timeZone={timeZone}
          onClose={closeDialog}
          onSaved={saved}
          onConflict={conflicted}
        />
      )}
      {dialog?.kind === 'cancel' && (
        <CancelDialog job={job} target={dialog.target} onClose={closeDialog} onSaved={saved} onConflict={conflicted} />
      )}
      {dialog?.kind === 'term' && (
        <TermDialog job={job} onClose={closeDialog} onSaved={saved} onConflict={conflicted} />
      )}

      {conflict && (
        <ConflictDialog
          onRefresh={() => {
            setConflict(false);
            setEditing(false);
            setReloadKey((key) => key + 1);
          }}
        />
      )}
    </>
  );
}
