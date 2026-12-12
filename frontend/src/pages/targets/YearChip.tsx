import { FilterChip } from '../../ui/FilterChip';

/** The Yıl chip (previous, current and next calendar year): the kit's FilterChip, so arrow keys, Enter and Esc work as on the Dönem chip. */
export function YearChip({
  years,
  value,
  onChange,
}: {
  years: readonly number[];
  value: number;
  onChange: (year: number) => void;
}) {
  return (
    <FilterChip
      label="Yıl"
      options={years.map((year) => ({ value: String(year), label: String(year) }))}
      value={String(value)}
      onChange={(next) => onChange(Number(next))}
    />
  );
}
