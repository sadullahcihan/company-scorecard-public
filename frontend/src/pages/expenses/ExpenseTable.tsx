import type { ExpenseItem, ExpensePeriodKey } from '../../api/types';
import { DataTable, type Column } from '../../ui/DataTable';
import { formatDate } from '../../ui/format';
import { expenseMeta, expenseTitle, paymentDetail } from './expenseLabels';
import { formatExpenseMoney, formatJobNumber, formatShortDate } from './expenseFormat';
import { PaymentPill } from './PaymentPill';

function columns(period: ExpensePeriodKey): Column<ExpenseItem>[] {
  return [
    {
      key: 'date',
      header: 'Tarih',
      // Months, quarters and years sit inside one year; "Tümü" needs the year (the mockup shows DD.MM).
      render: (expense) => (
        <span className="nowrap">
          {period === 'all' ? formatDate(expense.expenseDate) : formatShortDate(expense.expenseDate)}
        </span>
      ),
    },
    {
      key: 'expense',
      header: 'Gider',
      render: (expense) => (
        <div className="x-cell">
          <b>{expenseTitle(expense)}</b>
          <div className="small x-meta">{expenseMeta(expense)}</div>
        </div>
      ),
    },
    {
      key: 'job',
      header: 'İş',
      render: (expense) =>
        expense.job === null ? (
          <span className="small x-meta">Genel</span>
        ) : (
          <div className="x-cell">
            <b>{formatJobNumber(expense.job.number)}</b>
            <div className="small x-meta x-ell">{expense.job.title}</div>
          </div>
        ),
    },
    { key: 'amount', header: 'Tutar', amount: true, render: (expense) => formatExpenseMoney(expense.amount) },
    {
      key: 'payment',
      header: 'Ödeme',
      render: (expense) => (
        <div className="x-pay">
          <PaymentPill item={expense} />
          <div className="small x-meta">{paymentDetail(expense)}</div>
        </div>
      ),
    },
  ];
}

/** The expense table: the kit's DataTable with the mockup's five columns. */
export function ExpenseTable({
  rows,
  period,
  loading,
  selectedId,
  onSelect,
}: {
  rows: readonly ExpenseItem[];
  period: ExpensePeriodKey;
  loading: boolean;
  selectedId: string | null;
  onSelect: (expense: ExpenseItem) => void;
}) {
  // Loading draws bars only, no column header row (mockup 0010 Liste — Yükleniyor, spec 0014 CB-5).
  if (loading) {
    return (
      <div className="card table-card x-table-sk">
        <div aria-hidden="true">
          {[0, 1, 2, 3, 4].map((key) => (
            <div key={key} className="sk" />
          ))}
        </div>
        <span className="sr-only">Tablo yükleniyor</span>
      </div>
    );
  }

  return (
    <DataTable
      caption="Giderler"
      columns={columns(period)}
      rows={[...rows]}
      rowKey={(expense) => expense.id}
      rowLabel={(expense) => `${expenseTitle(expense)} ${formatExpenseMoney(expense.amount)}`}
      selectedKey={selectedId}
      onSelect={onSelect}
    />
  );
}
