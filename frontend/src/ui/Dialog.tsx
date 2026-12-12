import { useEffect, useId, useLayoutEffect, useRef, type ReactNode, type RefObject } from 'react';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

type DialogProps = {
  open: boolean;
  title: string;
  onClose: () => void;
  children?: ReactNode;
  footer?: ReactNode;
  /** `alertdialog` for an irreversible confirmation (ConfirmDialog). */
  role?: 'dialog' | 'alertdialog';
  /** Id of the element that describes the dialog. */
  describedBy?: string;
  /** Element that gets focus on open; default: the first focusable element inside. */
  initialFocus?: RefObject<HTMLElement | null>;
  /** Drawn in the page flow without backdrop, focus move or trap (the /_ui gallery only). */
  inline?: boolean;
  /** An extra class on the panel (e.g. `dlg-top`: a full-width card from the top on a phone). */
  className?: string;
};

/**
 * Modal dialog (spec 0007, Requirement 8): focus moves in, Tab stays inside, Esc closes, focus
 * returns to the opener. Own focus trap — jsdom has no `showModal`.
 */
export function Dialog(props: DialogProps) {
  if (!props.open) return null;
  return props.inline ? <DialogCard {...props} /> : <ModalDialog {...props} />;
}

function ModalDialog(props: DialogProps) {
  const panel = useRef<HTMLDivElement>(null);
  const { initialFocus, onClose } = props;

  useLayoutEffect(() => {
    const opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const first = initialFocus?.current ?? panel.current?.querySelector<HTMLElement>(FOCUSABLE) ?? panel.current;
    first?.focus();
    return () => {
      if (opener?.isConnected) opener.focus();
    };
  }, [initialFocus]);

  // On the document, not the panel: Esc and the Tab trap also work when focus has fallen out of the
  // dialog (e.g. a click on the backdrop leaves focus on <body>) — review 0007 round 1, L-1.
  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault();
        event.stopPropagation();
        onClose();
        return;
      }
      const root = panel.current;
      if (event.key !== 'Tab' || root === null) return;
      const focusable = Array.from(root.querySelectorAll<HTMLElement>(FOCUSABLE));
      const first = focusable[0];
      const last = focusable[focusable.length - 1];
      if (first === undefined || last === undefined) {
        event.preventDefault();
        root.focus();
        return;
      }
      const active = document.activeElement;
      if (!(active instanceof Node) || !root.contains(active)) {
        event.preventDefault();
        (event.shiftKey ? last : first).focus();
      } else if (event.shiftKey && (active === first || active === root)) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && active === last) {
        event.preventDefault();
        first.focus();
      }
    }
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, [onClose]);

  return (
    <div className="overlay">
      <DialogCard {...props} panelRef={panel} modal />
    </div>
  );
}

function DialogCard({
  title,
  children,
  footer,
  role = 'dialog',
  describedBy,
  panelRef,
  modal = false,
  className,
}: DialogProps & {
  panelRef?: RefObject<HTMLDivElement | null>;
  modal?: boolean;
}) {
  const titleId = useId();
  return (
    <div
      ref={panelRef}
      className={`card dlg${modal ? '' : ' dlg-inline'}${className === undefined ? '' : ` ${className}`}`}
      role={role}
      aria-modal={modal || undefined}
      aria-labelledby={titleId}
      aria-describedby={describedBy}
      tabIndex={-1}
    >
      <h2 id={titleId}>{title}</h2>
      {children}
      {footer && <div className="dfoot">{footer}</div>}
    </div>
  );
}
