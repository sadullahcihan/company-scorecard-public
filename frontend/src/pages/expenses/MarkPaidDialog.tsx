import { useId, useState } from 'react';
import { required } from './RequiredLabel';
import { SessionExpiredError } from '../../api/client';
import { markExpensePaid } from '../../api/expenses';
import type { ExpenseItem } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, type FormProblem } from '../quotes/formErrors';
import { formatExpenseMoney } from './expenseFormat';
import { toExpenseProblem } from './expenseProblem';

const KNOWN = ['paidOn'];

/** "Ödendi olarak işaretle": one step from the side panel with a payment date (spec 0010, requirement 3, AC-4). */
export function MarkPaidDialog({
  expense,
  today,
  onClose,
  onSaved,
  onConflict,
}: {
  expense: ExpenseItem;
  /** Default of the payment date (`YYYY-MM-DD`); the API refuses a future date. */
  today: string;
  onClose: () => void;
  onSaved: (expense: ExpenseItem) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [paidOn, setPaidOn] = useState(today);
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  async function submit() {
    if (paidOn === '') {
      setProblem(localProblem({ paidOn: 'Ödeme tarihi zorunlu.' }));
      return;
    }
    setBusy(true);
    try {
      onSaved(await markExpensePaid(expense.id, paidOn, expense.version));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const next = toExpenseProblem(error, KNOWN);
      if (next.conflict) onConflict();
      else setProblem(next);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      open
      title="Ödendi olarak işaretle"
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
            Ödendi işaretle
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
        <p>
          {expense.supplier !== null && `${expense.supplier} · `}
          {expense.note !== null && `${expense.note} · `}
          <b>{formatExpenseMoney(expense.amount)}</b>
        </p>
        <div className="x-narrow">
          <Field
            id={`${ids}-paid`}
            label={required('Ödeme tarihi')}
            error={problem.fields.paidOn}
            help="Bugünden sonra olamaz."
            control={(props) => (
              <input {...props} type="date" value={paidOn} onChange={(e) => setPaidOn(e.target.value)} />
            )}
          />
        </div>
      </form>
    </Dialog>
  );
}
