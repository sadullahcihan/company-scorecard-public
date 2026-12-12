import { useEffect, useRef, useState, type FormEvent, type ReactNode, type RefObject } from 'react';
import { changePassword } from '../../api/account';
import { ApiError, SessionExpiredError } from '../../api/client';
import type { LoginResponse } from '../../api/types';
import { replaceSession } from '../../auth/session';
import { Field } from '../quotes/Field';
import { ACCOUNT_TEXTS, BANNERS, FORCED_TEXTS, PASSWORD_TEXTS } from './accountLabels';
import {
  EMPTY_PASSWORDS,
  PASSWORD_FIELDS,
  PASSWORD_MAX,
  checkPasswords,
  firstRefused,
  type PasswordErrors,
  type PasswordFieldName,
  type PasswordValues,
} from './passwordRules';
import './account.css';

/** `account`: the Hesabım card. `forced`: the "Şifreni belirle" card in the sign-in layout (spec 0017, requirement 6). */
export type PasswordFormVariant = 'account' | 'forced';

type Phase = 'idle' | 'saving' | 'changed' | 'locked' | 'failed';

const IDS: Readonly<Record<PasswordFieldName, string>> = {
  currentPassword: 'pw-current',
  newPassword: 'pw-new',
  newPasswordRepeat: 'pw-repeat',
};

/** One password field with its own "Göster" toggle (`aria-pressed`); never prefilled; the text is not trimmed. */
function PasswordInput({
  name,
  label,
  value,
  error,
  help,
  disabled,
  autoComplete,
  inputRef,
  onChange,
}: {
  name: PasswordFieldName;
  label: string;
  value: string;
  error?: string;
  help?: string;
  disabled: boolean;
  autoComplete: 'current-password' | 'new-password';
  inputRef: RefObject<HTMLInputElement | null>;
  onChange: (value: string) => void;
}) {
  const [shown, setShown] = useState(false);
  return (
    <Field
      id={IDS[name]}
      label={label}
      error={error}
      help={help}
      control={(props) => (
        <div className="pwc-row">
          <input
            {...props}
            ref={inputRef}
            name={name}
            type={shown ? 'text' : 'password'}
            value={value}
            disabled={disabled}
            autoComplete={autoComplete}
            spellCheck={false}
            maxLength={PASSWORD_MAX + 32}
            onChange={(event) => onChange(event.target.value)}
          />
          <button
            type="button"
            className="btn btn-auto btn-sm btn-ghost"
            aria-pressed={shown}
            aria-label={`${PASSWORD_TEXTS.show}: ${label}`}
            disabled={disabled}
            onClick={() => setShown((current) => !current)}
          >
            {PASSWORD_TEXTS.show}
          </button>
        </div>
      )}
    />
  );
}

function Banner({
  variant,
  title,
  body,
  bannerRef,
}: {
  variant: 'ok' | 'err';
  title: string;
  body: string;
  bannerRef: RefObject<HTMLDivElement | null>;
}) {
  return (
    <div ref={bannerRef} tabIndex={-1} className={`alert ${variant}`} role={variant === 'ok' ? 'status' : 'alert'}>
      <b>{title}</b> {body}
    </div>
  );
}

/**
 * The password change form of Hesabım and of "Şifreni belirle" (spec 0017, requirements 2–4, 6 and 18): the rules are checked
 * here and on the server; a wrong current password empties and focuses that field; the lock and a failure are banners; while
 * saving everything is disabled and a double click sends one request. On success the replacement token is kept (plan R3).
 */
