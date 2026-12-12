import { useId } from 'react';
import type { TargetChange, TargetHistoryGroup } from '../../api/types';
import { InfoTag } from '../../ui/InfoTag';
import { MISSING, formatDateTime } from '../../ui/format';
import { HISTORY_FOOT, formatTableMoney, monthName } from './targetsLabels';

/** More changes than this in one save are collapsed behind a native disclosure (requirement 6). */
export const COLLAPSE_OVER = 3;

function ChangeLine({ change }: { change: TargetChange }) {
  return (
    <div className="c">
      <span>
        {monthName(change.month)}: {change.old === null ? MISSING : formatTableMoney(change.old)} →{' '}
        <b>{change.new === null ? MISSING : formatTableMoney(change.new)}</b>
      </span>
      {change.afterMonthStart && <InfoTag>ay başladıktan sonra</InfoTag>}
    </div>
  );
}

/**
 * The change history of the selected year (requirement 6, BR-11): newest first, one group per save headed "<gg.aa.yyyy ss:dd> · <ad soyad>"
 * in the organization's time zone; a save of more than three months is collapsed to "<n> ayın hedefi kaydedildi". Read-only by design.
 */
export function TargetHistory({
  year,
  history,
  timeZone,
  newestIsNew = false,
}: {
  year: number;
  history: readonly TargetHistoryGroup[];
  timeZone?: string;
  /** Right after a save that changed something: the top group is the one just written. */
  newestIsNew?: boolean;
}) {
  const headingId = useId();
  return (
    <section className="card side hist" aria-labelledby={headingId}>
      <h2 className="ch" id={headingId}>
        Değişiklik geçmişi — {year}
      </h2>
      {history.length === 0 && <div className="more">Henüz değişiklik yok.</div>}
      {history.map((group, index) => (
        <div key={`${group.savedAt}-${index}`} className={`hg${newestIsNew && index === 0 ? ' new' : ''}`}>
          <div className="hd">
            {formatDateTime(group.savedAt, timeZone)} · {group.actorName ?? MISSING}
            {newestIsNew && index === 0 && (
              <>
                {' '}
                <InfoTag>yeni</InfoTag>
              </>
            )}
          </div>
          {group.changes.length > COLLAPSE_OVER ? (
            <details>
              <summary>{group.changes.length} ayın hedefi kaydedildi</summary>
              {group.changes.map((change) => (
                <ChangeLine key={change.month} change={change} />
              ))}
            </details>
          ) : (
            group.changes.map((change) => <ChangeLine key={change.month} change={change} />)
          )}
        </div>
      ))}
      <div className="more">{HISTORY_FOOT}</div>
    </section>
  );
}
