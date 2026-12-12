import type { ReactNode } from 'react';

/** Green-tinted callout for a positive explanation (docs/design.md, Note cards). */
export function Callout({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="callout" role="note">
      <b>{title}</b> {children}
    </div>
  );
}