export function PasswordChangeForm({
  variant,
  intro,
  onChanged,
  onSignOut,
}: {
  variant: PasswordFormVariant;
  /** The "Şifreni belirle" heading, lead and identity chip, drawn inside the card above the fields. */
  intro?: ReactNode;
  onChanged?: (session: LoginResponse) => void;
  onSignOut?: () => void;
}) {
  const forced = variant === 'forced';
  const [values, setValues] = useState<PasswordValues>(EMPTY_PASSWORDS);
  const [errors, setErrors] = useState<PasswordErrors>({});
  const [phase, setPhase] = useState<Phase>('idle');
  const [focusRequest, setFocusRequest] = useState<{ target: PasswordFieldName | 'banner'; n: number } | null>(null);
  const inFlight = useRef(false);
  const bannerRef = useRef<HTMLDivElement>(null);
  const refs = {
    currentPassword: useRef<HTMLInputElement>(null),
    newPassword: useRef<HTMLInputElement>(null),
    newPasswordRepeat: useRef<HTMLInputElement>(null),
  };

  useEffect(() => {
    if (focusRequest === null) return;
    if (focusRequest.target === 'banner') bannerRef.current?.focus();
    else refs[focusRequest.target].current?.focus();
    // The refs are stable; only a new request moves the focus.
  }, [focusRequest]);

  const focus = (target: PasswordFieldName | 'banner') =>
    setFocusRequest((current) => ({ target, n: (current?.n ?? 0) + 1 }));

  const set = (name: PasswordFieldName) => (value: string) => setValues((current) => ({ ...current, [name]: value }));

  const onSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (inFlight.current) return;
    const refused = checkPasswords(values);
    const first = firstRefused(refused);
    if (first !== null) {
      setErrors(refused);
      setPhase('idle');
      focus(first);
      return;
    }
    inFlight.current = true;
    setErrors({});
    setPhase('saving');
    try {
      const session = await changePassword(values);
      replaceSession(session.accessToken, session.expiresAt);
      setValues(EMPTY_PASSWORDS);
      setPhase('changed');
      if (!forced) focus('banner');
      onChanged?.(session);
    } catch (error) {
      if (error instanceof SessionExpiredError) return; // already on the way to sign-in
      if (error instanceof ApiError && error.status === 429) {
        setValues((current) => ({ ...current, currentPassword: '' }));
        setPhase('locked');
        focus('banner');
      } else if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        const server: PasswordErrors = {};
        for (const field of PASSWORD_FIELDS) {
          const message = error.fieldErrors[field]?.[0];
          if (message !== undefined) server[field] = message;
        }
        // A wrong current (or initial) password: that field is emptied and focused, the new ones are kept (requirement 4).
        if (server.currentPassword !== undefined) setValues((current) => ({ ...current, currentPassword: '' }));
        setErrors(server);
        setPhase('idle');
        focus(firstRefused(server) ?? 'banner');
      } else {
        setPhase('failed');
        focus('banner');
      }
    } finally {
      inFlight.current = false;
    }
  };

  const saving = phase === 'saving';
  const banner =
    phase === 'changed' && !forced ? (
      <Banner variant="ok" bannerRef={bannerRef} {...BANNERS.changed} />
    ) : phase === 'locked' ? (
      <Banner variant="err" bannerRef={bannerRef} {...BANNERS.locked} />
    ) : phase === 'failed' ? (
      <Banner variant="err" bannerRef={bannerRef} {...BANNERS.failed} />
    ) : null;

  const fields = (
    <>
      <PasswordInput
        name="currentPassword"
        label={forced ? FORCED_TEXTS.current : ACCOUNT_TEXTS.current}
        value={values.currentPassword}
        error={errors.currentPassword}
        disabled={saving}
        autoComplete="current-password"
        inputRef={refs.currentPassword}
        onChange={set('currentPassword')}
      />
      <PasswordInput
        name="newPassword"
        label={PASSWORD_TEXTS.newPassword}
        value={values.newPassword}
        error={errors.newPassword}
        help={PASSWORD_TEXTS.newPasswordHint}
        disabled={saving}
        autoComplete="new-password"
        inputRef={refs.newPassword}
        onChange={set('newPassword')}
      />
      <PasswordInput
        name="newPasswordRepeat"
        label={PASSWORD_TEXTS.repeat}
        value={values.newPasswordRepeat}
        error={errors.newPasswordRepeat}
        disabled={saving}
        autoComplete="new-password"
        inputRef={refs.newPasswordRepeat}
        onChange={set('newPasswordRepeat')}
      />
    </>
  );

  const submit = (
    <button
      className={forced ? 'btn' : 'btn btn-auto'}
      type="submit"
      disabled={saving}
      aria-busy={saving ? true : undefined}
    >
      {saving ? (
        <>
          <span className="spin" aria-hidden="true" />
          {PASSWORD_TEXTS.saving}
        </>
      ) : forced ? (
        FORCED_TEXTS.submit
      ) : (
        ACCOUNT_TEXTS.submit
      )}
    </button>
  );

  if (forced) {
    return (
      <form className="fcard pwc pwc-forced" aria-labelledby="forced-title" noValidate onSubmit={onSubmit}>
        {intro}
        {banner}
        {fields}
        {submit}
        <button className="pwc-out" type="button" disabled={saving} onClick={onSignOut}>
          {FORCED_TEXTS.signOut}
        </button>
      </form>
    );
  }

  return (
    <form className="card sec pwc" aria-labelledby="pwc-title" noValidate onSubmit={onSubmit}>
      <h2 className="ch" id="pwc-title">
        {ACCOUNT_TEXTS.formTitle}
      </h2>
      <div className="pwc-body">
        {banner}
        {fields}
        <p className="pwc-note">{ACCOUNT_TEXTS.sessionsNote}</p>
      </div>
      <div className="pwc-foot">{submit}</div>
    </form>
  );
}
