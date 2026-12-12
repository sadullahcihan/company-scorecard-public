import type { KeyboardEvent, MouseEvent, ReactNode, Ref } from 'react';
import { endSession } from '../auth/session';
import { initials, roleLabel } from '../auth/roles';
import type { Me } from '../api/types';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';

/** The "☰ / ✕" button of the phone header (spec 0018, CB-1, CB-2): named "Menü" in both states. */
export interface MenuButton {
  readonly open: boolean;
  readonly controls: string;
  readonly onToggle: () => void;
  readonly buttonRef: Ref<HTMLButtonElement>;
  readonly onEscape: () => void;
}

/**
 * The name and avatar are one "Hesabım" link for every role (spec 0017, requirement 1), with `aria-current` on that page;
 * at the phone width the "☰" button takes the bar's left and the avatar alone is the link (spec 0018 R4; plan 0017 A-9). "Çıkış" stays.
 */
export function TopBar({
  title,
  me,
  onAccount = false,
  menu = null,
  children = null,
}: {
  title: string;
  me: Me | null;
  onAccount?: boolean;
  /** Present at the phone width only: the menu button replaces the name and role in the bar. */
  menu?: MenuButton | null;
  /** The phone menu panel; rendered between the title and "Çıkış" so the Tab order is button, links, Çıkış. */
  children?: ReactNode;
}) {
  const onClick = (event: MouseEvent<HTMLAnchorElement>) => {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    navigate(ROUTES.account);
  };
  const onKeyDown = (event: KeyboardEvent<HTMLElement>) => {
    if (menu !== null && menu.open && event.key === 'Escape') {
      event.preventDefault();
      menu.onEscape();
    }
  };
  return (
    <header className="top" onKeyDown={onKeyDown}>
      {menu !== null && (
        <button
          type="button"
          className="menu-btn"
          aria-label="Menü"
          aria-expanded={menu.open}
          aria-controls={menu.controls}
          onClick={menu.onToggle}
          ref={menu.buttonRef}
        >
          <span aria-hidden="true">{menu.open ? '✕' : '☰'}</span>
        </button>
      )}
      <strong>{title}</strong>
      {children}
      <span className="who">
        {me !== null && (
          <a
            className={onAccount ? 'me on' : 'me'}
            href={ROUTES.account}
            aria-current={onAccount ? 'page' : undefined}
            aria-label={
              menu === null ? undefined : `${initials(me.userName)} · Hesabım — ${me.userName} (${roleLabel(me.role)})`
            }
            onClick={onClick}
          >
            {menu === null && (
              <>
                <span className="nm">
                  {me.userName} ({roleLabel(me.role)})
                </span>{' '}
                <span className="sr-only">— Hesabım</span>
              </>
            )}
            <span className="av" aria-hidden="true">
              {initials(me.userName)}
            </span>
          </a>
        )}
        <button className="out" type="button" onClick={endSession}>
          Çıkış
        </button>
      </span>
    </header>
  );
}
