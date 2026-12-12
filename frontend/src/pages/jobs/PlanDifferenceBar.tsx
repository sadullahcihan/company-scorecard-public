import { formatKurus } from './planMath';

/** The running plan sum against the contract: green when equal, red with the text "Fark: … eksik/fazla" otherwise. */
export function PlanDifferenceBar({
  differenceKurus,
  planText,
  contractText,
}: {
  differenceKurus: number;
  planText: string;
  contractText: string;
}) {
  if (differenceKurus === 0) {
    return (
      <div className="mm ok" role="status">
        Plan toplamı {planText} · Sözleşme {contractText} · sözleşmeyle eşit ✓
      </div>
    );
  }
  return (
    <div className="mm bad alert err" role="alert">
      <span>
        <b>Plan toplamı {planText}</b> · Sözleşme {contractText} ·{' '}
        <b>
          Fark: {formatKurus(differenceKurus)} {differenceKurus > 0 ? 'eksik' : 'fazla'}
        </b>
      </span>{' '}
      <span>Toplam sözleşmeye eşit olmadan kaydedilemez.</span>
    </div>
  );
}
