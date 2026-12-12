import { useId, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { createExpense, updateExpense } from '../../api/expenses';
import type { ExpenseCategory, ExpenseItem, ExpenseJobRef, ExpenseWriteBody, PaymentStatus } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { ErrorSummary, Field } from '../quotes/Field';
import { NO_PROBLEM, localProblem, type FormProblem } from '../quotes/formErrors';
import { parseAmount } from '../quotes/parseAmount';
import { formatAmountInput, formatJobNumber } from './expenseFormat';
import { toExpenseProblem } from './expenseProblem';
import { required } from './RequiredLabel';

const KNOWN = ['expenseDate', 'amount', 'categoryId', 'supplier', 'note', 'jobId', 'paymentStatus', 'paidOn', 'dueOn'];

/**
 * "Yeni gider" and "Gideri düzenle" (spec 0010, requirements 1 to 3). The server judges every rule and answers per
 * field; this form shows the summary and the messages, links them to the fields and moves focus to the summary.
 */
export function ExpenseFormDialog({
  expense,
  categories,
  jobs,
  today,
  onClose,
  onSaved,
  onConflict,
  onDelete,
  onManageCategories,
}: {
  /** The expense being edited; absent for a new one. */
  expense?: ExpenseItem;
  categories: readonly ExpenseCategory[];
  jobs: readonly ExpenseJobRef[];
  /** `YYYY-MM-DD` in the organization's zone: the default of the date fields of a new expense. */
  today: string;
  onClose: () => void;
  onSaved: (expense: ExpenseItem) => void;
  onConflict: () => void;
  /** Starts the delete confirmation (edit only). */
  onDelete?: () => void;
  /** With no category at all the form asks to add one first. */
  onManageCategories?: () => void;
}) {
  const ids = useId();
  const [expenseDate, setExpenseDate] = useState(expense?.expenseDate ?? today);
  const [amount, setAmount] = useState(expense ? formatAmountInput(expense.amount) : '');
  const [categoryId, setCategoryId] = useState(expense?.categoryId ?? '');
  const [supplier, setSupplier] = useState(expense?.supplier ?? '');
  const [jobId, setJobId] = useState(expense?.job?.id ?? '');
  const [note, setNote] = useState(expense?.note ?? '');
  const [status, setStatus] = useState<PaymentStatus>(expense?.paymentStatus ?? 'TO_PAY');
  const [paidOn, setPaidOn] = useState(expense?.paidOn ?? today);
  const [dueOn, setDueOn] = useState(expense?.dueOn ?? '');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  const noCategory = categories.length === 0;
  const jobOptions = expense?.job && !jobs.some((job) => job.id === expense.job?.id) ? [...jobs, expense.job] : jobs;

  async function submit() {
    const parsed = parseAmount(amount);
    if (parsed === null) {
      setProblem(localProblem({ amount: 'Tutar geçerli bir sayı olmalı.' }));
      return;
    }
    const body: ExpenseWriteBody = {
      expenseDate: expenseDate === '' ? null : expenseDate,
      amount: parsed,
      categoryId: categoryId === '' ? null : categoryId,
      supplier: supplier.trim() === '' ? null : supplier.trim(),
      note: note.trim() === '' ? null : note.trim(),
      jobId: jobId === '' ? null : jobId,
      paymentStatus: status,
      paidOn: status === 'PAID' && paidOn !== '' ? paidOn : null,
      dueOn: status === 'TO_PAY' && dueOn !== '' ? dueOn : null,
    };
    setBusy(true);
    try {
      onSaved(expense ? await updateExpense(expense.id, body, expense.version) : await createExpense(body));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const next = toExpenseProblem(error, KNOWN);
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
      title={expense ? 'Gideri düzenle' : 'Yeni gider'}
      onClose={onClose}
      footer={
        <>
          {expense && onDelete && (
            <button className="btn btn-auto btn-sm btn-ghost danger-o x-delete" type="button" onClick={onDelete}>
              Sil
            </button>
          )}
          <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onClose}>
            Vazgeç
          </button>
          <button
            className="btn btn-auto btn-sm"
            type="submit"
            form={`${ids}-form`}
            disabled={busy || noCategory}
            aria-busy={busy || undefined}
          >
            {expense ? 'Değişiklikleri kaydet' : 'Gideri kaydet'}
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
        <div className="x-frow3">
          <Field
            id={`${ids}-date`}
            label={required('Gider tarihi')}
            error={f.expenseDate}
            help="Bugünden sonra olamaz."
            control={(props) => (
              <input {...props} type="date" value={expenseDate} onChange={(e) => setExpenseDate(e.target.value)} />
            )}
          />
          <Field
            id={`${ids}-amount`}
            label={required('Tutar (₺, KDV hariç)')}
            error={f.amount}
            control={(props) => (
              <input {...props} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
            )}
          />
          <Field
            id={`${ids}-category`}
            label={required('Kategori')}
            error={f.categoryId}
            help={
              noCategory ? (
                <>
                  <span className="x-need">Önce bir kategori ekle.</span>{' '}
                  {onManageCategories && (
                    <button className="link" type="button" onClick={onManageCategories}>
                      Kategorileri yönet
                    </button>
                  )}
                </>
              ) : undefined
            }
            control={(props) => (
              <select {...props} value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
                <option value="">Kategori seç…</option>
                {categories.map((category) => (
                  <option key={category.id} value={category.id}>
                    {category.name}
                  </option>
                ))}
              </select>
            )}
          />
        </div>
        <div className="frow job-row">
          <Field
            id={`${ids}-supplier`}
            label="Tedarikçi"
            error={f.supplier}
            help="İsteğe bağlı."
            control={(props) => <input {...props} value={supplier} onChange={(e) => setSupplier(e.target.value)} />}
          />
          <Field
            id={`${ids}-job`}
            label="İş"
            error={f.jobId}
            help="Bağlarsan iş maliyeti olur; boş bırakırsan genel gider."
            control={(props) => (
              <select {...props} className="job-pick" value={jobId} onChange={(e) => setJobId(e.target.value)}>
                <option value="">Genel gider (işe bağlı değil)</option>
                {jobOptions.map((job) => (
                  <option key={job.id} value={job.id}>
                    {formatJobNumber(job.number)} · {job.title}
                  </option>
                ))}
              </select>
            )}
          />
        </div>
        <Field
          id={`${ids}-note`}
          label="Not"
          error={f.note}
          help="İsteğe bağlı, en çok 500 karakter."
          control={(props) => <input {...props} value={note} onChange={(e) => setNote(e.target.value)} />}
        />
        <div className="frow">
          <fieldset className="rg">
            <legend>Ödeme durumu</legend>
            <label className="radio">
              <input
                type="radio"
                name={`${ids}-status`}
                checked={status === 'PAID'}
                onChange={() => setStatus('PAID')}
              />{' '}
              Ödendi
            </label>
            <label className="radio">
              <input
                type="radio"
                name={`${ids}-status`}
                checked={status === 'TO_PAY'}
                onChange={() => setStatus('TO_PAY')}
              />{' '}
              Ödenecek
            </label>
          </fieldset>
          {status === 'PAID' ? (
            <Field
              id={`${ids}-paid`}
              label={required('Ödeme tarihi')}
              error={f.paidOn}
              help="Bugünden sonra olamaz."
              control={(props) => (
                <input {...props} type="date" value={paidOn} onChange={(e) => setPaidOn(e.target.value)} />
              )}
            />
          ) : (
            <Field
              id={`${ids}-due`}
              label={required('Vade tarihi')}
              error={f.dueOn}
              control={(props) => (
                <input {...props} type="date" value={dueOn} onChange={(e) => setDueOn(e.target.value)} />
              )}
            />
          )}
        </div>
      </form>
    </Dialog>
  );
}
