import type { ExpenseItem } from '../../api/types';

/** The write actions of the selected expense (Owner and Finance only): Düzenle, and Ödendi işaretle until it is paid. */
export function ExpenseActions({
  expense,
  error,
  onEdit,
  onPay,
}: {
  expense: ExpenseItem;
  error: string | null;
  onEdit: () => void;
  onPay: () => void;
}) {
  return (
    <>
      {error !== null && (
        <div className="alert err side-error" role="alert">
          {error}
        </div>
      )}
      <div className="acts">
        <button className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onEdit}>
          Düzenle
        </button>
        {expense.paymentStatus !== 'PAID' && (
          <button className="btn btn-auto btn-sm" type="button" onClick={onPay}>
            Ödendi işaretle
          </button>
        )}
      </div>
    </>
  );
}
