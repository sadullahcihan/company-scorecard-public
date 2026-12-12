import { useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';

export type FilterOption = { value: string; label: string };

/**
 * A selection chip that opens a list (spec 0007, Requirement 3): arrow keys move, Enter selects,
 * Esc closes without change; focus returns to the chip and the chosen value shows on it.
 */
export function FilterChip({
  label,
  options,
  value,
  defaultValue,
  onChange,
  defaultOpen = false,
}: {
  label: string;
  options: FilterOption[];
  /** Controlled value; leave undefined to let the chip keep it. */
  value?: string;
  defaultValue?: string;
  onChange?: (value: string) => void;
  /** Opens the list on first render (the gallery's "Açık seçim" state). */
  defaultOpen?: boolean;
}) {
  const id = useId();
  const chipRef = useRef<HTMLButtonElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const [ownValue, setOwnValue] = useState(defaultValue ?? options[0]?.value ?? '');
  const current = value ?? ownValue;
  const currentIndex = Math.max(
    0,
    options.findIndex((option) => option.value === current),
  );
  const [open, setOpen] = useState(defaultOpen);
  const [active, setActive] = useState(currentIndex);
  const focusList = useRef(false);

  useLayoutEffect(() => {
    if (open && focusList.current) {
      focusList.current = false;
      listRef.current?.focus();
    }
  }, [open]);

  function openList() {
    setActive(currentIndex);
    focusList.current = true;
    setOpen(true);
  }

  function close() {
    setOpen(false);
    chipRef.current?.focus();
  }

  function choose(index: number) {
    const option = options[index];
    if (option === undefined) return;
    setOwnValue(option.value);
    if (option.value !== current) onChange?.(option.value);
    close();
  }

  function onChipKeyDown(event: KeyboardEvent<HTMLButtonElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      openList();
    }
  }

  function onListKeyDown(event: KeyboardEvent<HTMLUListElement>) {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        setActive((i) => Math.min(i + 1, options.length - 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        setActive((i) => Math.max(i - 1, 0));
        break;
      case 'Home':
        event.preventDefault();
        setActive(0);
        break;
      case 'End':
        event.preventDefault();
        setActive(options.length - 1);
        break;
      case 'Enter':
      case ' ':
        event.preventDefault();
        choose(active);
        break;
      case 'Escape':
        event.preventDefault();
        close();
        break;
      case 'Tab':
        setOpen(false);
        break;
    }
  }

  const currentLabel = options[currentIndex]?.label ?? '';
  const optionId = (index: number) => `${id}-option-${index}`;

  return (
    <div className="chip-wrap">
      <button
        ref={chipRef}
        className={`chip${open ? ' on' : ''}`}
        type="button"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? `${id}-list` : undefined}
        onClick={() => (open ? close() : openList())}
        onKeyDown={onChipKeyDown}
      >
        {label}: <b>{currentLabel}</b> <span aria-hidden="true">{open ? '▴' : '▾'}</span>
      </button>
      {open && (
        <ul
          ref={listRef}
          id={`${id}-list`}
          className="listbox"
          role="listbox"
          aria-label={label}
          tabIndex={-1}
          aria-activedescendant={optionId(active)}
          onKeyDown={onListKeyDown}
          onBlur={(event) => {
            if (!event.currentTarget.parentElement?.contains(event.relatedTarget)) setOpen(false);
          }}
        >
          {options.map((option, index) => {
            const isSelected = index === currentIndex;
            return (
              <li
                key={option.value}
                id={optionId(index)}
                role="option"
                aria-selected={isSelected}
                className={[index === active ? 'active' : '', isSelected ? 'cur' : ''].join(' ').trim() || undefined}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => choose(index)}
              >
                {isSelected && <span aria-hidden="true">✓ </span>}
                {option.label}
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
