import { useId, useMemo, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { savePlan } from '../../api/jobs';
import type { JobDetail, JobPlanItem, PlanItemType } from '../../api/types';
import { formatMoney } from '../../ui/format';
import { ErrorSummary } from '../quotes/Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from '../quotes/formErrors';
import { parseAmount } from '../quotes/parseAmount';
import { formatAmountInput } from '../quotes/quoteLabels';
import { ITEM_TYPES, ITEM_TYPE_LABELS } from './jobLabels';
import { PlanDifferenceBar } from './PlanDifferenceBar';
import { differenceKurus, sumKurus } from './planMath';

interface Row {
  readonly key: number;
  readonly id?: string;
  readonly name: string;
  readonly type: PlanItemType;
  readonly date: string;
  readonly amount: string;
  /** Has an invoice (even a cancelled one): cannot be removed. */
  readonly hasInvoice: boolean;
  /** Has an active invoice: its amount is fixed. */
  readonly amountLocked: boolean;
}

const FIELDS = ['name', 'type', 'expectedDate', 'amount'] as const;

function rowOf(item: JobPlanItem, key: number): Row {
  return {
    key,
    id: item.id,
    name: item.name,
    type: item.type,
    date: item.expectedDate,
    amount: formatAmountInput(item.amount),
    hasInvoice: item.invoices.length > 0,
    amountLocked: item.invoices.some((invoice) => invoice.cancelled === null),
  };
}

const FIELD_WORDS: Readonly<Record<string, string>> = {
  amount: 'tutar',
  expectedDate: 'tarih',
  name: 'ad',
  type: 'tür',
};
const FIELD_ORDER = ['amount', 'expectedDate', 'name', 'type'];

function joinWords(words: readonly string[]): string {
  return words.length < 3 ? words.join(' ve ') : `${words.slice(0, -1).join(', ')} ve ${words[words.length - 1]}`;
}

/** "Planda 3 hata var: 3. kalemde tutar ve tarih, 4. kalemde ad." — the summary names the rows and fields. */
function itemised(problem: FormProblem): FormProblem {
  const total = Object.keys(problem.fields).length;
  if (problem.summary === null || total === 0) return problem;
  const byRow = new Map<number, string[]>();
  for (const key of Object.keys(problem.fields)) {
    const match = /^items\[(\d+)\]\.(\w+)$/.exec(key);
    if (match === null) continue;
    const row = Number(match[1]);
    byRow.set(row, [...(byRow.get(row) ?? []), match[2] ?? '']);
  }
  const parts = [...byRow.entries()]
    .sort(([a], [b]) => a - b)
    .map(([row, fields]) => {
      const words = FIELD_ORDER.filter((f) => fields.includes(f)).map((f) => FIELD_WORDS[f] ?? f);
      return `${row + 1}. kalemde ${joinWords(words)}`;
    });
  const generic = `Formda ${total} hata var. Düzeltip yeniden dene.`;
  const summary = `Planda ${total} hata var: ${parts.join(', ')}. Düzeltip yeniden kaydet.`;
  return { ...problem, summary: problem.summary.replace(generic, summary) };
}

/** The plan as editable rows (spec 0009, requirements 3 and 4): saved whole, only when the sum equals the contract. */
export function PlanEditor({
  job,
  onCancel,
  onSaved,
  onConflict,
}: {
  job: JobDetail;
  onCancel: () => void;
  onSaved: (job: JobDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [nextKey, setNextKey] = useState(job.planItems.length + 1);
  const [rows, setRows] = useState<readonly Row[]>(() => job.planItems.map(rowOf));
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  const amounts = useMemo(() => rows.map((row) => parseAmount(row.amount)), [rows]);
  const difference = differenceKurus(job.contractAmount, amounts);
  const planText = formatMoney(sumKurus(amounts) / 100);
  const known = rows.flatMap((_, index) => FIELDS.map((field) => `items[${index}].${field}`));

  const update = (key: number, patch: Partial<Row>) =>
    setRows((current) => current.map((row) => (row.key === key ? { ...row, ...patch } : row)));

  const addRow = () => {
    setRows((current) => [
      ...current,
      { key: nextKey, name: '', type: 'INSTALLMENT', date: '', amount: '', hasInvoice: false, amountLocked: false },
    ]);
    setNextKey((key) => key + 1);
  };

  async function submit() {
    const local: Record<string, string> = {};
    rows.forEach((row, index) => {
      if (row.name.trim() === '') local[`items[${index}].name`] = 'Kalem adı zorunlu.';
      if (row.date === '') local[`items[${index}].expectedDate`] = 'Beklenen tarih zorunlu.';
      if (amounts[index] === null) local[`items[${index}].amount`] = 'Tutar geçerli bir sayı olmalı.';
    });
    if (Object.keys(local).length > 0) {
      setProblem(itemised(localProblem(local)));
      return;
    }
    setBusy(true);
    try {
      const saved = await savePlan(job.id, {
        items: rows.map((row, index) => ({
          ...(row.id === undefined ? {} : { id: row.id }),
          name: row.name.trim(),
          type: row.type,
          expectedDate: row.date,
          amount: amounts[index] ?? null,
        })),
        version: job.version,
      });
      onSaved(saved);
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const result = toFormProblem(error, known);
      if (result.conflict) onConflict();
      else setProblem(itemised(result));
    } finally {
      setBusy(false);
    }
  }

  const error = (index: number, field: string) => problem.fields[`items[${index}].${field}`];
  const cell = (index: number, field: string) => `${ids}-${index}-${field}`;
  const describedBy = (index: number, field: string) =>
    error(index, field) ? `${cell(index, field)}-error` : undefined;

  return (
    <form
      className="plan-editor"
      noValidate
      aria-label="Planı düzenle"
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      <ErrorSummary problem={problem} />
      <div className="card table-card">
        <table className="data-table">
          <caption className="sr-only">Gelir planı kalemleri</caption>
          <thead>
            <tr>
              <th scope="col">#</th>
              <th scope="col">Kalem</th>
              <th scope="col">Tür</th>
              <th scope="col">Beklenen tarih</th>
              <th scope="col">Tutar (₺)</th>
              <th scope="col">
                <span className="sr-only">Sil</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => (
              <tr key={row.key}>
                <td>{index + 1}</td>
                <td>
                  <input
                    id={cell(index, 'name')}
                    aria-label={`Kalem adı, satır ${index + 1}`}
                    aria-invalid={error(index, 'name') ? true : undefined}
                    aria-describedby={describedBy(index, 'name')}
                    value={row.name}
                    onChange={(event) => update(row.key, { name: event.target.value })}
                  />
                  {error(index, 'name') && (
                    <div className="ferr field-error" id={`${cell(index, 'name')}-error`}>
                      {error(index, 'name')}
                    </div>
                  )}
                </td>
                <td>
                  <select
                    id={cell(index, 'type')}
                    aria-label={`Tür, satır ${index + 1}`}
                    aria-invalid={error(index, 'type') ? true : undefined}
                    aria-describedby={describedBy(index, 'type')}
                    value={row.type}
                    onChange={(event) => update(row.key, { type: event.target.value as PlanItemType })}
                  >
                    {ITEM_TYPES.map((type) => (
                      <option key={type} value={type}>
                        {ITEM_TYPE_LABELS[type]}
                      </option>
                    ))}
                  </select>
                  {error(index, 'type') && (
                    <div className="ferr field-error" id={`${cell(index, 'type')}-error`}>
                      {error(index, 'type')}
                    </div>
                  )}
                </td>
                <td>
                  <input
                    id={cell(index, 'expectedDate')}
                    type="date"
                    aria-label={`Beklenen tarih, satır ${index + 1}`}
                    aria-invalid={error(index, 'expectedDate') ? true : undefined}
                    aria-describedby={describedBy(index, 'expectedDate')}
                    value={row.date}
                    onChange={(event) => update(row.key, { date: event.target.value })}
                  />
                  {error(index, 'expectedDate') && (
                    <div className="ferr field-error" id={`${cell(index, 'expectedDate')}-error`}>
                      {error(index, 'expectedDate')}
                    </div>
                  )}
                </td>
                <td>
                  <input
                    id={cell(index, 'amount')}
                    inputMode="decimal"
                    aria-label={`Tutar, satır ${index + 1}`}
                    aria-invalid={error(index, 'amount') ? true : undefined}
                    aria-describedby={describedBy(index, 'amount')}
                    readOnly={row.amountLocked}
                    className={row.amountLocked ? 'locked' : undefined}
                    value={row.amount}
                    onChange={(event) => update(row.key, { amount: event.target.value })}
                  />
                  {row.amountLocked && <div className="small">faturalı — tutar kilitli</div>}
                  {error(index, 'amount') && (
                    <div className="ferr field-error" id={`${cell(index, 'amount')}-error`}>
                      {error(index, 'amount')}
                    </div>
                  )}
                </td>
                <td>
                  <button
                    type="button"
                    className="btn btn-auto btn-sm btn-ghost"
                    disabled={row.hasInvoice}
                    aria-label={`Kalemi sil, satır ${index + 1}`}
                    title={row.hasInvoice ? 'Faturası olan kalem kaldırılamaz' : undefined}
                    onClick={() => setRows((current) => current.filter((r) => r.key !== row.key))}
                  >
                    Sil
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <button type="button" className="btn btn-auto btn-sm btn-ghost" onClick={addRow}>
        + Kalem ekle
      </button>
      <PlanDifferenceBar
        differenceKurus={difference}
        planText={planText}
        contractText={formatMoney(job.contractAmount)}
      />
      <div className="acts">
        <button type="button" className="btn btn-auto btn-sm btn-ghost" onClick={onCancel}>
          Vazgeç
        </button>
        <button
          type="submit"
          className="btn btn-auto btn-sm"
          disabled={busy || difference !== 0 || rows.length === 0}
          aria-busy={busy || undefined}
        >
          Planı kaydet
        </button>
      </div>
    </form>
  );
}
