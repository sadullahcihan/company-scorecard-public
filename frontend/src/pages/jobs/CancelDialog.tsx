import { useId, useRef, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { cancelCollection, cancelInvoice } from '../../api/jobs';
import type { JobCollection, JobDetail, JobInvoice, JobPlanItem } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { formatDate, formatMoney } from '../../ui/format';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from '../quotes/formErrors';
import '../quotes/quotes.css';

export type CancelTarget =
  | { readonly kind: 'invoice'; readonly item: JobPlanItem; readonly invoice: JobInvoice }
  | {
      readonly kind: 'collection';
      readonly item: JobPlanItem;
      readonly invoice: JobInvoice;
      readonly collection: JobCollection;
    };

const KNOWN = ['reason'];

/**
 * Cancels an invoice or a collection with a required reason (spec 0009, requirement 12): the record is never deleted, it
 * stays in the history marked cancelled. An alert dialog; the safe choice (Vazgeç) takes focus.
 */
export function CancelDialog({
  job,
  target,
  onClose,
  onSaved,
  onConflict,
}: {
  job: JobDetail;
  target: CancelTarget;
  onClose: () => void;
  onSaved: (job: JobDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [reason, setReason] = useState('');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);
  const isInvoice = target.kind === 'invoice';
  const cancel = useRef<HTMLButtonElement>(null);

  async function submit() {
    if (reason.trim() === '') {
      setProblem(localProblem({ reason: 'İptal gerekçesi gerekli.' }));
      return;
    }
    setBusy(true);
    try {
      const body = { reason: reason.trim(), version: job.version };
      onSaved(
        target.kind === 'invoice'
          ? await cancelInvoice(job.id, target.invoice.id, body)
          : await cancelCollection(job.id, target.collection.id, body),
      );
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const next = toFormProblem(error, KNOWN);
      if (next.conflict) onConflict();
      else setProblem(next);
    } finally {
      setBusy(false);
    }
  }

  const f = problem.fields;
  return (
    <Dialog
      open
      role="alertdialog"
      initialFocus={cancel}
      title={isInvoice ? 'Fatura iptal edilsin mi?' : 'Tahsilat iptal edilsin mi?'}
      onClose={onClose}
      footer={
        <>
          <button ref={cancel} className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onClose}>
            Vazgeç
          </button>
          <button
            className="btn btn-auto btn-sm btn-danger"
            type="submit"
            form={`${ids}-form`}
            disabled={busy}
            aria-busy={busy || undefined}
          >
            {isInvoice ? 'Faturayı iptal et' : 'Tahsilatı iptal et'}
          </button>
        </>
      }
    >
      <div className="callout">
        {target.kind === 'invoice'
          ? `${target.invoice.number} · ${formatDate(target.invoice.invoiceDate)} · ${formatMoney(target.invoice.amount)} — ${target.item.name}`
          : `${formatDate(target.collection.date)} · ${formatMoney(target.collection.amount)}${target.collection.note ? ` · ${target.collection.note}` : ''} — ${target.item.name} (${target.invoice.number})`}
      </div>
      <form
        id={`${ids}-form`}
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
      >
        <ErrorSummary problem={problem} />
        <Field
          id={`${ids}-reason`}
          label="İptal nedeni (zorunlu)"
          error={f.reason}
          control={(props) => (
            <textarea {...props} rows={3} value={reason} onChange={(e) => setReason(e.target.value)} />
          )}
        />
      </form>
      <p className="small">
        {isInvoice
          ? 'Yalnızca tahsilatı olmayan fatura iptal edilir. Kalem PLANLANDI’ya döner; fatura numarası yeniden kullanılamaz ve geçmişte kalır.'
          : 'Kayıt silinmez: geçmişte iptal edildi olarak kalır, toplamlara girmez. Kalan tutar yeniden açılır.'}
      </p>
    </Dialog>
  );
}
