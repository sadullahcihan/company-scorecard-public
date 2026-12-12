import { useEffect } from 'react';

const SEARCH_DEBOUNCE_MS = 300;

/**
 * Applies the typed search text after a pause and returns the list to its first page, but only when the
 * text differs from the search already applied. An unchanged text (mount, or typing back to the applied
 * value) must not undo paging.
 */
export function useDebouncedSearch(
  searchText: string,
  search: string,
  applySearch: (text: string) => void,
  resetPage: () => void,
): void {
  useEffect(() => {
    if (searchText === search) return;
    const timer = setTimeout(() => {
      applySearch(searchText);
      resetPage();
    }, SEARCH_DEBOUNCE_MS);
    return () => clearTimeout(timer);
    // applySearch/resetPage wrap state setters; re-run only when the text or applied search change.
  }, [searchText, search]);
}
