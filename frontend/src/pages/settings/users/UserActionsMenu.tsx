import { useEffect, useId, useRef, useState, type Ref } from 'react';
import type { OrganizationUser } from '../../../api/organization';

export type UserAction = 'role' | 'reset' | 'deactivate' | 'reactivate';

const LABELS: Readonly<Record<UserAction, string>> = {
  role: 'Rolü değiştir',
  reset: 'Şifreyi sıfırla',
  deactivate: 'Pasife al',
  reactivate: 'Yeniden etkinleştir',
};

/**
 * An active user other than the caller offers "Rolü değiştir", "Şifreyi sıfırla" and "Pasife al"; the caller's own row has no reset (their
 * password is changed on Hesabım); a deactivated one only "Yeniden etkinleştir" (spec 0012, requirement 5; spec 0019, requirement 1).
 */
export function actionsOf(user: OrganizationUser): readonly UserAction[] {
  if (user.status !== 'Active') return ['reactivate'];
  return user.isCurrentUser ? ['role', 'deactivate'] : ['role', 'reset', 'deactivate'];
}

/**
 * The row's "⋯" button and its menu (`role=menu`): arrow keys, Home/End, Enter and Esc; Esc and Tab close it, Esc returns focus to the button.
 * A chosen item closes the menu and focus goes back to the button first, so the dialog that opens returns focus here when it closes.
 */
export function UserActionsMenu({
  user,
  onSelect,
  buttonRef,
}: {
  user: OrganizationUser;
  onSelect: (action: UserAction) => void;
  buttonRef?: Ref<HTMLButtonElement>;
}) {
  const menuId = useId();
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const root = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement | null>(null);
  const items = useRef<(HTMLButtonElement | null)[]>([]);
  const actions = actionsOf(user);

  useEffect(() => {
    if (open) items.current[active]?.focus();
  }, [open, active]);

  useEffect(() => {
    if (!open) return;
    function onPointerDown(event: MouseEvent) {
      if (root.current !== null && event.target instanceof Node && !root.current.contains(event.target)) setOpen(false);
    }
    document.addEventListener('mousedown', onPointerDown);
    return () => document.removeEventListener('mousedown', onPointerDown);
  }, [open]);

  function close(returnFocus: boolean) {
    setOpen(false);
    if (returnFocus) trigger.current?.focus();
  }

  function onMenuKeyDown(event: React.KeyboardEvent) {
    const last = actions.length - 1;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        setActive((current) => (current >= last ? 0 : current + 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        setActive((current) => (current <= 0 ? last : current - 1));
        break;
      case 'Home':
        event.preventDefault();
        setActive(0);
        break;
      case 'End':
        event.preventDefault();
        setActive(last);
        break;
      case 'Escape':
        event.preventDefault();
        event.stopPropagation();
        close(true);
        break;
      case 'Tab':
        close(false);
        break;
    }
  }

  return (
    <div className="usr-actions" ref={root}>
      <button
        ref={(element) => {
          trigger.current = element;
          if (typeof buttonRef === 'function') buttonRef(element);
          else if (buttonRef) buttonRef.current = element;
        }}
        type="button"
        className="usr-more"
        aria-label={`${user.fullName} için işlemler`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        onClick={() => {
          setActive(0);
          setOpen((current) => !current);
        }}
        onKeyDown={(event) => {
          if (event.key === 'ArrowDown') {
            event.preventDefault();
            setActive(0);
            setOpen(true);
          }
        }}
      >
        <span aria-hidden="true">⋯</span>
      </button>
      {open && (
        <div
          className="usr-menu"
          role="menu"
          id={menuId}
          aria-label={`${user.fullName} için işlemler`}
          onKeyDown={onMenuKeyDown}
        >
          {actions.map((action, index) => (
            <button
              key={action}
              ref={(element) => {
                items.current[index] = element;
              }}
              type="button"
              role="menuitem"
              tabIndex={index === active ? 0 : -1}
              className={action === 'deactivate' ? 'usr-item usr-item-danger' : 'usr-item'}
              onClick={() => {
                close(true);
                onSelect(action);
              }}
            >
              {LABELS[action]}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
