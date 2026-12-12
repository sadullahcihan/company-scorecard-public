import { formatDate } from '../../ui/format';

/** The page heading names the period; the date range and the VAT note sit under it (spec 0008, requirement 7). */
export function KarneHeading({ label, from, to }: { label: string; from?: string; to?: string }) {
  return (
    <>
      <h1 className="page-title">{label}</h1>
      <p className="psub">
        {from !== undefined && to !== undefined && `${formatDate(from)} – ${formatDate(to)} · `}
        Tüm tutarlar KDV hariç
      </p>
    </>
  );
}

/** Heading placeholders while the first figures (or a new period) load; the h1 stays for assistive technology. */
export function KarneHeadingSkeleton() {
  return (
    <>
      <h1 className="sr-only">Karne</h1>
      <div className="sk sk-title" aria-hidden="true" />
      <div className="sk sk-range" aria-hidden="true" />
    </>
  );
}
