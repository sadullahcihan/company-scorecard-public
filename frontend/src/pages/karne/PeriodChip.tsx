import type { KarnePeriodKey } from '../../api/types';
import { FilterBar } from '../../ui/FilterBar';
import { FilterChip } from '../../ui/FilterChip';
import { PERIOD_OPTIONS } from './karneFormat';

/** The Dönem chip (Bu ay / Bu çeyrek / Bu yıl): arrow keys move, Enter selects, Esc closes — the kit's FilterChip. */
export function PeriodChip({ value, onChange }: { value: KarnePeriodKey; onChange: (value: KarnePeriodKey) => void }) {
  return (
    <FilterBar>
      <FilterChip
        label="Dönem"
        options={[...PERIOD_OPTIONS]}
        value={value}
        onChange={(next) => onChange(next as KarnePeriodKey)}
      />
    </FilterBar>
  );
}
