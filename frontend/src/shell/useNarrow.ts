import { useEffect, useState } from 'react';

/** The phone breakpoint of docs/design.md (Responsive): 760 px and narrower. */
export const NARROW_QUERY = '(max-width: 760px)';

/** True at the phone width; follows the browser window, so widening or narrowing past 760 px switches the shell. */
export function useNarrow(): boolean {
  const [narrow, setNarrow] = useState(() => window.matchMedia(NARROW_QUERY).matches);
  useEffect(() => {
    const list = window.matchMedia(NARROW_QUERY);
    const update = () => setNarrow(list.matches);
    update();
    list.addEventListener('change', update);
    return () => list.removeEventListener('change', update);
  }, []);
  return narrow;
}
