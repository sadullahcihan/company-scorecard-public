import { useId } from 'react';
import { ROLE_CHOICES, ROLE_TEXTS } from './usersLabels';

/**
 * The role as a radio group of four cards (2 × 2), each with a one-line description (spec 0012, User experience). A `fieldset` with a legend;
 * an invalid group is `aria-invalid` and tied to its message. `current` marks the user's present role (" · şu anki") in the role-change dialog.
 */
export function RoleChoice({
  value,
  onChange,
  error,
  current,
  disabled,
  firstRef,
}: {
  value: string;
  onChange: (role: string) => void;
  error?: string;
  current?: string;
  disabled: boolean;
  /** The first radio, so a refused save can move focus into the group. */
  firstRef?: (element: HTMLInputElement | null) => void;
}) {
  const name = useId();
  const messageId = `${name}-message`;
  return (
    <fieldset
      className="usr-roles"
      disabled={disabled}
      aria-invalid={error !== undefined ? true : undefined}
      aria-describedby={error !== undefined ? messageId : undefined}
    >
      <legend>Rol</legend>
      <div className="usr-role-grid">
        {ROLE_CHOICES.map((choice, index) => (
          <label key={choice.value} className={`usr-role${value === choice.value ? ' on' : ''}`}>
            <input
              ref={index === 0 ? firstRef : undefined}
              type="radio"
              name={name}
              value={choice.value}
              checked={value === choice.value}
              onChange={() => onChange(choice.value)}
            />
            <span className="usr-role-text">
              <b>
                {choice.label}
                {current === choice.value && <span className="usr-cur">{ROLE_TEXTS.current}</span>}
              </b>
              <small>{choice.description}</small>
            </span>
          </label>
        ))}
      </div>
      {error !== undefined && (
        <div className="field-error" id={messageId}>
          {error}
        </div>
      )}
    </fieldset>
  );
}
