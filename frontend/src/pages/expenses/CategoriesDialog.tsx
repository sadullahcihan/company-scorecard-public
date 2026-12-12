import { useEffect, useId, useRef, useState } from 'react';
import { ApiError, SessionExpiredError } from '../../api/client';
import { createExpenseCategory, deleteExpenseCategory, renameExpenseCategory } from '../../api/expenses';
import type { ExpenseCategory } from '../../api/types';
import { ConfirmDialog } from '../../ui/ConfirmDialog';
import { Dialog } from '../../ui/Dialog';
import { Field } from '../quotes/Field';
import { toExpenseProblem } from './expenseProblem';
import { ExpenseConflictDialog } from './ExpenseConflictDialog';

type View =
  | { readonly kind: 'list' }
  | { readonly kind: 'confirm'; readonly category: ExpenseCategory }
  | { readonly kind: 'refused'; readonly category: ExpenseCategory }
  | { readonly kind: 'conflict' };

/** `N gider` or `kullanılmıyor`; Sales never sees this dialog, but a null count (hidden) shows nothing. */
function usage(category: ExpenseCategory): string {
  if (category.expenseCount === null) return '';
  return category.expenseCount > 0 ? `${category.expenseCount} gider` : 'kullanılmıyor';
}

const isUsed = (category: ExpenseCategory) => (category.expenseCount ?? 0) > 0;

/**
 * "Gider kategorileri": add, rename and delete (spec 0010, requirement 7, AC-11). A category in use cannot be deleted
 * (its button is off and the API refuses it however the request arrives); the confirmation and the refusal replace
 * the list as in the mockup, so one modal at a time keeps focus. `onChanged` reloads the list and the page.
 */
