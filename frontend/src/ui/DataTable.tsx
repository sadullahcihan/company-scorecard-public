import { useState, type KeyboardEvent, type ReactNode } from 'react';

export type Column<T> = {
  key: string;
  header: string;
  render: (row: T) => ReactNode;
  /** Amount column: bold, tabular, left-aligned (docs/design.md, Tables). */
  amount?: boolean;
};

export type EmptyState = {
  title: string;
  message: string;
  action?: { label: string; onClick: () => void };
};

const SKELETON_ROWS = 4;

/**
 * Table with headers, rows, an optional total row and one selected row (spec 0007, Requirement 1).
 * Rows are focusable; Enter or Space selects, the selection is announced in a polite live region.
 */
export function DataTable<T>({
  caption,
  columns,
  rows,
  rowKey,
  rowLabel,
  selectedKey,
  defaultSelectedKey = null,
  onSelect,
  total,
  loading = false,
  empty,
}: {
  caption: string;
  columns: Column<T>[];
  rows: T[];
  rowKey: (row: T) => string;
  /** Text announced when the row is selected. */
  rowLabel: (row: T) => string;
  /** Controlled selection; leave undefined to let the table keep it. */
  selectedKey?: string | null;
  defaultSelectedKey?: string | null;
  onSelect?: (row: T) => void;
  /** Cells of the tinted total row, by column key. */
  total?: Partial<Record<string, ReactNode>>;
  loading?: boolean;
  empty?: EmptyState;
}) {
  const [ownSelection, setOwnSelection] = useState<string | null>(defaultSelectedKey);
  const [announcement, setAnnouncement] = useState('');
  const selected = selectedKey === undefined ? ownSelection : selectedKey;

  function select(row: T) {
    setOwnSelection(rowKey(row));
    setAnnouncement(`Seçildi: ${rowLabel(row)}`);
    onSelect?.(row);
  }

  function onRowKeyDown(event: KeyboardEvent<HTMLTableRowElement>, row: T) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      select(row);
    }
  }

  let body: ReactNode;
  if (loading) {
    body = Array.from({ length: SKELETON_ROWS }, (_, i) => (
      <tr key={i} aria-hidden="true">
        {columns.map((column) => (
          <td key={column.key}>
            <div className="sk" />
          </td>
        ))}
      </tr>
    ));
  } else if (rows.length === 0) {
    body = (
      <tr>
        <td colSpan={columns.length}>
          <div className="table-empty">
            <h3>{empty?.title ?? 'Kayıt yok'}</h3>
            {empty?.message && <p>{empty.message}</p>}
            {empty?.action && (
              <button className="btn btn-auto btn-sm" type="button" onClick={empty.action.onClick}>
                {empty.action.label}
              </button>
            )}
          </div>
        </td>
      </tr>
    );
  } else {
    body = (
      <>
        {rows.map((row) => {
          const key = rowKey(row);
          const isSelected = key === selected;
          return (
            <tr
              key={key}
              className={isSelected ? 'sel' : undefined}
              tabIndex={0}
              aria-selected={isSelected}
              onClick={() => select(row)}
              onKeyDown={(event) => onRowKeyDown(event, row)}
            >
              {columns.map((column) => (
                <td key={column.key} className={column.amount ? 'amt' : undefined}>
                  {column.render(row)}
                </td>
              ))}
            </tr>
          );
        })}
        {total && (
          <tr className="tot">
            {columns.map((column, index) => (
              <td key={column.key} className={column.amount ? 'amt' : undefined}>
                {index === 0 ? <b>{total[column.key]}</b> : total[column.key]}
              </td>
            ))}
          </tr>
        )}
      </>
    );
  }

  return (
    <div className="card table-card">
      <table className="data-table" aria-busy={loading || undefined}>
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr>
            {columns.map((column) => (
              <th key={column.key} scope="col">
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>{body}</tbody>
      </table>
      {loading && <span className="sr-only">Tablo yükleniyor</span>}
      <p className="sr-only" role="status" aria-live="polite">
        {announcement}
      </p>
    </div>
  );
}
