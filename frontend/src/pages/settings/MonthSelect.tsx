import { useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import { MONTH_NAMES, monthName } from './settingsLabels';
import './settings.css';

/**
 * The fiscal-year month picker (spec 0011, AC-3): a button that opens a listbox of Ocak … Aralık.
 * Arrows, Home and End move, Enter or Space choose, Esc closes without a change; focus returns to the
 * button. Page-local, modeled on the kit's `FilterChip` (the kit does not grow in this spec).
 */
export function MonthSelect({
  labelId,
  value,
  onChange,
  disabled = false,
  describedBy,
}: {
  /** The id of the visible label element; the button is named by it and by the current month. */
  labelId: string;
  /** 1 = Ocak … 12 = Aralık. */
  value: number;
  onChange: (month: number) => void;
  disabled?: boolean;
  describedBy?: string;
}) {
  const id = useId();
  const buttonRef = useRef<HTMLButtonElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const focusList = useRef(false);
  const currentIndex = Math.min(Math.max(value - 1, 0), MONTH_NAMES.length - 1);
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(currentIndex);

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
    buttonRef.current?.focus();
  }

  function choose(index: number) {
    if (index !== currentIndex) onChange(index + 1);
    close();
  }

  function onButtonKeyDown(event: KeyboardEvent<HTMLButtonElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      openList();
    }
  }

  function onListKeyDown(event: KeyboardEvent<HTMLUListElement>) {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        setActive((i) => Math.min(i + 1, MONTH_NAMES.length - 1));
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
        setActive(MONTH_NAMES.length - 1);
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

  const valueId = `${id}-value`;
  const optionId = (index: number) => `${id}-option-${index}`;

  return (
    <div className="selw">
      <button
        ref={buttonRef}
        className={`sel${open ? ' on' : ''}`}
        type="button"
        disabled={disabled}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? `${id}-list` : undefined}
        aria-labelledby={`${labelId} ${valueId}`}
        aria-describedby={describedBy}
        onClick={() => (open ? close() : openList())}
        onKeyDown={onButtonKeyDown}
      >
        <span id={valueId}>{monthName(value)}</span>
        <span aria-hidden="true">{open ? '▴' : '▾'}</span>
      </button>
      {open && (
        <ul
          ref={listRef}
          id={`${id}-list`}
          className="listbox"
          role="listbox"
          aria-labelledby={labelId}
          tabIndex={0}
          aria-activedescendant={optionId(active)}
          onKeyDown={onListKeyDown}
          onBlur={(event) => {
            if (!event.currentTarget.parentElement?.contains(event.relatedTarget)) setOpen(false);
          }}
        >
          {MONTH_NAMES.map((name, index) => {
            const isSelected = index === currentIndex;
            return (
              <li
                key={name}
                id={optionId(index)}
                role="option"
                aria-selected={isSelected}
                className={[index === active ? 'active' : '', isSelected ? 'cur' : ''].join(' ').trim() || undefined}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => choose(index)}
              >
                {isSelected && <span aria-hidden="true">✓</span>}
                {name}
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
