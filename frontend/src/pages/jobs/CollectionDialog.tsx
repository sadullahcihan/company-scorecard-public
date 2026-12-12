import { useId, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { recordCollection } from '../../api/jobs';
import type { JobDetail, JobInvoice, JobPlanItem } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { formatMoney } from '../../ui/format';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from '../quotes/formErrors';
import { parseAmount } from '../quotes/parseAmount';
import '../quotes/quotes.css';
import { todayIso } from './jobDates';

const KNOWN = ['date', 'amount', 'note'];

/**
 * Records a collection against an invoice (spec 0009, requirement 7), a part of it or all. The remaining shown is the
 * server's; a collection above it is refused by the server and nothing is saved.
 */
export function CollectionDialog({
  job,
  item,
  invoice,
  timeZone,
  onClose,
  onSaved,
  onConflict,
}: {
  job: JobDetail;
  item: JobPlanItem;
  invoice: JobInvoice;
  timeZone?: string;
  onClose: () => void;
  onSaved: (job: JobDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [date, setDate] = useState(() => todayIso(timeZone));
  const [amount, setAmount] = useState('');
  const [note, setNote] = useState('');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  async function submit() {
    const parsed = parseAmount(amount);
    const local: Record<string, string> = {};
    if (date === '') local.date = 'Tahsilat tarihi gerekli.';
    if (parsed === null) local.amount = 'Tutar geçerli bir sayı olmalı.';
    else if (parsed <= 0) local.amount = 'Tutar sıfırdan büyük olmalı.';
    if (Object.keys(local).length > 0) {
      setProblem(localProblem(local));
      return;
    }
    setBusy(true);
    try {
      onSaved(
        await recordCollection(job.id, invoice.id, {
          date,
          amount: parsed,
          note: note.trim() === '' ? null : note.trim(),
          version: job.version,
        }),
      );
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const next = toFormProblem(error, KNOWN);
      if (next.conflict) onConflict();
      else if (next.fields.amount?.includes('aşıyor')) {
        setProblem({ ...next, summary: 'Tutar kalan tutarı aşıyor. Hiçbir şey kaydedilmedi.' });
      } else setProblem(next);
    } finally {
      setBusy(false);
    }
  }

  const f = problem.fields;
  return (
    <Dialog
      open
      title={`Tahsilat ekle — ${item.name} · ${invoice.number}`}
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
            Tahsilatı kaydet
          </button>
        </>
      }
    >
      <p className="small">
        Fatura {formatMoney(invoice.amount)} · tahsil edilen {formatMoney(invoice.collectedAmount)} ·{' '}
        <b>kalan {formatMoney(invoice.remainingAmount)}</b>
      </p>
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
            id={`${ids}-date`}
            label="Tahsilat tarihi"
            error={f.date}
            control={(props) => <input {...props} type="date" value={date} onChange={(e) => setDate(e.target.value)} />}
          />
          <Field
            id={`${ids}-amount`}
            label="Tutar (₺)"
            error={f.amount}
            help="Kayıttan sonra kalanı sunucu hesaplar."
            control={(props) => (
              <input {...props} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
            )}
          />
        </div>
        <Field
          id={`${ids}-note`}
          label="Not (isteğe bağlı)"
          error={f.note}
          control={(props) => <input {...props} value={note} onChange={(e) => setNote(e.target.value)} />}
        />
      </form>
    </Dialog>
  );
}
