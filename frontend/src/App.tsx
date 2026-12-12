import { lazy, Suspense } from 'react';
import { useSession } from './auth/session';
import { useMe } from './me/MeContext';
import { MeProvider } from './me/MeProvider';
import { ForcedPasswordPage } from './pages/ForcedPasswordPage';
import { LoginPage } from './pages/LoginPage';
import { Redirect } from './router/Redirect';
import { usePathname } from './router/router';
import { ROUTES } from './router/routes';
import { AppShell } from './shell/AppShell';
import type { ShellPage } from './shell/Rail';

// Development only (spec 0007): Vite replaces import.meta.env.DEV with false in production builds,
// so the gallery and its route are dropped (proven by scripts/assert-prod-bundle.mjs).
const UiGallery = import.meta.env.DEV ? lazy(() => import('./ui-gallery/UiGallery')) : null;

const SHELL_PAGES: Readonly<Record<string, ShellPage | undefined>> = {
  [ROUTES.karne]: 'karne',
  [ROUTES.quotes]: 'teklifler',
  [ROUTES.expenses]: 'giderler',
  [ROUTES.targets]: 'hedefler',
  [ROUTES.settings]: 'ayarlar',
  [ROUTES.account]: 'hesabim',
};

/**
 * Routes: /giris (signed out), /karne, /teklifler, /isler, /isler/IS-NNN, /giderler, /hedefler, /ayarlar and /hesabim (signed in),
 * /sifre-belirle (a session that must replace its initial password, spec 0017). Anything else redirects.
 */
export function App() {
  const path = usePathname();
  const { token, signIn } = useSession();

  if (import.meta.env.DEV && UiGallery !== null && path === '/_ui') {
    return (
      <Suspense fallback={null}>
        <UiGallery />
      </Suspense>
    );
  }
  if (token === null) {
    return path === ROUTES.login ? <LoginPage /> : <Redirect to={ROUTES.login} />;
  }
  // Keyed by the sign-in, not the token: a password change replaces the token and the app keeps running (spec 0017, plan R3).
  return (
    <MeProvider key={signIn}>
      <SignedIn path={path} />
    </MeProvider>
  );
}

/**
 * Spec 0017, requirement 6: while the signed-in user must replace the initial password, every address opens "Şifreni belirle"
 * (the server refuses everything else anyway); once replaced, that address goes to the Karne.
 */
function SignedIn({ path }: { path: string }) {
  const { state } = useMe();
  const restricted = state.status === 'ready' && state.me.passwordChangeRequired;

  if (restricted) {
    return path === ROUTES.setPassword ? <ForcedPasswordPage me={state.me} /> : <Redirect to={ROUTES.setPassword} />;
  }
  if (path === ROUTES.setPassword) {
    // Nothing is drawn until the identity says whether the change is still required.
    return state.status === 'loading' ? null : <Redirect to={ROUTES.karne} />;
  }
  const onJobs = path === ROUTES.jobs || path.startsWith(`${ROUTES.jobs}/`);
  const page = onJobs ? 'isler' : SHELL_PAGES[path];
  if (page === undefined) return <Redirect to={ROUTES.karne} />;
  return <AppShell page={page} path={path} />;
}
