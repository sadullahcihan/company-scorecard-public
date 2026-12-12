import { useId, useRef, type ReactNode } from 'react';
import { Dialog } from './Dialog';

/** Confirmation for an irreversible action: `alertdialog`, the safe choice focused, the dangerous action red. */
export function ConfirmDialog({
  open,
  title,
  message,
  summary,
  confirmLabel,
  cancelLabel = 'Vazgeç',
  danger = true,
  onConfirm,
  onCancel,
  inline = false,
}: {
  open: boolean;
  title: string;
  message: string;
  /** What is being confirmed, drawn above the message (e.g. a bordered card with the record). */
  summary?: ReactNode;
  confirmLabel: string;
  cancelLabel?: string;
  danger?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
  /** Drawn in the page flow (the /_ui gallery only). */
  inline?: boolean;
}) {
  const messageId = useId();
  const summaryId = useId();
  const cancel = useRef<HTMLButtonElement>(null);
  return (
    <Dialog
      open={open}
      role="alertdialog"
      title={title}
      describedBy={summary ? `${summaryId} ${messageId}` : messageId}
      initialFocus={cancel}
      onClose={onCancel}
      inline={inline}
      footer={
        <>
          <button ref={cancel} className="btn btn-auto btn-sm btn-ghost" type="button" onClick={onCancel}>
            {cancelLabel}
          </button>
          <button className={`btn btn-auto btn-sm${danger ? ' btn-danger' : ''}`} type="button" onClick={onConfirm}>
            {confirmLabel}
          </button>
        </>
      }
    >
      {summary ? <div id={summaryId}>{summary}</div> : null}
      <p id={messageId} className="small">
        {message}
      </p>
    </Dialog>
  );
}
