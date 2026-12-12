import { formatDate } from '../../ui/format';

/**
 * The heading names the period (from the API's own label); the range, the count and "KDV hariç" sit under it
 * (spec 0010, requirement 6). The count comes from the API's totals; nothing is worked out here.
 */
export function ExpenseHeading({
  label,
  from,
  to,
  count,
}: {
  label?: string;
  from?: string | null;
  to?: string | null;
  count?: number;
}) {
  return (
    <>
      <h1 className="page-title">{label === undefined ? 'Giderler' : `Giderler — ${label}`}</h1>
      <p className="psub">
        {from && to && `${formatDate(from)} – ${formatDate(to)} · `}
        {count !== undefined && `${count} gider · `}
        Tüm tutarlar KDV hariç
      </p>
    </>
  );
}

/** Heading placeholders while a period loads; the h1 stays for assistive technology. */
export function ExpenseHeadingSkeleton() {
  return (
    <>
      <h1 className="sr-only">Giderler</h1>
      <div className="sk x-sk-title" aria-hidden="true" />
      <div className="sk x-sk-range" aria-hidden="true" />
    </>
  );
}
