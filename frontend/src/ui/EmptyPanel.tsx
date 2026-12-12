import type { ReactNode } from 'react';
import { StateCard } from '../components/StateCard';

/** Empty state: message and the primary action (docs/design.md, States). */
export function EmptyPanel({
  title,
  children,
  action,
  icon = '+',
  secondaryAction = false,
  wide = false,
}: {
  title: string;
  children: ReactNode;
  action?: { label: string; onClick: () => void };
  /** The round icon above the title; `undefined` is not accepted, pass `null` for none. */
  icon?: string | null;
  /** The action is a ghost (secondary) button, e.g. "Filtreleri temizle" (docs/design.md, Buttons). */
  secondaryAction?: boolean;
  /** Full-width card without the centred 520px box, as the list mockups draw it (docs/design.md). */
  wide?: boolean;
}) {
  return (
    <StateCard
      icon={icon ?? undefined}
      tone="blue"
      wide={wide}
      title={title}
      action={
        action && (
          <button
            className={`btn btn-auto btn-sm${secondaryAction ? ' btn-ghost' : ''}`}
            type="button"
            onClick={action.onClick}
          >
            {action.label}
          </button>
        )
      }
    >
      {children}
    </StateCard>
  );
}
