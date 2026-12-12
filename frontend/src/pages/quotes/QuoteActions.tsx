import { useRef, useState, type KeyboardEvent } from 'react';
import type { CloseOutcome, QuoteDetail } from '../../api/types';

const OUTCOMES: ReadonlyArray<{ outcome: CloseOutcome; label: string }> = [
  { outcome: 'WON', label: 'Kazanıldı' },
  { outcome: 'LOST', label: 'Kaybedildi' },
  { outcome: 'ABANDONED', label: 'Vazgeçildi' },
];

/** The write actions of the selected quote (Owner and Sales only; closed quotes have none). */
export function QuoteActions({
  quote,
  busy,
  error,
  onEdit,
  onSend,
  onRevise,
  onClose,
}: {
  quote: QuoteDetail;
  busy: boolean;
  error: string | null;
  onEdit: () => void;
  onSend: () => void;
  onRevise: () => void;
  onClose: (outcome: CloseOutcome) => void;
}) {
  const [menuOpen, setMenuOpen] = useState(false);
  const trigger = useRef<HTMLButtonElement>(null);

  function onMenuKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (event.key === 'Escape' && menuOpen) {
      event.preventDefault();
      event.stopPropagation();
      setMenuOpen(false);
      trigger.current?.focus();
    }
  }

  function choose(outcome: CloseOutcome) {
    setMenuOpen(false);
    // The trigger is the opener the dialog returns focus to (the menu item is gone by then).
    trigger.current?.focus();
    onClose(outcome);
  }

  return (
    <>
      {error !== null && (
        <div className="alert err side-error" role="alert">
          {error}
        </div>
      )}
      {quote.status === 'DRAFT' ? (
        <div className="acts">
          <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled={busy} onClick={onEdit}>
            Düzenle
          </button>
          <button
            ref={trigger}
            className="btn btn-auto btn-sm btn-ghost"
            type="button"
            disabled={busy}
            onClick={() => choose('ABANDONED')}
          >
            Vazgeçildi
          </button>
          <button
            className="btn btn-auto btn-sm"
            type="button"
            disabled={busy}
            aria-busy={busy || undefined}
            onClick={onSend}
          >
            Gönderildi olarak işaretle
          </button>
        </div>
      ) : (
        <div
          className="acts"
          onKeyDown={onMenuKeyDown}
          onBlur={(event) => {
            if (!event.currentTarget.contains(event.relatedTarget)) setMenuOpen(false);
          }}
        >
          <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled={busy} onClick={onRevise}>
            Revizyon ekle
          </button>
          <div className="acts-wrap">
            <button
              ref={trigger}
              className="btn btn-auto btn-sm"
              type="button"
              aria-expanded={menuOpen}
              aria-controls="close-menu"
              disabled={busy}
              aria-busy={busy || undefined}
              onClick={() => setMenuOpen((open) => !open)}
            >
              Sonuçlandır <span aria-hidden="true">▾</span>
            </button>
            {menuOpen && (
              <ul id="close-menu" className="menu" aria-label="Sonuç">
                {OUTCOMES.map(({ outcome, label }) => (
                  <li key={outcome}>
                    <button type="button" onClick={() => choose(outcome)}>
                      {label}
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}
    </>
  );
}
