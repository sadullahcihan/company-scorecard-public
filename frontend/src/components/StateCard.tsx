import type { ReactNode } from 'react';

type Tone = 'red' | 'slate' | 'blue';

/** Centered message card for error, no-permission and coming-soon states (docs/design.md, States). */
export function StateCard({
  icon,
  tone,
  title,
  headingLevel = 2,
  role,
  children,
  action,
  wide = false,
}: {
  icon?: string;
  tone: Tone;
  title: string;
  headingLevel?: 1 | 2;
  role?: 'alert' | 'status';
  children: ReactNode;
  action?: ReactNode;
  /** Full-width card under a filter bar or inside a column (docs/design.md, Empty and no-result cards). */
  wide?: boolean;
}) {
  const Heading = headingLevel === 1 ? 'h1' : 'h2';
  return (
    <div className={`card state${wide ? ' state-wide' : ''}`} role={role}>
      {icon !== undefined && (
        <div className={`ico ico-${tone}`} aria-hidden="true">
          {icon}
        </div>
      )}
      <Heading>{title}</Heading>
      <p>{children}</p>
      {action}
    </div>
  );
}
