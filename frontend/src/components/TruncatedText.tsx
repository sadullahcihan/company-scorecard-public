/**
 * One line, cut with "…" when too long; the full text shows on hover (title) and on focus
 * (spec 0005, requirement 6). Screen readers always get the full text.
 */
export function TruncatedText({
  text,
  focusable = false,
  className = '',
}: {
  text: string;
  focusable?: boolean;
  className?: string;
}) {
  return (
    <span className={`truncate ${className}`.trim()} title={text} tabIndex={focusable ? 0 : undefined}>
      {text}
    </span>
  );
}
