import { useEffect, useRef, useState, type FormEvent } from 'react';
import { login } from '../api/client';
import { clearNotice, startSession, useSession } from '../auth/session';
import { Brand } from '../components/Brand';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { APP_VERSION } from '../version';

type Status = 'idle' | 'loading' | 'invalid' | 'locked' | 'rateLimited' | 'unavailable';

const ERROR_ID = 'login-error';

export function LoginPage() {
  const { notice } = useSession();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [status, setStatus] = useState<Status>('idle');
  const emailRef = useRef<HTMLInputElement>(null);
  const errorRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    emailRef.current?.focus();
  }, []);

  useEffect(() => {
    if (status !== 'idle' && status !== 'loading') errorRef.current?.focus();
  }, [status]);

  const onSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (status === 'loading') return;
    clearNotice();
    setStatus('loading');
    const result = await login(email, password);
    if (result.kind === 'ok') {
      startSession(result.session.accessToken, result.session.expiresAt);
      navigate(ROUTES.karne, { replace: true });
      return;
    }
    setStatus(result.kind);
  };

  const loading = status === 'loading';
  // The lock names the e-mail and password together, like the generic failure (mockup tab 1).
  const invalid = status === 'invalid' || status === 'locked';

  return (
    <div className="login">
      <LoginSide />
      <div className="form">
        <form className="fcard" aria-labelledby="login-title" noValidate onSubmit={onSubmit}>
          <Brand className="brand mbrand" />
          <h1 id="login-title">Giriş yap</h1>
          <p className="sub">Kurum hesabınla devam et.</p>
          {status === 'invalid' && (
            <div className="alert err" role="alert" id={ERROR_ID} tabIndex={-1} ref={errorRef}>
              E-posta veya şifre hatalı.
            </div>
          )}
          {status === 'locked' && (
            <div className="alert err" role="alert" id={ERROR_ID} tabIndex={-1} ref={errorRef}>
              <b>Çok fazla hatalı deneme.</b> Bu e-posta adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni
              hatırlamıyorsan kurum sahibine başvur.
            </div>
          )}
          {status === 'rateLimited' && (
            <div className="alert warn" role="alert" tabIndex={-1} ref={errorRef}>
              <b>Çok fazla giriş denemesi.</b> Bir dakika sonra yeniden dene.
            </div>
          )}
          {status === 'unavailable' && (
            <div className="alert err" role="alert" tabIndex={-1} ref={errorRef}>
              Şu an giriş yapılamıyor. Biraz sonra yeniden dene.
            </div>
          )}
          {status === 'idle' && notice === 'expired' && (
            <div className="alert info" role="status">
              Oturumun sona erdi. Devam etmek için yeniden giriş yap.
            </div>
          )}
          <label htmlFor="login-email">E-posta</label>
          <input
            id="login-email"
            ref={emailRef}
            type="email"
            name="email"
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            disabled={loading}
            aria-invalid={invalid ? true : undefined}
            aria-describedby={invalid ? ERROR_ID : undefined}
          />
          <label htmlFor="login-password">Şifre</label>
          <input
            id="login-password"
            type="password"
            name="password"
            autoComplete="current-password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            disabled={loading}
            aria-invalid={invalid ? true : undefined}
            aria-describedby={invalid ? ERROR_ID : undefined}
          />
          <button className="btn" type="submit" disabled={loading} aria-busy={loading ? true : undefined}>
            {loading ? (
              <>
                <span className="spin" aria-hidden="true" />
                Giriş yapılıyor…
              </>
            ) : (
              'Giriş yap'
            )}
          </button>
          <p className="hint">Google ve Microsoft ile giriş sonraki sürümde.</p>
        </form>
      </div>
    </div>
  );
}

/** The dark side panel of the sign-in layout (also "Şifreni belirle"); hidden on a phone, where the brand sits above the form. */
export function LoginSide() {
  return (
    <div className="side">
      <Brand />
      <div>
        <p className="slogan">
          Hedefler yazılmaz,
          <br />
          zincirden akar.
        </p>
        <p>Teklif, iş, tahsilat ve hedef tek yerde. Tüm tutarlar KDV hariç.</p>
      </div>
      <small>{APP_VERSION}</small>
    </div>
  );
}
