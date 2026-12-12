import type { JobCollection, JobDetail, JobInvoice, JobPlanItem } from '../../api/types';
import { InfoTag } from '../../ui/InfoTag';
import { StatusPill } from '../../ui/StatusPill';
import { formatDate, formatDateTime, formatMoney } from '../../ui/format';
import { ITEM_STATE_PILLS, ITEM_TYPE_LABELS } from './jobLabels';

/** The write actions of the plan table; absent for Sales and Viewer (spec 0009, requirement 14). */
export interface PlanActions {
  readonly onInvoice: (item: JobPlanItem) => void;
  readonly onCollect: (item: JobPlanItem, invoice: JobInvoice) => void;
  readonly onCancelInvoice: (item: JobPlanItem, invoice: JobInvoice) => void;
  readonly onCancelCollection: (item: JobPlanItem, invoice: JobInvoice, collection: JobCollection) => void;
}

function ItemPill({ item }: { item: JobPlanItem }) {
  const { label, tone } = ITEM_STATE_PILLS[item.state];
  const overdue = item.invoices.some((invoice) => invoice.cancelled === null && invoice.isOverdue);
  return (
    <>
      <span className={`pill p-${tone}`}>{label}</span>
      {overdue && (
        <>
          {' '}
          <StatusPill status="OVERDUE" />
        </>
      )}
      {item.state === 'PLANNED' && item.isPastExpectedDate && <InfoTag>tarihi geçti</InfoTag>}
    </>
  );
}

/** Who cancelled, when and why — a cancelled fact stays visible (requirement 12). */
function CancelledNote({
  cancelled,
  timeZone,
}: {
  cancelled: NonNullable<JobInvoice['cancelled']>;
  timeZone?: string;
}) {
  return (
    <div className="small">
      {cancelled.by.fullName} · {formatDateTime(cancelled.at, timeZone)} · “{cancelled.reason}”
    </div>
  );
}

function InvoiceCell({ item, actions, timeZone }: { item: JobPlanItem; actions?: PlanActions; timeZone?: string }) {
  return (
    <>
      {item.invoices.map((invoice) => {
        const hasActiveCollection = invoice.collections.some((collection) => collection.cancelled === null);
        return (
          <div key={invoice.id} className={invoice.cancelled ? undefined : 'inv-line'}>
            <div className={invoice.cancelled ? 'cancelled' : undefined}>
              <span className="mono">{invoice.number}</span>
              {invoice.cancelled ? ' · iptal' : ` · vade ${formatDate(invoice.dueDate)}`}
            </div>
            {invoice.cancelled === null && invoice.isOverdue && (
              <div className="small red-text">{invoice.overdueDays} gün gecikti</div>
            )}
            {invoice.cancelled && <CancelledNote cancelled={invoice.cancelled} timeZone={timeZone} />}
            {actions && invoice.cancelled === null && (
              <button
                type="button"
                className="btn btn-auto btn-ghost plan-act"
                aria-label={`Faturayı düzelt — ${invoice.number}`}
                disabled={hasActiveCollection}
                title={hasActiveCollection ? 'Önce tahsilatları iptal et' : undefined}
                onClick={() => actions.onCancelInvoice(item, invoice)}
              >
                Düzelt
              </button>
            )}
          </div>
        );
      })}
      {item.invoices.length === 0 && !actions && <>—</>}
      {item.invoices.length === 0 && actions && (
        <>
          <div>—</div>
          <button
            type="button"
            className="btn btn-auto plan-act"
            aria-label={`Fatura kes — ${item.name}`}
            onClick={() => actions.onInvoice(item)}
          >
            Fatura kes
          </button>
        </>
      )}
      {item.invoices.length > 0 && !item.invoices.some((invoice) => invoice.cancelled === null) && actions && (
        <button
          type="button"
          className="btn btn-auto plan-act"
          aria-label={`Fatura kes — ${item.name}`}
          onClick={() => actions.onInvoice(item)}
        >
          Fatura kes
        </button>
      )}
    </>
  );
}

function CollectionCell({ item, actions, timeZone }: { item: JobPlanItem; actions?: PlanActions; timeZone?: string }) {
  const active = item.invoices.find((invoice) => invoice.cancelled === null);
  return (
    <>
      {formatMoney(item.collectedAmount)}
      {item.invoices.flatMap((invoice) =>
        invoice.collections.map((collection) => (
          <div key={collection.id} className="coll-line">
            <div className={collection.cancelled ? 'cancelled' : 'small'}>
              {formatDate(collection.date)} · {formatMoney(collection.amount)}
              {collection.note ? ` · ${collection.note}` : ''}
              {collection.cancelled ? ' · iptal' : ''}
            </div>
            {collection.cancelled && <CancelledNote cancelled={collection.cancelled} timeZone={timeZone} />}
            {actions && collection.cancelled === null && (
              <button
                type="button"
                className="btn btn-auto btn-ghost plan-act"
                aria-label={`Tahsilatı düzelt — ${formatDate(collection.date)} ${formatMoney(collection.amount)}`}
                onClick={() => actions.onCancelCollection(item, invoice, collection)}
              >
                Düzelt
              </button>
            )}
          </div>
        )),
      )}
      {actions && active && active.remainingAmount > 0 && (
        <div>
          <button
            type="button"
            className="btn btn-auto plan-act"
            aria-label={`Tahsilat ekle — ${item.name}`}
            onClick={() => actions.onCollect(item, active)}
          >
            Tahsilat ekle
          </button>
        </div>
      )}
    </>
  );
}

/** The plan as a table with its sum row (spec 0009, requirement 3); the write actions sit inside the cells of Owner and Finance. */
export function PlanTable({ job, actions, timeZone }: { job: JobDetail; actions?: PlanActions; timeZone?: string }) {
  const equal = job.planDifference === 0;
  return (
    <div className="card table-card">
      <table className="data-table">
        <caption className="sr-only">Gelir planı</caption>
        <thead>
          <tr>
            <th scope="col">Kalem</th>
            <th scope="col">Tutar</th>
            <th scope="col">Fatura</th>
            <th scope="col">Tahsil edilen</th>
            <th scope="col">Kalan</th>
            <th scope="col">Durum</th>
          </tr>
        </thead>
        <tbody>
          {job.planItems.map((item) => (
            <tr key={item.id}>
              <td>
                <b>{item.name}</b>
                <div className="small">
                  {ITEM_TYPE_LABELS[item.type]} · {formatDate(item.expectedDate)}
                </div>
              </td>
              <td className="amt">{formatMoney(item.amount)}</td>
              <td>
                <InvoiceCell item={item} actions={actions} timeZone={timeZone} />
              </td>
              <td className="amt">
                <CollectionCell item={item} actions={actions} timeZone={timeZone} />
              </td>
              <td className="amt">{formatMoney(item.remainingAmount)}</td>
              <td>
                <ItemPill item={item} />
              </td>
            </tr>
          ))}
          <tr className="tot">
            <td>
              <b>Plan toplamı</b>
            </td>
            <td className="amt">{formatMoney(job.planAmount)}</td>
            <td colSpan={4}>
              {equal ? 'sözleşmeyle eşit ✓' : `sözleşmeyle fark: ${formatMoney(Math.abs(job.planDifference))}`}
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  );
}
