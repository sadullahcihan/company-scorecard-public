import type { JobHistoryEntry } from '../../api/types';
import { formatDateTime } from '../../ui/format';
import { describeEvent } from './jobLabels';

/** The job's latest events, newest first; no actor = "Sistem". */
export function HistoryList({ entries, timeZone }: { entries: readonly JobHistoryEntry[]; timeZone?: string }) {
  return (
    <section className="card" aria-labelledby="job-history-title">
      <h2 className="ch" id="job-history-title">
        Geçmiş
      </h2>
      <ol className="rev">
        {entries.map((entry, index) => (
          <li key={`${entry.at}-${index}`}>
            <div>
              <b>{describeEvent(entry)}</b>
              <div className="small">
                {formatDateTime(entry.at, timeZone)} · {entry.by?.fullName ?? 'Sistem'}
              </div>
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}
