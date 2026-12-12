import { APP_VERSION } from '../version';
import { roleLabel } from '../auth/roles';
import type { Me } from '../api/types';
import { NavLinks, type ShellPage } from './Rail';

export const PHONE_MENU_ID = 'phone-menu';

/**
 * The phone's main menu (spec 0018, CB-2): the rail's six links, then the user's name, role and organization.
 * It stays in the DOM while closed (`hidden`, so the button's `aria-controls` resolves) and is the only
 * "Ana menü" landmark at a phone width.
 */
export function PhoneMenu({
  page,
  me,
  open,
  onNavigate,
}: {
  page: ShellPage;
  me: Me | null;
  open: boolean;
  onNavigate: () => void;
}) {
  return (
    <div id={PHONE_MENU_ID} className="phone-menu" hidden={!open}>
      <nav aria-label="Ana menü">
        <NavLinks page={page} onNavigate={onNavigate} />
      </nav>
      {me !== null && (
        <div className="phone-who">
          <strong>
            {me.userName} ({roleLabel(me.role)})
          </strong>
          <span>
            {me.organization.name} · Şirket Karnesi {APP_VERSION}
          </span>
        </div>
      )}
    </div>
  );
}
