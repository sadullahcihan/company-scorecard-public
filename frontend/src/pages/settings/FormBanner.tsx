import type { ReactNode, Ref } from 'react';
import './settings.css';

type Variant = 'ok' | 'warn' | 'err';

/**
 * The saved (green, `role=status`), conflict (amber) and save-error (red) banners of the settings form
 * (spec 0011, States 6–8); the last two are `role=alert`. Page-local: the kit does not grow.
 */
export function FormBanner({
  variant,
  title,
  children,
  actions,
  ref,
}: {
  variant: Variant;
  title: string;
  children: ReactNode;
  actions?: ReactNode;
  /** The form moves focus here after a save or a conflict (programmatic focus only: tabIndex -1). */
  ref?: Ref<HTMLDivElement>;
}) {
  return (
    <div ref={ref} tabIndex={-1} className={`alert ${variant}`} role={variant === 'ok' ? 'status' : 'alert'}>
      <b>{title}</b> {children}
      {actions !== undefined && <div className="row">{actions}</div>}
    </div>
  );
}
