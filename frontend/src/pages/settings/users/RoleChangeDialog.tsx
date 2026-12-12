import { useId, useRef, useState } from 'react';
import { SessionExpiredError } from '../../../api/client';
import { changeUserRole, type OrganizationUser, type UsersChanged } from '../../../api/organization';
import { Dialog } from '../../../ui/Dialog';
import { RoleChoice } from './RoleChoice';
import { MESSAGES, ROLE_TEXTS, toWriteFailure, type WriteFailure } from './usersLabels';
import { WriteFailureBanner } from './WriteFailureBanner';

/**
 * "Rolü değiştir — <ad>" (spec 0012, requirement 5; mockup tabs 8, 11, 12): the four roles with the current one marked "· şu anki"; saving is
 * possible only when another is chosen. The line under the title says what happens to the user's session, or warns that one's own ends.
 * A conflict disables saving and offers "Listeyi yenile"; a refusal shows its own text and saving waits for another role; a failure shows
 * "Kaydedilemedi." and keeps the choice.
 */
export function RoleChangeDialog({
  user,
  onClose,
  onChanged,
  onConflict,
}: {
  user: OrganizationUser;
  onClose: () => void;
  onChanged: (changed: UsersChanged, newRole: string) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [role, setRole] = useState(user.role);
  const [failure, setFailure] = useState<WriteFailure | null>(null);
  const [refusedRole, setRefusedRole] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const sending = useRef(false);

  async function submit() {
    if (sending.current || role === user.role || (failure?.kind === 'refused' && role === refusedRole)) return;
    sending.current = true;
    setBusy(true);
    setFailure(null);
    try {
      onChanged(await changeUserRole(user.id, role, user.version), role);
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      setFailure(toWriteFailure(error));
      setRefusedRole(role);
      setBusy(false);
      sending.current = false;
    }
  }

  const conflict = failure?.kind === 'conflict';
  // After a refusal (e.g. the last active Owner) the same choice would be refused again: save waits for another role.
  const refusedAgain = failure?.kind === 'refused' && role === refusedRole;
  return (
    <Dialog
      open
      title={ROLE_TEXTS.title(user.fullName)}
      describedBy={`${ids}-lead`}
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
            disabled={busy || conflict || refusedAgain || role === user.role}
            aria-busy={busy || undefined}
          >
            {busy && <span className="spin" aria-hidden="true" />}
            Rolü değiştir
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
        <p id={`${ids}-lead`} className="usr-sub">
          {user.isCurrentUser ? ROLE_TEXTS.selfLead : ROLE_TEXTS.otherLead}
        </p>
        {failure !== null && (
          <WriteFailureBanner
            failure={failure}
            userName={user.fullName}
            failedHelp={MESSAGES.saveFailedRole}
            onReload={onConflict}
          />
        )}
        <RoleChoice value={role} onChange={setRole} current={user.role} disabled={busy || conflict} />
      </form>
    </Dialog>
  );
}
