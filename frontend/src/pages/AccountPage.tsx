import type { Me } from '../api/types';
import { AccountInfoCard } from './account/AccountInfoCard';
import { ACCOUNT_TEXTS } from './account/accountLabels';
import { PasswordChangeForm } from './account/PasswordChangeForm';

/**
 * Hesabım (spec 0017, requirement 1): the read-only identity and the password change, for every role. It shows the identity
 * the shell already loaded — no loading or error state of its own; until `me` answers only the heading is drawn.
 */
export function AccountPage({ me }: { me: Me | null }) {
  return (
    <>
      <h1 className="page-title">{ACCOUNT_TEXTS.title}</h1>
      <p className="psub">{ACCOUNT_TEXTS.subtitle}</p>
      {me !== null && (
        <div className="acct">
          <AccountInfoCard me={me} />
          <PasswordChangeForm variant="account" />
        </div>
      )}
    </>
  );
}
