import { useState, type Ref } from 'react';
import { Field } from '../../quotes/Field';
import { PASSWORD_MAX } from './usersLabels';

/**
 * The initial-password field with its "Göster" toggle (spec 0012, AC-14): hidden by default, `autocomplete="new-password"`, never prefilled.
 * The toggle is a button with `aria-pressed`; the text is not trimmed.
 */
export function PasswordField({
  id,
  label,
  value,
  onChange,
  error,
  help,
  disabled,
  inputRef,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  error?: string;
  help?: string;
  disabled: boolean;
  inputRef?: Ref<HTMLInputElement>;
}) {
  const [shown, setShown] = useState(false);
  return (
    <Field
      id={id}
      label={label}
      error={error}
      help={help}
      control={(props) => (
        <div className="usr-pw">
          <input
            {...props}
            ref={inputRef}
            type={shown ? 'text' : 'password'}
            value={value}
            disabled={disabled}
            autoComplete="new-password"
            spellCheck={false}
            maxLength={PASSWORD_MAX + 32}
            onChange={(event) => onChange(event.target.value)}
          />
          <button
            type="button"
            className="btn btn-auto btn-sm btn-ghost"
            aria-pressed={shown}
            disabled={disabled}
            onClick={() => setShown((current) => !current)}
          >
            Göster
          </button>
        </div>
      )}
    />
  );
}
