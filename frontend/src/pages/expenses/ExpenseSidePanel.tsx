import type { ReactNode } from 'react';
import type { ExpenseItem } from '../../api/types';
import { formatDate } from '../../ui/format';
import { expenseTitle } from './expenseLabels';
import { formatJobNumber } from './expenseFormat';

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <span>{label}</span>
      {children}
    </div>
  );
}

/** Facts of the selected expense; the write actions (Düzenle, Ödendi işaretle) arrive as `actions` for Owner and Finance only. */
export function ExpenseSidePanel({ expense, actions }: { expense: ExpenseItem; actions?: ReactNode }) {
  const paid = expense.paymentStatus === 'PAID';
  return (
    <aside aria-label="Gider ayrıntısı">
      <div className="card side">
        <div className="ch">{expenseTitle(expense)}</div>
        <div className="kvl">
          {expense.supplier !== null && (
            <Row label="Tedarikçi">
              <b>{expense.supplier}</b>
            </Row>
          )}
          <Row label="Kategori">
            <b>{expense.categoryName}</b>
          </Row>
          <Row label="İş">
            <b>
              {expense.job === null ? 'Genel gider' : `${formatJobNumber(expense.job.number)} · ${expense.job.title}`}
            </b>
          </Row>
          <Row label={paid ? 'Ödeme' : 'Vade'}>
            <b>{formatDate(paid ? expense.paidOn : expense.dueOn)}</b>
          </Row>
        </div>
        {actions}
      </div>
    </aside>
  );
}
