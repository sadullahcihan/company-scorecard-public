import type { MouseEvent } from 'react';
import { Brand } from '../components/Brand';
import { TruncatedText } from '../components/TruncatedText';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { APP_VERSION } from '../version';

/** `hesabim` (spec 0017) is reached from the top bar: the rail marks no item on it. */
export type ShellPage = 'karne' | 'teklifler' | 'isler' | 'giderler' | 'hedefler' | 'ayarlar' | 'hesabim';

function NavLink({
  to,
  label,
  current,
  onNavigate,
}: {
  to: string;
  label: string;
  current: boolean;
  onNavigate?: () => void;
}) {
  const onClick = (event: MouseEvent<HTMLAnchorElement>) => {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    navigate(to);
    onNavigate?.();
  };
  return (
    <a href={to} className={current ? 'on' : undefined} aria-current={current ? 'page' : undefined} onClick={onClick}>
      {label}
    </a>
  );
}

/** The six links of the main menu, in the order of the rail; the rail and the phone menu both render them. */
export function NavLinks({ page, onNavigate }: { page: ShellPage; onNavigate?: () => void }) {
  return (
    <>
      <NavLink to={ROUTES.karne} label="Karne" current={page === 'karne'} onNavigate={onNavigate} />
      <NavLink to={ROUTES.quotes} label="Teklif Hattı" current={page === 'teklifler'} onNavigate={onNavigate} />
      <NavLink to={ROUTES.jobs} label="İşler ve Gelir" current={page === 'isler'} onNavigate={onNavigate} />
      <NavLink to={ROUTES.expenses} label="Giderler" current={page === 'giderler'} onNavigate={onNavigate} />
      <NavLink to={ROUTES.targets} label="Hedefler" current={page === 'hedefler'} onNavigate={onNavigate} />
      <NavLink to={ROUTES.settings} label="Ayarlar" current={page === 'ayarlar'} onNavigate={onNavigate} />
    </>
  );
}

export function Rail({ page, organizationName }: { page: ShellPage; organizationName: string | null }) {
  return (
    <aside className="rail">
      <Brand />
      <nav aria-label="Ana menü">
        <NavLinks page={page} />
      </nav>
      <div className="foot">
        Şirket Karnesi {APP_VERSION}
        {organizationName !== null && (
          <>
            <br />
            <TruncatedText text={organizationName} />
          </>
        )}
      </div>
    </aside>
  );
}
