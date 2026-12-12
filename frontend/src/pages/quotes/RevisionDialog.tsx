import { useId, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { addRevision } from '../../api/quotes';
import type { QuoteDetail } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { formatMoney } from '../../ui/format';
import { ErrorSummary, Field } from './Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from './formErrors';
import { formatAmountInput } from './quoteLabels';
import { parseAmount } from './parseAmount';

const KNOWN = ['amount', 'validUntil', 'changeNote'];

/** "Revizyon ekle" (spec 0006, requirement 4): a change on a sent quote is a new revision with a required note. */
export function RevisionDialog({
  quote,
  onClose,
  onSaved,
  onConflict,
}: {
  quote: QuoteDetail;
  onClose: () => void;
  onSaved: (quote: QuoteDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const next = quote.currentRevision + 1;
  const current = quote.revisions.find((revision) => revision.isCurrent);
  const currentNote = current?.changeNote ?? current?.scopeNote ?? null;
  const [amount, setAmount] = useState(formatAmountInput(quote.amount));
  const [validUntil, setValidUntil] = useState(quote.validUntil);
  const [changeNote, setChangeNote] = useState('');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  async function submit() {
    const parsed = parseAmount(amount);
    if (parsed === null) {
      setProblem(localProblem({ amount: 'Tutar geçerli bir sayı olmalı.' }));
      return;
    }
    setBusy(true);
    try {
      const saved = await addRevision(quote.id, {
        amount: parsed,
        validUntil: validUntil === '' ? null : validUntil,
        scopeNote: quote.scopeNote,
        changeNote: changeNote.trim(),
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

  return (
    <Dialog
      open
      title={`Revizyon ekle — ${quote.number} · R${next}`}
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
            R{next} olarak kaydet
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
        <p className="small">
          Geçerli sürüm R{quote.currentRevision}: {formatMoney(quote.amount)}
          {currentNote && ` · ${currentNote}`}
        </p>
        <div className="frow">
          <Field
            id={`${ids}-amount`}
            label="Yeni tutar (₺, KDV hariç)"
            error={problem.fields.amount}
            control={(props) => (
              <input {...props} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
            )}
          />
          <Field
            id={`${ids}-valid`}
            label="Geçerlilik tarihi"
            error={problem.fields.validUntil}
            control={(props) => (
              <input {...props} type="date" value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
            )}
          />
        </div>
        <Field
          id={`${ids}-note`}
          label="Değişiklik notu"
          error={problem.fields.changeNote}
          help="Zorunlu. Revizyon zincirinde görünür."
          control={(props) => <input {...props} value={changeNote} onChange={(e) => setChangeNote(e.target.value)} />}
        />
      </form>
    </Dialog>
  );
}