export function CategoriesDialog({
  categories,
  onChanged,
  onClose,
}: {
  categories: readonly ExpenseCategory[];
  onChanged: () => void;
  onClose: () => void;
}) {
  const ids = useId();
  const [view, setView] = useState<View>({ kind: 'list' });
  const [renameId, setRenameId] = useState<string | null>(null);
  const [renameText, setRenameText] = useState('');
  const [renameError, setRenameError] = useState<string | null>(null);
  const [addText, setAddText] = useState('');
  const [addError, setAddError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const renameInput = useRef<HTMLInputElement>(null);
  const addInput = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (renameId !== null) renameInput.current?.focus();
  }, [renameId, renameError]);
  useEffect(() => {
    if (addError !== null) addInput.current?.focus();
  }, [addError]);

  const backToList = () => {
    setView({ kind: 'list' });
    setRenameId(null);
    setMessage(null);
  };

  async function add() {
    setBusy(true);
    setAddError(null);
    setMessage(null);
    try {
      await createExpenseCategory(addText.trim());
      setAddText('');
      onChanged();
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const problem = toExpenseProblem(error, ['name']);
      if (problem.conflict) setView({ kind: 'conflict' });
      else setAddError(problem.fields.name ?? problem.summary ?? 'İşlem tamamlanamadı.');
    } finally {
      setBusy(false);
    }
  }

  async function rename(category: ExpenseCategory) {
    setBusy(true);
    setRenameError(null);
    try {
      await renameExpenseCategory(category.id, renameText.trim(), category.version);
      setRenameId(null);
      onChanged();
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      const problem = toExpenseProblem(error, ['name']);
      if (problem.conflict) setView({ kind: 'conflict' });
      else setRenameError(problem.fields.name ?? problem.summary ?? 'İşlem tamamlanamadı.');
    } finally {
      setBusy(false);
    }
  }

  async function remove(category: ExpenseCategory) {
    setBusy(true);
    try {
      await deleteExpenseCategory(category.id, category.version);
      backToList();
      onChanged();
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      if (error instanceof ApiError && error.status === 409) setView({ kind: 'conflict' });
      else if (error instanceof ApiError && error.status === 400) setView({ kind: 'refused', category });
      else if (error instanceof ApiError && error.status === 404) {
        backToList();
        onChanged();
      } else {
        backToList();
        setMessage('İşlem şu an tamamlanamadı. Biraz sonra yeniden dene.');
      }
    } finally {
      setBusy(false);
    }
  }

  if (view.kind === 'confirm') {
    const { category } = view;
    return (
      <ConfirmDialog
        open
        title={`${category.name} kategorisi silinsin mi?`}
        message="Bu kategoriyi hiçbir gider kullanmıyor. Silme olay kaydına yazılır."
        confirmLabel="Kategoriyi sil"
        onConfirm={() => void remove(category)}
        onCancel={backToList}
      />
    );
  }

  if (view.kind === 'refused') {
    const { category } = view;
    const refresh = () => {
      backToList();
      onChanged();
    };
    return (
      <Dialog
        open
        role="alertdialog"
        title="Kategori silinemedi"
        onClose={refresh}
        footer={
          <button className="btn btn-auto btn-sm" type="button" onClick={refresh}>
            Listeyi yenile
          </button>
        }
      >
        <div className="alert err" role="alert">
          {category.name} kategorisi bu arada bir gider tarafından kullanılmaya başlandı; silinmedi.
        </div>
        <p className="small">Listeyi yenile. Kullanımdaki kategori yalnız yeniden adlandırılabilir.</p>
      </Dialog>
    );
  }

  if (view.kind === 'conflict') {
    return (
      <ExpenseConflictDialog
        subject="category"
        onRefresh={() => {
          backToList();
          onChanged();
        }}
      />
    );
  }

  return (
    <Dialog
      open
      title="Gider kategorileri"
      onClose={onClose}
      footer={
        <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onClose}>
          Kapat
        </button>
      }
    >
      <p className="small x-intro">
        Kullanımdaki kategori silinemez; adı değiştirilebilir. Ad değişikliği eski giderlere de yansır.
      </p>
      {message !== null && (
        <div className="alert err" role="alert">
          {message}
        </div>
      )}
      {categories.length > 0 ? (
        <ul className="cl" aria-label="Kategoriler">
          {categories.map((category) => {
            const editing = renameId === category.id;
            return (
              <li key={category.id}>
                <div>
                  {editing ? (
                    <div className="f x-flush">
                      <input
                        ref={renameInput}
                        aria-label="Yeni ad"
                        value={renameText}
                        aria-invalid={renameError !== null ? true : undefined}
                        aria-describedby={renameError !== null ? `${ids}-rename-error` : undefined}
                        onChange={(event) => setRenameText(event.target.value)}
                        onKeyDown={(event) => {
                          if (event.key === 'Enter') {
                            event.preventDefault();
                            void rename(category);
                          }
                        }}
                      />
                      {renameError !== null && (
                        <div className="field-error" id={`${ids}-rename-error`}>
                          {renameError}
                        </div>
                      )}
                    </div>
                  ) : (
                    <b>{category.name}</b>
                  )}
                </div>
                <span className="small x-meta">{usage(category)}</span>
                <span className="ca">
                  {editing ? (
                    <>
                      <button
                        className="btn btn-auto btn-sm"
                        type="button"
                        disabled={busy}
                        aria-busy={busy || undefined}
                        onClick={() => void rename(category)}
                      >
                        Kaydet
                      </button>
                      <button
                        className="btn btn-auto btn-sm btn-ghost"
                        type="button"
                        onClick={() => {
                          setRenameId(null);
                          setRenameError(null);
                        }}
                      >
                        Vazgeç
                      </button>
                    </>
                  ) : (
                    <>
                      <button
                        className="btn btn-auto btn-sm btn-ghost"
                        type="button"
                        aria-label={`${category.name} kategorisini yeniden adlandır`}
                        onClick={() => {
                          setRenameId(category.id);
                          setRenameText(category.name);
                          setRenameError(null);
                        }}
                      >
                        Yeniden adlandır
                      </button>
                      <button
                        className="btn btn-auto btn-sm btn-ghost"
                        type="button"
                        disabled={isUsed(category)}
                        aria-label={`${category.name} kategorisini sil`}
                        onClick={() => setView({ kind: 'confirm', category })}
                      >
                        Sil
                      </button>
                    </>
                  )}
                </span>
              </li>
            );
          })}
        </ul>
      ) : (
        <div className="card empty-note">
          <h3>Kategori yok</h3>
          <p>Gider eklemek için en az bir kategori gerekir. Aşağıdan ekle.</p>
        </div>
      )}
      <form
        className="x-addrow"
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          void add();
        }}
      >
        <Field
          id={`${ids}-new`}
          label="Yeni kategori"
          error={addError ?? undefined}
          control={(props) => (
            <input
              {...props}
              ref={addInput}
              placeholder={categories.length === 0 ? 'Örn. Personel' : 'Örn. Sigorta'}
              value={addText}
              onChange={(event) => setAddText(event.target.value)}
            />
          )}
        />
        <button className="btn btn-auto btn-sm" type="submit" disabled={busy} aria-busy={busy || undefined}>
          Ekle
        </button>
      </form>
    </Dialog>
  );
}
