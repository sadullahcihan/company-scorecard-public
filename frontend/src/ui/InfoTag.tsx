import type { ReactNode } from 'react';

/** Neutral dashed tag for extra information beside a value (e.g. "süresi geçti"); not a status. */
export function InfoTag({ children }: { children: ReactNode }) {
  return <span className="info-tag">{children}</span>;
}
