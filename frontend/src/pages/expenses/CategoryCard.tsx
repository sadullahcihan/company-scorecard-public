import type { ExpenseTotals } from '../../api/types';
import { formatExpenseMoney } from './expenseFormat';

/**
 * "Kategoriye göre": the API's category totals with a thin proportion bar under each amount. The bar is decorative
 * (the amount is text); its length is worked out by CSS from the two figures the API sent — the largest category and
 * this one — so nothing is added or divided here (spec 0010, AC-7).
 */
export function CategoryCard({ totals, onManage }: { totals: ExpenseTotals; onManage?: () => void }) {
  const largest = totals.byCategory.reduce((max, entry) => (entry.amount > max ? entry.amount : max), 0);
  return (
    <section className="card side" aria-label="Kategoriye göre">
      <div className="ch chh">
        <span>Kategoriye göre</span>
        {onManage && (
          <button className="lnk" type="button" onClick={onManage}>
            Kategorileri yönet
          </button>
        )}
      </div>
      <ul className="kvb">
        {totals.byCategory.map((entry) => (
          <li key={entry.categoryId}>
            <div className="kr">
              <span>{entry.name}</span>
              <b>{formatExpenseMoney(entry.amount)}</b>
            </div>
            <div className="meter" aria-hidden="true">
              <i style={{ '--v': entry.amount, '--t': largest } as React.CSSProperties} />
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
