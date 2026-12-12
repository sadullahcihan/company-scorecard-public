import { useId, useRef, useState } from 'react';
import { ApiError, SessionExpiredError } from '../../../api/client';
import { addUser, type UsersChanged } from '../../../api/organization';
import { Dialog } from '../../../ui/Dialog';
import { Field } from '../../quotes/Field';
import { emailShapeOk } from './emailShape';
import { PasswordField } from './PasswordField';
import { RoleChoice } from './RoleChoice';
import { ADD_TEXTS, EMAIL_MAX, MESSAGES, NAME_MAX, PASSWORD_MAX, PASSWORD_MIN } from './usersLabels';

type Fields = 'fullName' | 'email' | 'role' | 'password';
type Errors = Partial<Record<Fields, string>>;

/** The client side of the field rules of spec 0012 (requirement 3); the server holds the same rules. */
function check(fullName: string, email: string, role: string, password: string): Errors {
  const errors: Errors = {};
  const name = fullName.trim();
  if (name === '') errors.fullName = MESSAGES.nameRequired;
  else if (name.length > NAME_MAX) errors.fullName = MESSAGES.nameTooLong;

  const address = email.trim();
  if (!emailShapeOk(address)) errors.email = MESSAGES.emailInvalid;
  else if (address.length > EMAIL_MAX) errors.email = MESSAGES.emailTooLong;

  if (role === '') errors.role = MESSAGES.roleRequired;

  if (password.length < PASSWORD_MIN) errors.password = MESSAGES.passwordTooShort;
  else if (password.length > PASSWORD_MAX) errors.password = MESSAGES.passwordTooLong;
  return errors;
}

/**
 * "Kullanıcı ekle" (spec 0012, requirements 2–4, 10): name, e-mail, role (none preselected) and the initial password. Refused values name the
 * problem beside the field and focus goes to the first invalid one; while saving everything is disabled and a double click sends one request;
 * a failed save keeps every value. The password is never prefilled: a reopened dialog starts empty.
 */
export function AddUserDialog({ onClose, onAdded }: { onClose: () => void; onAdded: (changed: UsersChanged) => void }) {
  const ids = useId();
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [role, setRole] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);
  const sending = useRef(false);
  const nameRef = useRef<HTMLInputElement>(null);
  const emailRef = useRef<HTMLInputElement>(null);
  const roleRef = useRef<HTMLInputElement | null>(null);
  const passwordRef = useRef<HTMLInputElement>(null);

  function focusFirst(found: Errors) {
    const target = found.fullName
      ? nameRef.current
      : found.email
        ? emailRef.current
        : found.role
          ? roleRef.current
          : found.password
            ? passwordRef.current
            : null;
    target?.focus();
  }

  async function submit() {
    if (sending.current) return;
    const found = check(fullName, email, role, password);
    setErrors(found);
    setFailed(false);
    if (Object.keys(found).length > 0) {
      focusFirst(found);
      return;
    }
    sending.current = true;
    setBusy(true);
    try {
      onAdded(await addUser({ fullName: fullName.trim(), email: email.trim(), role, password }));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        const fromServer: Errors = {};
        for (const field of ['fullName', 'email', 'role', 'password'] as const) {
          const message = error.fieldErrors[field]?.[0];
          if (message !== undefined) fromServer[field] = message;
        }
        setErrors(fromServer);
        setBusy(false);
        sending.current = false;
        setTimeout(() => focusFirst(fromServer), 0);
        return;
      }
      setFailed(true);
      setBusy(false);
      sending.current = false;
    }
  }

  return (
    <Dialog
      open
      title="Kullanıcı ekle"
      describedBy={`${ids}-intro`}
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
            disabled={busy}
            aria-busy={busy || undefined}
          >
            {busy && <span className="spin" aria-hidden="true" />}
            {busy ? 'Ekleniyor…' : 'Kullanıcıyı ekle'}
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
        <p id={`${ids}-intro`} className="usr-sub">
          {ADD_TEXTS.intro}
        </p>
        {failed && (
          <div className="alert err" role="alert">
            <b>{MESSAGES.saveFailed}</b> {MESSAGES.saveFailedAdd}
          </div>
        )}
        <Field
          id={`${ids}-name`}
          label="Ad soyad"
          error={errors.fullName}
          help={ADD_TEXTS.nameHint}
          control={(props) => (
            <input
              {...props}
              ref={nameRef}
              type="text"
              value={fullName}
              disabled={busy}
              autoComplete="off"
              onChange={(event) => setFullName(event.target.value)}
            />
          )}
        />
        <Field
          id={`${ids}-email`}
          label="E-posta"
          error={errors.email}
          help={ADD_TEXTS.emailHint}
          control={(props) => (
            <input
              {...props}
              ref={emailRef}
              type="email"
              value={email}
              disabled={busy}
              autoComplete="off"
              onChange={(event) => setEmail(event.target.value)}
            />
          )}
        />
        <RoleChoice
          value={role}
          onChange={setRole}
          error={errors.role}
          disabled={busy}
          firstRef={(element) => {
            roleRef.current = element;
          }}
        />
        <PasswordField
          id={`${ids}-password`}
          label="Başlangıç şifresi"
          value={password}
          onChange={setPassword}
          error={errors.password}
          help={ADD_TEXTS.passwordHint}
          disabled={busy}
          inputRef={passwordRef}
        />
      </form>
    </Dialog>
  );
}
