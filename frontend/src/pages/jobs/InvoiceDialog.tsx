import { useId, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { recordInvoice } from '../../api/jobs';
import type { JobDetail, JobPlanItem } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { formatDate, formatMoney } from '../../ui/format';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from '../quotes/formErrors';
import '../quotes/quotes.css';
import { addDaysIso, todayIso } from './jobDates';

const KNOWN = ['number', 'invoiceDate', 'amount'];

/**
 * Records the invoice of a planned item (spec 0009, requirement 6): number and date; the amount is the item's own and
 * cannot be typed (a different amount means editing the plan first). The due date shown is advisory — the server
 * stores invoice date + the job's term.
 */
export function InvoiceDialog({
  job,
  item,
  timeZone,
  onClose,
  onSaved,
  onConflict,
}: {
  job: JobDetail;
  item: JobPlanItem;
  timeZone?: string;
  onClose: () => void;
  onSaved: (job: JobDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [number, setNumber] = useState('');
  const [date, setDate] = useState(() => todayIso(timeZone));
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  async function submit() {
    const local: Record<string, string> = {};
    if (number.trim() === '') local.number = 'Fatura numarası gerekli.';
    if (date === '') local.invoiceDate = 'Fatura tarihi gerekli.';
    if (Object.keys(local).length > 0) {
      setProblem(localProblem(local));
      return;
    }
    setBusy(true);
    try {
      onSaved(
        await recordInvoice(job.id, item.id, {
          number: number.trim(),
          invoiceDate: date,
          amount: item.amount,
          version: job.version,
        }),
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
      title={`Fatura kes — ${item.name} (${formatMoney(item.amount)})`}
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
            Faturayı kaydet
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
        <div className="frow">
          <Field
            id={`${ids}-number`}
            label="Fatura numarası"
            error={f.number}
            control={(props) => <input {...props} value={number} onChange={(e) => setNumber(e.target.value)} />}
          />
          <Field
            id={`${ids}-date`}
            label="Fatura tarihi"
            error={f.invoiceDate}
            control={(props) => <input {...props} type="date" value={date} onChange={(e) => setDate(e.target.value)} />}
          />
        </div>
        <div className="frow">
          <Field
            id={`${ids}-amount`}
            label="Fatura tutarı (₺, KDV hariç)"
            error={f.amount}
            help="Kalem tutarına eşittir; farklı tutar için önce planı düzenle."
            control={(props) => <input {...props} readOnly value={formatMoney(item.amount).replace('₺', '')} />}
          />
          <Field
            id={`${ids}-due`}
            label="Vade"
            help={`Fatura tarihi + ${job.paymentTermDays} gün (bu işin vade günü).`}
            control={(props) => (
              <input {...props} readOnly value={date === '' ? '' : formatDate(addDaysIso(date, job.paymentTermDays))} />
            )}
          />
        </div>
      </form>
    </Dialog>
  );
}
