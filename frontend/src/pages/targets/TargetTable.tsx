import type { TargetMonth, TargetQuarter, TargetYear } from '../../api/types';
import { InfoTag } from '../../ui/InfoTag';
import { MISSING } from '../../ui/format';
import { formatDifference, formatPercent, formatTableMoney, monthName } from './targetsLabels';

function Difference({ value }: { value: number | null }) {
  const { sign, text } = formatDifference(value);
  // A negative difference is a minus sign in ink, never red (spec 0015 Q6); the sign carries the name "eksi".
  return (
    <td>
      {sign === '−' ? <span aria-label="eksi">−</span> : sign}
      {text}
    </td>
  );
}

type Row = Pick<TargetMonth, 'target' | 'collected' | 'difference' | 'percent' | 'previousYearCollected'>;

function Cells({ row, monthRow }: { row: Row; monthRow: boolean }) {
  return (
    <>
      <td className={monthRow ? 'amt' : undefined}>
        {row.target === null ? monthRow ? <span className="m">hedef yok</span> : MISSING : formatTableMoney(row.target)}
      </td>
      <td className={monthRow ? 'amt' : undefined}>{formatTableMoney(row.collected)}</td>
      <Difference value={row.difference} />
      <td>{formatPercent(row.percent)}</td>
      <td className="m">{formatTableMoney(row.previousYearCollected)}</td>
    </>
  );
}

function QuarterRow({ quarter }: { quarter: TargetQuarter }) {
  return (
    <tr className="q">
      <td>{quarter.quarter}. çeyrek</td>
      <Cells row={quarter} monthRow={false} />
    </tr>
  );
}

/**
 * The read table of one year (requirements 2 and 3): one row per month, a subtotal after each quarter and "Yıl toplamı". Every value is
 * the server's; a dash is what the server left null (no target, not begun, no percentage).
 */
export function TargetTable({ data }: { data: TargetYear }) {
  const { year, months, quarters, totals } = data;
  return (
    <div className="card">
      <table className="ttab">
        <caption className="sr-only">{year} aylık hedef ve tahsil edilen</caption>
        <thead>
          <tr>
            <th scope="col">Ay</th>
            <th scope="col">Hedef</th>
            <th scope="col">Tahsil edilen</th>
            <th scope="col">Fark</th>
            <th scope="col">%</th>
            <th scope="col">Geçen yıl ({year - 1})</th>
          </tr>
        </thead>
        <tbody>
          {quarters.map((quarter) => (
            <QuarterBlock
              key={quarter.quarter}
              quarter={quarter}
              months={months.slice((quarter.quarter - 1) * 3, quarter.quarter * 3)}
            />
          ))}
          <tr className="y">
            <td>Yıl toplamı</td>
            <Cells row={totals} monthRow={false} />
          </tr>
        </tbody>
      </table>
    </div>
  );
}

function QuarterBlock({ quarter, months }: { quarter: TargetQuarter; months: readonly TargetMonth[] }) {
  return (
    <>
      {months.map((month) => (
        <tr key={month.month}>
          <td>
            {monthName(month.month)}
            {month.inProgress && (
              <>
                {' '}
                <InfoTag>devam ediyor</InfoTag>
              </>
            )}
          </td>
          <Cells row={month} monthRow />
        </tr>
      ))}
      <QuarterRow quarter={quarter} />
    </>
  );
}
