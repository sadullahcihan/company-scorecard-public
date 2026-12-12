import type { JobCollectionFilter, JobFilterStatus, PersonRef } from '../../api/types';
import { FilterBar } from '../../ui/FilterBar';
import { FilterChip } from '../../ui/FilterChip';

const STATUS_OPTIONS = [
  { value: 'open', label: 'Açık' },
  { value: 'closed', label: 'Kapalı' },
  { value: 'all', label: 'Tümü' },
];

const COLLECTION_OPTIONS = [
  { value: 'all', label: 'Tümü' },
  { value: 'overdue', label: 'Geciken' },
];

/** Durum / Sorumlu (hidden for Sales: they only see their own jobs) / Tahsilat chips and the search box. */
export function JobFilters({
  status,
  responsibleId,
  collection,
  searchText,
  responsibles,
  showResponsible,
  onStatus,
  onResponsible,
  onCollection,
  onSearch,
}: {
  status: JobFilterStatus;
  responsibleId: string;
  collection: JobCollectionFilter;
  searchText: string;
  responsibles: readonly PersonRef[];
  showResponsible: boolean;
  onStatus: (value: JobFilterStatus) => void;
  onResponsible: (value: string) => void;
  onCollection: (value: JobCollectionFilter) => void;
  onSearch: (value: string) => void;
}) {
  return (
    <FilterBar
      search={{
        label: 'Ara',
        value: searchText,
        onChange: onSearch,
        placeholder: 'İş, no, müşteri veya fatura no ara',
      }}
    >
      <FilterChip
        label="Durum"
        options={STATUS_OPTIONS}
        value={status}
        onChange={(v) => onStatus(v as JobFilterStatus)}
      />
      {showResponsible && (
        <FilterChip
          label="Sorumlu"
          options={[{ value: '', label: 'Tümü' }, ...responsibles.map((p) => ({ value: p.id, label: p.fullName }))]}
          value={responsibleId}
          onChange={onResponsible}
        />
      )}
      <FilterChip
        label="Tahsilat"
        options={COLLECTION_OPTIONS}
        value={collection}
        onChange={(v) => onCollection(v as JobCollectionFilter)}
      />
    </FilterBar>
  );
}
