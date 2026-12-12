import { useId, useRef, useState } from 'react';
import { SessionExpiredError } from '../../../api/client';
import { deactivateUser, reactivateUser, type OrganizationUser, type UsersChanged } from '../../../api/organization';
import { roleLabel } from '../../../auth/roles';
import { Dialog } from '../../../ui/Dialog';
import { MESSAGES, STATUS_TEXTS, toWriteFailure, type WriteFailure } from './usersLabels';
import { WriteFailureBanner } from './WriteFailureBanner';

export type StatusMode = 'deactivate' | 'reactivate';

/**
 * "Pasife al" and "Yeniden etkinleştir" confirmations (spec 0012, requirement 6; mockup tabs 9 and 10): the question as the title, what
 * follows as a list. Same failure handling as the role dialog: conflict,
 * refusal (the last active Owner) and plain failure. Deactivating oneself warns that the session ends.
 */
export function StatusDialog({
  mode,
  user,
  onClose,
  onChanged,
  onConflict,
}: {
  mode: StatusMode;
  user: OrganizationUser;
  onClose: () => void;
  onChanged: (changed: UsersChanged) => void;
  onConflict: () => void;
}) {
  const ids = useId();
  const [failure, setFailure] = useState<WriteFailure | null>(null);
  const [busy, setBusy] = useState(false);
  const sending = useRef(false);
  const deactivating = mode === 'deactivate';
  const action = deactivating ? 'Pasife al' : 'Yeniden etkinleştir';
  const points = deactivating ? STATUS_TEXTS.deactivatePoints : STATUS_TEXTS.reactivatePoints(roleLabel(user.role));

  async function submit() {
    if (sending.current) return;
    sending.current = true;
    setBusy(true);
    setFailure(null);
    try {
      const call = deactivating ? deactivateUser : reactivateUser;
      onChanged(await call(user.id, user.version));
    } catch (error) {
      if (error instanceof SessionExpiredError) return;
      setFailure(toWriteFailure(error));
      setBusy(false);
      sending.current = false;
    }
  }

  const conflict = failure?.kind === 'conflict';
  // A refusal (the last active Owner) would be refused again: the action waits until the dialog is reopened (CB-6).
  const refused = failure?.kind === 'refused';
  return (
    <Dialog
      open
      title={deactivating ? STATUS_TEXTS.deactivateTitle(user.fullName) : STATUS_TEXTS.reactivateTitle(user.fullName)}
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
            className={`btn btn-auto btn-sm${deactivating ? ' btn-danger' : ''}`}
            type="button"
            disabled={busy || conflict || refused}
            aria-busy={busy || undefined}
            onClick={() => void submit()}
          >
            {busy && <span className="spin" aria-hidden="true" />}
            {action}
          </button>
        </>
      }
    >
      <ul id={`${ids}-lead`} className="usr-cfl">
        {points.map((point) => (
          <li key={point}>{point}</li>
        ))}
      </ul>
      {deactivating && user.isCurrentUser && (
        <div className="alert info" role="note">
          Kendini pasife alırsan oturumun hemen sona erer.
        </div>
      )}
      {failure !== null && (
        <WriteFailureBanner
          failure={failure}
          userName={user.fullName}
          failedHelp={deactivating ? MESSAGES.saveFailedDeactivate : MESSAGES.saveFailedReactivate}
          onReload={onConflict}
        />
      )}
    </Dialog>
  );
}
