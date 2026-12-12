import type { ReactNode } from 'react';

/** Selection chips and a search field on the left, the primary action on the right (docs/design.md). */
export function FilterBar({
  children,
  search,
  action,
}: {
  /** The FilterChip elements. */
  children: ReactNode;
  search?: { label: string; value: string; onChange: (value: string) => void; placeholder?: string };
  action?: { label: string; onClick: () => void };
}) {
  return (
    <div className="fbar">
      <div className="chips">
        {children}
        {search && (
          <label className="srch">
            <span className="sr-only">{search.label}</span>
            <input
              type="search"
              placeholder={search.placeholder ?? search.label}
              value={search.value}
              onChange={(event) => search.onChange(event.target.value)}
            />
          </label>
        )}
      </div>
      {action && (
        <button className="btn btn-auto btn-sm" type="button" onClick={action.onClick}>
          {action.label}
        </button>
      )}
    </div>
  );
}
