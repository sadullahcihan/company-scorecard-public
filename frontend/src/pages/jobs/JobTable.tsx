import type { JobListItem } from '../../api/types';
import { DataTable, type Column } from '../../ui/DataTable';
import { InfoTag } from '../../ui/InfoTag';
import { StatusPill } from '../../ui/StatusPill';
import { formatMoney } from '../../ui/format';
import { displayJobNumber } from './jobLabels';

const COLUMNS: Column<JobListItem>[] = [
  {
    key: 'job',
    header: 'İş',
    render: (job) => (
      <>
        <b>{job.title}</b>
        <div className="small q-meta">
          {displayJobNumber(job.number)} · {job.responsible.fullName}
        </div>
      </>
    ),
  },
  { key: 'customer', header: 'Müşteri', render: (job) => job.customer.title },
  { key: 'contract', header: 'Sözleşme', amount: true, render: (job) => formatMoney(job.contractAmount) },
  { key: 'invoiced', header: 'Faturalanan', amount: true, render: (job) => formatMoney(job.invoicedAmount) },
  { key: 'collected', header: 'Tahsil edilen', amount: true, render: (job) => formatMoney(job.collectedAmount) },
  { key: 'remaining', header: 'Kalan', amount: true, render: (job) => formatMoney(job.remainingAmount) },
  {
    key: 'status',
    header: 'Durum',
    render: (job) => (
      <>
        <StatusPill status={job.status} />
        {job.hasOverdue && (
          <>
            {' '}
            <StatusPill status="OVERDUE" />
            <div className="small">{formatMoney(job.overdueAmount)} gecikmiş</div>
          </>
        )}
        {!job.hasPlan && <InfoTag>plan yok</InfoTag>}
      </>
    ),
  },
];

/** The jobs table: focusable rows, Enter or click opens the job. */
export function JobTable({
  rows,
  loading,
  onOpen,
}: {
  rows: readonly JobListItem[];
  loading: boolean;
  onOpen: (job: JobListItem) => void;
}) {
  return (
    <DataTable
      caption="İşler"
      columns={COLUMNS}
      rows={[...rows]}
      rowKey={(job) => job.id}
      rowLabel={(job) => `${displayJobNumber(job.number)} ${job.title}`}
      onSelect={onOpen}
      loading={loading}
    />
  );
}
