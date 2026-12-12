import type { ReactNode } from 'react';
import type { QuoteDetail } from '../../api/types';
import { useMe } from '../../me/MeContext';
import { navigate } from '../../router/router';
import { ROUTES } from '../../router/routes';
import { displayJobNumber } from '../jobs/jobLabels';
import { Callout } from '../../ui/Callout';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { InfoTag } from '../../ui/InfoTag';
import { NoteCard } from '../../ui/NoteCard';
import { StatusPill } from '../../ui/StatusPill';
import { formatDate, formatMoney } from '../../ui/format';
import { LOST_REASON_LABELS, formatLocalDate } from './quoteLabels';

export type DetailState =
  | { readonly status: 'idle' }
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'ready'; readonly quote: QuoteDetail };

const CLOSED = new Set(['WON', 'LOST', 'ABANDONED']);

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <span>{label}</span>
      {children}
    </div>
  );
}

/** Detail of the selected quote: facts, the revision chain (current highlighted), closing details (requirement 8). */
export function QuoteSidePanel({
  state,
  onRetry,
  actions,
}: {
  state: DetailState;
  onRetry: () => void;
  /** The write actions (Owner and Sales, plan step 7); absent for Finance and Viewer. */
  actions?: ReactNode;
}) {
  const { state: me } = useMe();
  const timeZone = me.status === 'ready' ? me.me.organization.timeZone : undefined;

  if (state.status === 'idle') return null;
  if (state.status === 'loading') {
    return (
      <aside aria-label="Teklif ayrıntısı" aria-busy="true">
        <div className="card side pad">
          <span className="sr-only" role="status">
            Teklif ayrıntısı yükleniyor
          </span>
          {[0, 1, 2].map((key) => (
            <div key={key} className="sk" />
          ))}
        </div>
      </aside>
    );
  }
  if (state.status === 'error') {
    return (
      <aside aria-label="Teklif ayrıntısı">
        <ErrorPanel title="Teklif ayrıntısı yüklenemedi" onRetry={onRetry} />
      </aside>
    );
  }

  const { quote } = state;
  const closed = CLOSED.has(quote.status);
  const draft = quote.status === 'DRAFT';
  return (
    <aside aria-label="Teklif ayrıntısı">
      <div className="card side">
        <div className="ch">
          {quote.number} — {draft ? 'Taslak' : 'Revizyon geçmişi'}
        </div>
        <div className="kvl">
          <Row label="Müşteri">
            <b>{quote.customer.title}</b>
          </Row>
          <Row label="Sorumlu">
            <b>{quote.responsible.fullName}</b>
          </Row>
          {!closed && (
            <Row label="Geçerlilik">
              <b>
                {formatDate(quote.validUntil)}
                {quote.isExpired && <InfoTag>süresi geçti</InfoTag>}
              </b>
            </Row>
          )}
          <Row label="Durum">
            <StatusPill status={quote.status} />
          </Row>
          {closed && (
            <Row label="Kapanış">
              <b>
                {formatLocalDate(quote.closedAt, timeZone)}
                {quote.closedBy !== null && ` · ${quote.closedBy.fullName}`}
              </b>
            </Row>
          )}
          {quote.status === 'WON' && quote.contractAmount !== null && (
            <Row label="Sözleşme tutarı">
              <b>{formatMoney(quote.contractAmount)}</b>
            </Row>
          )}
          {quote.status === 'WON' && quote.job !== null && (
            <Row label="İş">
              <b>
                <a
                  href={`${ROUTES.jobs}/${quote.job.number}`}
                  onClick={(event) => {
                    event.preventDefault();
                    navigate(`${ROUTES.jobs}/${quote.job?.number ?? ''}`);
                  }}
                >
                  {displayJobNumber(quote.job.number)} → işi aç
                </a>
              </b>
            </Row>
          )}
          {quote.status === 'LOST' && quote.lostReason !== null && (
            <Row label="Kayıp nedeni">
              <b>{LOST_REASON_LABELS[quote.lostReason]}</b>
            </Row>
          )}
          {quote.status === 'LOST' && quote.lostNote && (
            <Row label="Not">
              <b>{quote.lostNote}</b>
            </Row>
          )}
        </div>
        <ol className="rev">
          {quote.revisions.map((revision) => (
            <li key={revision.number} className={revision.isCurrent ? 'cur' : undefined}>
              <span className="rn">R{revision.number}</span>
              <div>
                <b>{formatMoney(revision.amount)}</b>
                {(revision.changeNote ?? revision.scopeNote) && ` · ${revision.changeNote ?? revision.scopeNote}`}
                <div className="small">
                  {formatLocalDate(revision.createdAt, timeZone)} · {revision.createdBy.fullName}
                  {revision.isCurrent && (closed ? ' · son sürüm' : ' · geçerli sürüm')}
                  {draft && ' · düzenlenebilir'}
                </div>
              </div>
            </li>
          ))}
        </ol>
        {closed && <p className="small side-note">Kapanmış teklif değiştirilemez.</p>}
        {!closed && actions}
      </div>
      {!closed && (
        <>
          <NoteCard title="Revizyon kuralı:">
            gönderilen teklifte her değişiklik yeni sürümdür; eski sürümler silinmez. Kapanmış teklif değiştirilemez.
          </NoteCard>
          <Callout title="Kazanılınca ne olur?">
            Teklif kapanır, son sürümün tutarı sözleşme tutarı olur ve teklif için "İşler ve Gelir"de bir iş açılır.
          </Callout>
        </>
      )}
    </aside>
  );
}
