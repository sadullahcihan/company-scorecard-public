import { AccountPage } from '../pages/AccountPage';
import { useEffect, useRef, useState } from 'react';
import { ExpensesPage } from '../pages/expenses/ExpensesPage';
import { JobsRoute } from '../pages/jobs/JobsRoute';
import { KarnePage } from '../pages/KarnePage';
import { QuotePipelinePage } from '../pages/quotes/QuotePipelinePage';
import { SettingsPage } from '../pages/SettingsPage';
import { TargetsPage } from '../pages/TargetsPage';
import { useMe } from '../me/MeContext';
import { PHONE_MENU_ID, PhoneMenu } from './PhoneMenu';
import { Rail, type ShellPage } from './Rail';
import { TopBar } from './TopBar';
import { useNarrow } from './useNarrow';

const TITLES: Readonly<Record<ShellPage, string>> = {
  karne: 'Karne',
  teklifler: 'Teklif Hattı',
  isler: 'İşler ve Gelir',
  giderler: 'Giderler',
  hedefler: 'Hedefler',
  ayarlar: 'Ayarlar',
  hesabim: 'Hesabım',
};

/**
 * Dark rail + white top bar (docs/design.md, Shell); drawn at once. The page itself mounts only once /api/me has answered (review
 * R-6): a session that must replace its password is sent to "Şifreni belirle" before any page asks for data it would be refused.
 * At 760 px and narrower the rail is replaced by a "☰" button and a push-down menu in the bar (spec 0018).
 */
export function AppShell({ page, path = '' }: { page: ShellPage; path?: string }) {
  const { state } = useMe();
  const me = state.status === 'ready' ? state.me : null;
  const known = state.status !== 'loading';
  const narrow = useNarrow();
  const [open, setOpen] = useState(false);
  const buttonRef = useRef<HTMLButtonElement>(null);

  // Leaving the phone width closes the menu; so does a new page (a link was chosen).
  useEffect(() => {
    if (!narrow) setOpen(false);
  }, [narrow]);
  useEffect(() => {
    setOpen(false);
  }, [page, path]);

  const menuOpen = narrow && open;
  const menu = narrow
    ? {
        open: menuOpen,
        controls: PHONE_MENU_ID,
        onToggle: () => setOpen((value) => !value),
        buttonRef,
        onEscape: () => {
          setOpen(false);
          buttonRef.current?.focus();
        },
      }
    : null;

  return (
    <div className="shell">
      {!narrow && <Rail page={page} organizationName={me?.organization.name ?? null} />}
      <div className="shell-body">
        <TopBar title={TITLES[page]} me={me} onAccount={page === 'hesabim'} menu={menu}>
          {narrow && <PhoneMenu page={page} me={me} open={menuOpen} onNavigate={() => setOpen(false)} />}
        </TopBar>
        <main>
          {known && (
            <>
              {page === 'karne' && <KarnePage />}
              {page === 'teklifler' && <QuotePipelinePage />}
              {page === 'isler' && <JobsRoute path={path} />}
              {page === 'giderler' && <ExpensesPage />}
              {page === 'hedefler' && <TargetsPage />}
              {page === 'ayarlar' && <SettingsPage />}
              {page === 'hesabim' && <AccountPage me={me} />}
            </>
          )}
        </main>
      </div>
    </div>
  );
}
