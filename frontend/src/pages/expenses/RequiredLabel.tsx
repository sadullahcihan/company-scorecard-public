import type { ReactNode } from 'react';

/** A field label with the mockup's small, lighter "(zorunlu)" tag; the label's text stays "<text> (zorunlu)". */
export function required(text: string): ReactNode {
  return (
    <>
      {text} <span className="x-req">(zorunlu)</span>
    </>
  );
}
