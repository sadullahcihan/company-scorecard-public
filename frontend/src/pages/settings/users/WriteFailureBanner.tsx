import { FormBanner } from '../FormBanner';
import { MESSAGES, type WriteFailure } from './usersLabels';

/**
 * The banner of a failed write in the role, deactivate and reactivate dialogs (mockup tabs 11–13): a conflict names the user and offers
 * "Listeyi yenile"; a refusal leads with the server's text (the last-Owner refusal adds what to do first); a plain failure says what did not
 * change, without technical detail.
 */
export function WriteFailureBanner({
  failure,
  userName,
  failedHelp,
  onReload,
}: {
  failure: WriteFailure;
  userName: string;
  /** What a plain failure left unchanged, e.g. "Bir sorun oluştu, rol değişmedi. Yeniden dene." */
  failedHelp: string;
  onReload: () => void;
}) {
  if (failure.kind === 'conflict') {
    return (
      <FormBanner
        variant="warn"
        title={`${userName} ${MESSAGES.conflict}`}
        actions={
          <button className="btn btn-auto btn-sm" type="button" onClick={onReload}>
            Listeyi yenile
          </button>
        }
      >
        {MESSAGES.conflictHelp}
      </FormBanner>
    );
  }
  if (failure.kind === 'refused') {
    return (
      <FormBanner variant="err" title={failure.message}>
        {failure.message === MESSAGES.lastOwner ? `${MESSAGES.lastOwnerHelp} ` : ''}
        {MESSAGES.nothingChanged}
      </FormBanner>
    );
  }
  return (
    <FormBanner variant="err" title={MESSAGES.saveFailed}>
      {failedHelp}
    </FormBanner>
  );
}
