import { useId, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { changePaymentTerm } from '../../api/jobs';
import type { JobDetail } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from '../quotes/formErrors';
import '../quotes/quotes.css';
import { displayJobNumber } from './jobLabels';

const KNOWN = ['days'];

/** Changes the job's payment term, 0–365 days (spec 0009, requirement 8); it applies to invoices recorded later. */
export function TermDialog({
  job,
  onClose,
  onSaved,
  onConflict,
}: {
  job: JobDetail;
  onClose: () => void;
  onSaved: (job: JobDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [days, setDays] = useState(String(job.paymentTermDays));
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  async function submit() {
    const parsed = /^\d{1,3}$/.test(days.trim()) ? Number(days.trim()) : null;
    if (parsed === null || parsed > 365) {
      setProblem(localProblem({ days: 'Vade günü 0 ile 365 arasında olmalı.' }));
      return;
    }
    setBusy(true);
    try {
      onSaved(await changePaymentTerm(job.id, { days: parsed, version: job.version }));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const next = toFormProblem(error, KNOWN);
      if (next.conflict) onConflict();
      else setProblem(next);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      open
      title={`Vade günü değiştir — ${displayJobNumber(job.number)}`}
      onClose={onClose}
      footer={
        <>
          <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onClose}>
            Vazgeç
          </button>
          <button
            className="btn btn-auto btn-sm"
            type="submit"
            form={`${ids}-form`}
            disabled={busy}
            aria-busy={busy || undefined}
          >
            Kaydet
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
        <Field
          id={`${ids}-days`}
          label="Vade günü (0–365)"
          error={problem.fields.days}
          help="Yalnızca bundan sonra kesilecek faturalara uygulanır; kesilmiş faturaların vadesi değişmez."
          control={(props) => (
            <input {...props} inputMode="numeric" value={days} onChange={(e) => setDays(e.target.value)} />
          )}
        />
      </form>
    </Dialog>
  );
}
