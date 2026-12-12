import { useId, useRef, useState, type ReactNode } from 'react';
import { SessionExpiredError } from '../../api/client';
import { createCustomer } from '../../api/quotes';
import type { Customer } from '../../api/types';
import { ErrorSummary, Field } from './Field';
import { NO_PROBLEM, localProblem, toFormProblem, type FormProblem } from './formErrors';

const KNOWN = ['title', 'contact', 'tags'];

/** Splits the comma-separated tag text; empty pieces are dropped. */
export function parseTags(text: string): string[] {
  return text
    .split(',')
    .map((tag) => tag.trim())
    .filter((tag) => tag !== '');
}

export interface CustomerDialogParts {
  readonly title: string;
  readonly body: ReactNode;
  readonly footer: ReactNode;
  /** Back to an empty form (called when the customer panel is opened). */
  readonly reset: () => void;
  /** Moves focus to the first field (called after the panel is shown). */
  readonly focusFirst: () => void;
}

/**
 * "Yeni müşteri" (spec 0006, AC-3): the content of the dialog. It is shown inside the quote form's
 * own dialog (one modal, so focus trap and focus return keep working) and swaps with the quote fields.
 */
export function useCustomerDialog({
  onCreated,
  onCancel,
}: {
  onCreated: (customer: Customer) => void;
  onCancel: () => void;
}): CustomerDialogParts {
  const ids = useId();
  const titleRef = useRef<HTMLInputElement>(null);
  const [title, setTitle] = useState('');
  const [contact, setContact] = useState('');
  const [tags, setTags] = useState('');
  const [problem, setProblem] = useState<FormProblem>(NO_PROBLEM);
  const [busy, setBusy] = useState(false);

  const reset = () => {
    setTitle('');
    setContact('');
    setTags('');
    setProblem(NO_PROBLEM);
    setBusy(false);
  };

  async function submit() {
    if (title.trim() === '') {
      setProblem(localProblem({ title: 'Unvan gerekli.' }));
      titleRef.current?.focus();
      return;
    }
    setBusy(true);
    try {
      const customer = await createCustomer({
        title: title.trim(),
        contact: contact.trim() || null,
        tags: parseTags(tags),
      });
      onCreated(customer);
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      setProblem(toFormProblem(error, KNOWN));
    } finally {
      setBusy(false);
    }
  }

  const body = (
    <form
      id={`${ids}-customer`}
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      <ErrorSummary problem={problem} />
      <div className="frow">
        <Field
          id={`${ids}-title`}
          label="Unvan"
          error={problem.fields.title}
          control={(props) => (
            <input {...props} ref={titleRef} value={title} onChange={(e) => setTitle(e.target.value)} />
          )}
        />
        <Field
          id={`${ids}-contact`}
          label="İletişim"
          error={problem.fields.contact}
          control={(props) => <input {...props} value={contact} onChange={(e) => setContact(e.target.value)} />}
        />
      </div>
      <Field
        id={`${ids}-tags`}
        label="Etiketler"
        error={problem.fields.tags}
        help="Virgülle ayır."
        control={(props) => <input {...props} value={tags} onChange={(e) => setTags(e.target.value)} />}
      />
      <p className="small">Aynı unvanla ikinci müşteri açılamaz (büyük/küçük harf duyarsız).</p>
    </form>
  );

  const footer = (
    <>
      <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onCancel}>
        Vazgeç
      </button>
      <button
        className="btn btn-auto btn-sm"
        type="submit"
        form={`${ids}-customer`}
        disabled={busy}
        aria-busy={busy || undefined}
      >
        Müşteriyi ekle
      </button>
    </>
  );

  return { title: 'Yeni müşteri', body, footer, reset, focusFirst: () => titleRef.current?.focus() };
}
