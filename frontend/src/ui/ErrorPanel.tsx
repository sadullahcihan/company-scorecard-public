import { StateCard } from '../components/StateCard';

/** Plain error message, no technical detail, and a retry (docs/design.md, States). */
export function ErrorPanel({
  title = 'Veriler şu an yüklenemedi',
  message = 'Biraz sonra yeniden dene.',
  onRetry,
}: {
  title?: string;
  message?: string;
  onRetry: () => void;
}) {
  return (
    <StateCard
      icon="!"
      tone="red"
      title={title}
      role="alert"
      action={
        <button className="btn btn-auto btn-sm" type="button" onClick={onRetry}>
          Yeniden dene
        </button>
      }
    >
      {message}
    </StateCard>
  );
}
