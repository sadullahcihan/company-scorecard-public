import { useId, useRef, useState } from 'react';
import { ApiError, SessionExpiredError } from '../../../api/client';
import { resetUserPassword, type OrganizationUser, type UsersChanged } from '../../../api/organization';
import { Dialog } from '../../../ui/Dialog';
import { PasswordField } from './PasswordField';
import { MESSAGES, PASSWORD_MAX, PASSWORD_MIN, RESET_TEXTS, toWriteFailure, type WriteFailure } from './usersLabels';
import { WriteFailureBanner } from './WriteFailureBanner';

/** The client side of the rule of spec 0019 (requirement 3): 10 to 128 characters, not trimmed; the server holds the same rule. */
function check(password: string): string | undefined {
  if (password.length < PASSWORD_MIN) return MESSAGES.passwordTooShort;
  if (password.length > PASSWORD_MAX) return MESSAGES.passwordTooLong;
  return undefined;
}

/**
 * "Şifreyi sıfırla — <ad>" (spec 0019, requirements 2, 3, 8; mockup tabs 3–9): the Owner types a temporary password. A refused value names the
 * problem under the field and focus goes to it; while saving everything is disabled and a double click sends one request; a failed save keeps
 * the typed value. The field is never prefilled: a reopened dialog starts empty.
 */
export function PasswordResetDialog({
  user,
  onClose,
  onChanged,
  onConflict,
}: {
  user: OrganizationUser;
  onClose: () => void;
  onChanged: (changed: UsersChanged) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | undefined>();
  const [failure, setFailure] = useState<WriteFailure | null>(null);
  const [busy, setBusy] = useState(false);
  const sending = useRef(false);
  const field = useRef<HTMLInputElement>(null);

  async function submit() {
    if (sending.current) return;
    const found = check(password);
    setError(found);
    setFailure(null);
    if (found !== undefined) {
      field.current?.focus();
      return;
    }
    sending.current = true;
    setBusy(true);
    try {
      onChanged(await resetUserPassword(user.id, user.version, password));
    } catch (caught) {
      if (caught instanceof SessionExpiredError) return;
      sending.current = false;
      setBusy(false);
      const fromServer =
        caught instanceof ApiError && caught.status === 400 ? caught.fieldErrors.temporaryPassword?.[0] : undefined;
      if (fromServer !== undefined) {
        setError(fromServer);
        setTimeout(() => field.current?.focus(), 0);
        return;
      }
      setFailure(toWriteFailure(caught));
    }
  }

  const conflict = failure?.kind === 'conflict';
  // A refusal (an own or deactivated target) would be refused again: the action waits until the dialog is reopened.
  const refused = failure?.kind === 'refused';
  return (
    <Dialog
      open
      title={RESET_TEXTS.title(user.fullName)}
      describedBy={`${ids}-sub`}
      initialFocus={field}
      className="dlg-top"
      onClose={() => {
        if (!busy) onClose();
      }}
      footer={
        <>
          <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled={busy} onClick={onClose}>
            Vazgeç
          </button>
          <button
            className="btn btn-auto btn-sm"
            type="submit"
            form={`${ids}-form`}
            disabled={busy || conflict || refused}
            aria-busy={busy || undefined}
          >
            {busy && <span className="spin" aria-hidden="true" />}
            {busy ? RESET_TEXTS.submitting : RESET_TEXTS.submit}
          </button>
        </>
      }
    >
      <form
        id={`${ids}-form`}
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
      >
        <p id={`${ids}-sub`} className="usr-sub">
          {RESET_TEXTS.subtitle}
        </p>
        <ul className="usr-cfl">
          {RESET_TEXTS.points.map((point) => (
            <li key={point}>{point}</li>
          ))}
        </ul>
        {failure !== null && (
          <WriteFailureBanner
            failure={failure}
            userName={user.fullName}
            failedHelp={MESSAGES.saveFailedReset}
            onReload={onConflict}
          />
        )}
        <PasswordField
          id={`${ids}-password`}
          label={RESET_TEXTS.label}
          value={password}
          onChange={setPassword}
          error={error}
          help={RESET_TEXTS.hint}
          disabled={busy}
          inputRef={field}
        />
      </form>
    </Dialog>
  );
}
