import { InfoTag } from '../../ui/InfoTag';
import './settings.css';

/**
 * A fact shown as a read-only field with a dashed "değiştirilemez" tag (spec 0011, requirement 4).
 * The input is focusable and read out as read-only; it never takes part in a save.
 */
export function ReadOnlyField({ id, label, value, hint }: { id: string; label: string; value: string; hint: string }) {
  const hintId = `${id}-hint`;
  return (
    <div className="fld">
      <label htmlFor={id}>{label}</label>
      <div className="ro">
        <input id={id} type="text" value={value} readOnly aria-describedby={hintId} />
        <InfoTag>değiştirilemez</InfoTag>
      </div>
      <div className="hint" id={hintId}>
        {hint}
      </div>
    </div>
  );
}
