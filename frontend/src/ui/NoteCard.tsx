import type { ReactNode } from 'react';

/** Neutral white card for a rule or an explanation (docs/design.md, Note cards). */
export function NoteCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="card notec" role="note">
      <b>{title}</b> {children}
    </div>
  );
}
