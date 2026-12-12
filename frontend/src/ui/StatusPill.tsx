import { STATUS_TOKENS, type StatusKey } from './statusTokens';

/** A status pill: the colour comes from the token table, the text is always written. */
export function StatusPill({ status }: { status: StatusKey }) {
  const { label, tone } = STATUS_TOKENS[status];
  return <span className={`pill p-${tone}`}>{label}</span>;
}
