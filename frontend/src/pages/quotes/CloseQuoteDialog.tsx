import { useEffect, useId, useRef, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { getNextJobNumber } from '../../api/jobs';
import { closeQuote } from '../../api/quotes';
import type { CloseOutcome, LostReason, QuoteDetail } from '../../api/types';
import { Callout } from '../../ui/Callout';
import { Dialog } from '../../ui/Dialog';
import { formatMoney } from '../../ui/format';
import { displayJobNumber } from '../jobs/jobLabels';
import { ErrorSummary, Field } from './Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from './formErrors';
import { LOST_REASONS, LOST_REASON_LABELS } from './quoteLabels';

const KNOWN = ['lostReason', 'lostNote'];

const COPY: Readonly<Record<CloseOutcome, { confirm: string; danger: boolean }>> = {
  WON: { confirm: 'Kazanıldı olarak kapat', danger: false },
  LOST: { confirm: 'Kaybedildi olarak kapat', danger: true },
  ABANDONED: { confirm: 'Vazgeçildi olarak kapat', danger: false },
};

/**
 * Closing (spec 0006, requirement 5): won and abandoned are confirmations (the safe choice has focus),
 * lost asks for one of the four reasons (a labelled radio group) and an optional note.
 */
export function CloseQuoteDialog({
  quote,
  outcome,
  onClose,
  onSaved,
  onConflict,
}: {
  quote: QuoteDetail;
  outcome: CloseOutcome;
  onClose: () => void;
  onSaved: (quote: QuoteDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const cancel = useRef<HTMLButtonElement>(null);
  const [reason, setReason] = useState<LostReason | null>(null);
  const [note, setNote] = useState('');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);
  const lost = outcome === 'LOST';
  // Advisory preview of the job number (nothing is reserved); null = unknown, the number is given on closing.
  const [jobNumber, setJobNumber] = useState<string | null>(null);

  useEffect(() => {
    if (outcome !== 'WON') return;
    const controller = new AbortController();
    getNextJobNumber(controller.signal).then(
      (next) => setJobNumber(next.number),
      () => undefined,
    );
    return () => controller.abort();
  }, [outcome]);

  async function submit() {
    if (lost && reason === null) {
      setProblem(localProblem({ lostReason: 'Kayıp nedeni seçilmeli.' }));
      return;
    }
    setBusy(true);
    try {
      const saved = await closeQuote(quote.id, {
        outcome,
        ...(lost && reason !== null ? { lostReason: reason, lostNote: note.trim() === '' ? null : note.trim() } : {}),
        version: quote.version,
      });
      onSaved(saved);
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const result = toFormProblem(error, KNOWN);
      if (result.conflict) onConflict();
      else setProblem(result);
    } finally {
      setBusy(false);
    }
  }

  const title =
    outcome === 'WON'
      ? `${quote.number} kazanıldı olarak kapatılsın mı?`
      : outcome === 'LOST'
        ? `${quote.number} kaybedildi`
        : `${quote.number} vazgeçildi olarak kapatılsın mı?`;

  return (
    <Dialog
      open
      role="alertdialog"
      title={title}
      onClose={onClose}
      initialFocus={lost ? undefined : cancel}
      footer={
        <>
          <button ref={cancel} className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onClose}>
            Vazgeç
          </button>
          <button
            className={`btn btn-auto btn-sm${COPY[outcome].danger ? ' btn-danger' : ''}`}
            type="submit"
            form={`${ids}-form`}
            disabled={busy}
            aria-busy={busy || undefined}
          >
            {COPY[outcome].confirm}
          </button>
        </>
      }
    >
      <form
        id={`${ids}-form`}
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
      >
        <ErrorSummary problem={problem} />
        {outcome === 'WON' && (
          <>
            <Callout title="Sözleşme tutarı son sürümün tutarı olur:">
              <b>{formatMoney(quote.amount)}</b> (R{quote.currentRevision}).{' '}
              {jobNumber !== null
                ? `Kapanınca ${displayJobNumber(jobNumber)} numaralı iş açılır.`
                : 'Kapanınca iş açılır; iş numarası otomatik verilir.'}
            </Callout>
            <p className="small">Kapanan teklif değiştirilemez.</p>
          </>
        )}
        {outcome === 'ABANDONED' && (
          <>
            <p>Müşteri veya şirket teklifi geri çekti. Neden sorulmaz.</p>
            <p className="small">Kapanan teklif değiştirilemez.</p>
          </>
        )}
        {lost && (
          <>
            <fieldset className="rg" aria-describedby={problem.fields.lostReason ? `${ids}-reason-error` : undefined}>
              <legend>Kayıp nedeni (zorunlu)</legend>
              {LOST_REASONS.map((value) => (
                <label key={value} className="radio">
                  <input
                    type="radio"
                    name={`${ids}-reason`}
                    value={value}
                    checked={reason === value}
                    onChange={() => setReason(value)}
                  />{' '}
                  {LOST_REASON_LABELS[value]}
                </label>
              ))}
              {problem.fields.lostReason && (
                <div className="field-error" id={`${ids}-reason-error`}>
                  {problem.fields.lostReason}
                </div>
              )}
            </fieldset>
            <Field
              id={`${ids}-note`}
              label="Not (isteğe bağlı)"
              error={problem.fields.lostNote}
              control={(props) => <input {...props} value={note} onChange={(e) => setNote(e.target.value)} />}
            />
          </>
        )}
      </form>
    </Dialog>
  );
}
