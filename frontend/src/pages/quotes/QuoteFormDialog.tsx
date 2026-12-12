import { useEffect, useId, useRef, useState } from 'react';
import { SessionExpiredError } from '../../api/client';
import { createQuote, listCustomers, updateQuote } from '../../api/quotes';
import type { Customer, QuoteDetail, QuoteWriteBody } from '../../api/types';
import { Dialog } from '../../ui/Dialog';
import { useCustomerDialog } from './CustomerDialog';
import { ErrorSummary, Field } from './Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from './formErrors';
import { formatAmountInput } from './quoteLabels';
import { parseAmount } from './parseAmount';

const KNOWN = ['customerId', 'title', 'amount', 'validUntil', 'scopeNote'];

/**
 * "Yeni teklif" and "Taslağı düzenle" (spec 0006, requirements 2 and 3). The customer form is a second
 * panel of the same dialog, so one modal keeps focus and returns it to the opener when it closes.
 */
export function QuoteFormDialog({
  draft,
  responsibleName,
  onClose,
  onSaved,
  onConflict,
}: {
  /** The draft being edited; absent for a new quote. */
  draft?: QuoteDetail;
  responsibleName: string;
  onClose: () => void;
  onSaved: (quote: QuoteDetail) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [customers, setCustomers] = useState<readonly Customer[]>([]);
  const [customerId, setCustomerId] = useState(draft?.customer.id ?? '');
  const [title, setTitle] = useState(draft?.title ?? '');
  const [amount, setAmount] = useState(draft ? formatAmountInput(draft.amount) : '');
  const [validUntil, setValidUntil] = useState(draft?.validUntil ?? '');
  const [scopeNote, setScopeNote] = useState(draft?.scopeNote ?? '');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);
  const [addingCustomer, setAddingCustomer] = useState(false);
  const customerSelect = useRef<HTMLSelectElement>(null);
  const customerLink = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    const controller = new AbortController();
    listCustomers(controller.signal).then(
      (list) => setCustomers(list.items),
      () => undefined,
    );
    return () => controller.abort();
  }, []);

  const customerPanel = useCustomerDialog({
    onCancel: () => {
      setAddingCustomer(false);
    },
    onCreated: (customer) => {
      setCustomers((current) => [...current, customer].sort((a, b) => a.title.localeCompare(b.title, 'tr-TR')));
      setCustomerId(customer.id);
      setAddingCustomer(false);
    },
  });

  // Focus follows the swap: first field of the customer form in, the customer select back out.
  const firstRun = useRef(true);
  useEffect(() => {
    if (firstRun.current) {
      firstRun.current = false;
      return;
    }
    if (addingCustomer) customerPanel.focusFirst();
    else (customerSelect.current ?? customerLink.current)?.focus();
  }, [addingCustomer]);

  const knownCustomer = customers.some((customer) => customer.id === customerId);
  const options =
    knownCustomer || draft === undefined ? customers : [...customers, { ...draft.customer, contact: null, tags: [] }];

  async function submit() {
    const parsed = parseAmount(amount);
    if (parsed === null) {
      setProblem(localProblem({ amount: 'Tutar geçerli bir sayı olmalı.' }));
      return;
    }
    const body: QuoteWriteBody = {
      customerId: customerId === '' ? null : customerId,
      title: title.trim(),
      amount: parsed,
      validUntil: validUntil === '' ? null : validUntil,
      scopeNote: scopeNote.trim() === '' ? null : scopeNote.trim(),
    };
    setBusy(true);
    try {
      const saved = draft ? await updateQuote(draft.id, body, draft.version) : await createQuote(body);
      onSaved(saved);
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
  const quoteBody = (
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
          id={`${ids}-customer`}
          label="Müşteri"
          error={f.customerId}
          help={
            <>
              Listede yoksa:{' '}
              <button
                ref={customerLink}
                className="link"
                type="button"
                onClick={() => {
                  customerPanel.reset();
                  setAddingCustomer(true);
                }}
              >
                + Yeni müşteri
              </button>
            </>
          }
          control={(props) => (
            <select {...props} ref={customerSelect} value={customerId} onChange={(e) => setCustomerId(e.target.value)}>
              <option value="">Müşteri seç…</option>
              {options.map((customer) => (
                <option key={customer.id} value={customer.id}>
                  {customer.title}
                </option>
              ))}
            </select>
          )}
        />
        <Field
          id={`${ids}-title`}
          label="Başlık"
          error={f.title}
          control={(props) => <input {...props} value={title} onChange={(e) => setTitle(e.target.value)} />}
        />
      </div>
      <div className="frow">
        <Field
          id={`${ids}-amount`}
          label="Tutar (₺, KDV hariç)"
          error={f.amount}
          control={(props) => (
            <input {...props} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
          )}
        />
        <Field
          id={`${ids}-valid`}
          label="Geçerlilik tarihi"
          error={f.validUntil}
          control={(props) => (
            <input {...props} type="date" value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
          )}
        />
      </div>
      <Field
        id={`${ids}-scope`}
        label="Kapsam notu"
        error={f.scopeNote}
        control={(props) => (
          <textarea {...props} rows={3} value={scopeNote} onChange={(e) => setScopeNote(e.target.value)} />
        )}
      />
      <p className="small">
        {draft
          ? 'Taslakta düzenleme R0’ın üzerine yazar.'
          : `Teklif TASLAK olarak açılır; numarası kaydedilince verilir. Sorumlu: ${responsibleName}.`}
      </p>
    </form>
  );

  const quoteFooter = (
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
        {draft ? 'Kaydet' : 'Taslak olarak kaydet'}
      </button>
    </>
  );

  return (
    <Dialog
      open
      title={addingCustomer ? customerPanel.title : draft ? `Taslağı düzenle — ${draft.number}` : 'Yeni teklif'}
      onClose={addingCustomer ? () => setAddingCustomer(false) : onClose}
      footer={addingCustomer ? customerPanel.footer : quoteFooter}
    >
      {addingCustomer ? customerPanel.body : quoteBody}
    </Dialog>
  );
}
