import { useEffect } from 'react';
import type { Me } from '../api/types';
import { initials } from '../auth/roles';
import { endSession, setWelcome } from '../auth/session';
import { Brand } from '../components/Brand';
import { useMe } from '../me/MeContext';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { FORCED_TEXTS } from './account/accountLabels';
import { PasswordChangeForm } from './account/PasswordChangeForm';
import { LoginSide } from './LoginPage';

/**
 * "Şifreni belirle" (spec 0017, requirement 6): in the sign-in layout, no rail. A user added by the Owner replaces the initial
 * password before anything else; after the change the same session continues with the full role and the Karne greets once.
 */
export function ForcedPasswordPage({ me }: { me: Me }) {
  const { markPasswordChanged } = useMe();

  useEffect(() => {
    document.getElementById('pw-current')?.focus();
  }, []);

  // Review R-6: the identity is marked changed before the address moves, so the guard never sends the app back here; the server
  // has cleared the flag with this answer, so no second identity request is needed.
  const onChanged = () => {
    setWelcome(me.userName);
    markPasswordChanged();
    navigate(ROUTES.karne, { replace: true });
  };

  return (
    <div className="login">
      <LoginSide />
      <div className="form">
        <PasswordChangeForm
          variant="forced"
          onChanged={onChanged}
          onSignOut={endSession}
          intro={
            <>
              <Brand className="brand mbrand" />
              <h1 id="forced-title">{FORCED_TEXTS.title}</h1>
              <p className="sub">{FORCED_TEXTS.lead}</p>
              <div className="pwc-who">
                <span className="av" aria-hidden="true">
                  {initials(me.userName)}
                </span>
                <span>
                  {me.userName} · {me.email}
                </span>
              </div>
            </>
          }
        />
      </div>
    </div>
  );
}
