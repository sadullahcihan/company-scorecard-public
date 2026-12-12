import { useEffect, useRef, type ReactNode } from 'react';
import type { FormProblem } from './formErrors';

export interface ControlProps {
  id: string;
  'aria-invalid': true | undefined;
  'aria-describedby': string | undefined;
}

/** A labelled control; its error text is linked with aria-describedby (spec 0006, Accessibility). */
export function Field({
  id,
  label,
  error,
  help,
  control,
}: {
  id: string;
  label: ReactNode;
  error?: string;
  help?: ReactNode;
  control: (props: ControlProps) => ReactNode;
}) {
  const messageId = `${id}-message`;
  return (
    <div className="f">
      <label htmlFor={id}>{label}</label>
      {control({
        id,
        'aria-invalid': error ? true : undefined,
        'aria-describedby': error || help ? messageId : undefined,
      })}
      {error ? (
        <div className="field-error" id={messageId}>
          {error}
        </div>
      ) : help ? (
        <div className="small" id={messageId}>
          {help}
        </div>
      ) : null}
    </div>
  );
}

/** The error summary on top of a form; it takes focus when a new problem appears. */
export function ErrorSummary({ problem }: { problem: FormProblem }) {
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (problem.summary !== null) ref.current?.focus();
  }, [problem]);
  if (problem.summary === null) return null;
  return (
    <div ref={ref} className="alert err" role="alert" tabIndex={-1}>
      {problem.summary}
    </div>
  );
}
