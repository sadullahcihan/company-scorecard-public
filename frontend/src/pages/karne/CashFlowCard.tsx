import type { KarneCashFlow } from '../../api/types';
import { formatMoneyShort } from '../../ui/format';
import { CASH_FLOW_BASIS, CASH_FLOW_NOTES, splitMinus } from './karneFormat';

/**
 * Gelir − gider (spec 0015): the result as the main figure with the two parts under it, at most one note and the basis
 * line pinned to the card bottom, in the order of the mockup. Every number arrives from the server; the page only formats it. A negative result is a minus sign in ink, never
 * red, and is read as "eksi".
 */
export function CashFlowCard({ cashFlow }: { cashFlow: KarneCashFlow }) {
  const { negative, rest } = splitMinus(formatMoneyShort(cashFlow.result));
  return (
    <div className="card hero v2c">
      <div className="lbl">Gelir − gider</div>
      <div className="fig v">
        {negative && (
          <>
            <span aria-hidden="true">−</span>
            <span className="sr-only">eksi </span>
          </>
        )}
        {rest}
      </div>
      <div className="v2kl">
        <div>
          <span>Tahsil edilen</span>
          <b>{formatMoneyShort(cashFlow.collected)}</b>
        </div>
        <div>
          <span>Ödenen gider</span>
          <b>{formatMoneyShort(cashFlow.paidExpenses)}</b>
        </div>
      </div>
      {cashFlow.note && <div className="v2ln">{CASH_FLOW_NOTES[cashFlow.note]}</div>}
      <div className="v2gap" />
      <div className="v2bn">{CASH_FLOW_BASIS}</div>
    </div>
  );
}
