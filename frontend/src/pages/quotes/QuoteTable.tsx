import type { QuoteListItem } from '../../api/types';
import { DataTable, type Column } from '../../ui/DataTable';
import { InfoTag } from '../../ui/InfoTag';
import { StatusPill } from '../../ui/StatusPill';
import { formatMoney } from '../../ui/format';
import { LOST_REASON_LABELS, formatAge } from './quoteLabels';

const COLUMNS: Column<QuoteListItem>[] = [
  {
    key: 'quote',
    header: 'Teklif',
    render: (quote) => (
      <>
        <b>{quote.title}</b>
        <div className="small q-meta">
          {quote.number} · R{quote.currentRevision} · {quote.responsible.fullName}
        </div>
      </>
    ),
  },
  { key: 'customer', header: 'Müşteri', render: (quote) => quote.customer.title },
  { key: 'amount', header: 'Tutar', amount: true, render: (quote) => formatMoney(quote.amount) },
  {
    key: 'status',
    header: 'Durum',
    render: (quote) => (
      <>
        <StatusPill status={quote.status} />
        {quote.isExpired && <InfoTag>süresi geçti</InfoTag>}
        {quote.status === 'LOST' && quote.lostReason !== null && (
          <div className="small q-reason">neden: {LOST_REASON_LABELS[quote.lostReason]}</div>
        )}
      </>
    ),
  },
  { key: 'age', header: 'Yaş', render: (quote) => <span className="nowrap">{formatAge(quote.ageDays)}</span> },
];

/** The pipeline table: the kit's DataTable with the quote columns (spec 0006, requirement 7). */
export function QuoteTable({
  rows,
  loading,
  selectedId,
  onSelect,
}: {
  rows: readonly QuoteListItem[];
  loading: boolean;
  selectedId: string | null;
  onSelect: (quote: QuoteListItem) => void;
}) {
  return (
    <DataTable
      caption="Teklifler"
      columns={COLUMNS}
      rows={[...rows]}
      rowKey={(quote) => quote.id}
      rowLabel={(quote) => `${quote.number} ${quote.title}`}
      selectedKey={selectedId}
      onSelect={onSelect}
      loading={loading}
    />
  );
}
